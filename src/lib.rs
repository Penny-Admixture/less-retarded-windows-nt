// LRWNT phase 1 core logic. Platform-independent, unit-tested.
// The mouse is the boss. Rescue path: pinned, realtime, zero-alloc.

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ProcInfo {
    pub pid: u32,
    pub name: String,
    pub path: String,
    pub private_bytes: u64,
}

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Policy {
    // Kill-list entries match by full path (preferred) or image name.
    pub kill_list: Vec<String>,
    // Watchdog: act when commit free drops below this many bytes.
    pub commit_free_floor: u64,
    // Named-list processes are killable by watchdog at this size.
    pub named_min_private: u64,
    // Unknown processes: watchdog never auto-kills in phase 1;
    // biggest-hog kill is hotkey-only (human decision).
    pub hotkey: String,
}

impl Default for Policy {
    fn default() -> Self {
        Policy {
            kill_list: vec![
                "C:\\Program Files\\Ace\\Ace\\Application\\ace.exe".to_string(),
            ],
            commit_free_floor: 4 * 1024 * 1024 * 1024,
            named_min_private: 512 * 1024 * 1024,
            hotkey: "ctrl+alt+k".to_string(),
        }
    }
}

pub fn is_named(policy: &Policy, proc_: &ProcInfo) -> bool {
    policy.kill_list.iter().any(|entry| {
        entry.eq_ignore_ascii_case(&proc_.path)
            || entry.eq_ignore_ascii_case(&proc_.name)
    })
}

// Rank hogs by private bytes, descending. Preallocated caller buffer
// in the daemon; this helper sorts indices to avoid cloning procs.
pub fn rank_hogs(procs: &[ProcInfo]) -> Vec<usize> {
    let mut idx: Vec<usize> = (0..procs.len()).collect();
    idx.sort_by(|a, b| procs[*b].private_bytes.cmp(&procs[*a].private_bytes));
    idx
}

// Watchdog decision: given commit free and process list, return pids
// of named-list processes to kill now. Empty = do nothing.
pub fn watchdog_kills(
    policy: &Policy,
    commit_free: u64,
    procs: &[ProcInfo],
) -> Vec<u32> {
    if commit_free >= policy.commit_free_floor {
        return Vec::new();
    }
    procs
        .iter()
        .filter(|p| is_named(policy, p))
        .filter(|p| p.private_bytes >= policy.named_min_private)
        .map(|p| p.pid)
        .collect()
}

// Hotkey decision: biggest hog overall, named or not. Human pressed
// the button; human decision. Never returns the daemon itself.
pub fn hotkey_target(procs: &[ProcInfo], self_pid: u32) -> Option<u32> {
    rank_hogs(procs)
        .into_iter()
        .map(|i| &procs[i])
        .find(|p| p.pid != self_pid)
        .map(|p| p.pid)
}

// LRWNT.BAT style config: one readable line per setting.
//   hotkey ctrl+alt+k
//   kill C:\Program Files\Ace\Ace\Application\ace.exe
//   commit_free_floor_gb 4
//   named_min_private_mb 512
// Lines starting with # are comments. Unknown lines are errors:
// if it is not understood, it does not silently run.
pub fn parse_config(text: &str) -> Result<Policy, String> {
    let mut policy = Policy {
        kill_list: Vec::new(),
        ..Policy::default()
    };
    for (n, raw) in text.lines().enumerate() {
        let line = raw.trim();
        if line.is_empty() || line.starts_with('#') {
            continue;
        }
        let (key, rest) = match line.split_once(char::is_whitespace) {
            Some((k, r)) => (k, r.trim()),
            None => return Err(format!("line {}: no value", n + 1)),
        };
        match key {
            "hotkey" => policy.hotkey = rest.to_string(),
            "kill" => policy.kill_list.push(rest.to_string()),
            "commit_free_floor_gb" => {
                let gb: u64 = rest
                    .parse()
                    .map_err(|_| format!("line {}: bad number", n + 1))?;
                policy.commit_free_floor = gb * 1024 * 1024 * 1024;
            }
            "named_min_private_mb" => {
                let mb: u64 = rest
                    .parse()
                    .map_err(|_| format!("line {}: bad number", n + 1))?;
                policy.named_min_private = mb * 1024 * 1024;
            }
            other => return Err(format!("line {}: unknown key {}", n + 1, other)),
        }
    }
    Ok(policy)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn proc_(pid: u32, name: &str, path: &str, gb: u64) -> ProcInfo {
        ProcInfo {
            pid,
            name: name.to_string(),
            path: path.to_string(),
            private_bytes: gb * 1024 * 1024 * 1024,
        }
    }

    #[test]
    fn watchdog_kills_named_leaker_under_pressure() {
        let policy = Policy::default();
        let procs = vec![
            proc_(10, "ace.exe", "C:\\Program Files\\Ace\\Ace\\Application\\ace.exe", 74),
            proc_(11, "explorer.exe", "C:\\Windows\\explorer.exe", 1),
        ];
        assert_eq!(watchdog_kills(&policy, 1024, &procs), vec![10]);
    }

    #[test]
    fn watchdog_quiet_when_commit_healthy() {
        let policy = Policy::default();
        let procs = vec![proc_(
            10,
            "ace.exe",
            "C:\\Program Files\\Ace\\Ace\\Application\\ace.exe",
            74,
        )];
        assert!(watchdog_kills(&policy, u64::MAX, &procs).is_empty());
    }

    #[test]
    fn watchdog_never_auto_kills_unknown() {
        let policy = Policy::default();
        let procs = vec![proc_(12, "mystery.exe", "C:\\mystery.exe", 90)];
        assert!(watchdog_kills(&policy, 0, &procs).is_empty());
    }

    #[test]
    fn hotkey_picks_biggest_not_self() {
        let procs = vec![
            proc_(1, "lrwnt-daemon.exe", "C:\\lrwnt.exe", 1),
            proc_(2, "ace.exe", "C:\\ace.exe", 74),
            proc_(3, "chrome.exe", "C:\\chrome.exe", 2),
        ];
        assert_eq!(hotkey_target(&procs, 1), Some(2));
    }

    #[test]
    fn config_parses_and_rejects_unknown() {
        let p = parse_config(
            "# comment\nhotkey ctrl+alt+k\nkill C:\\ace.exe\ncommit_free_floor_gb 4\n",
        )
        .unwrap();
        assert_eq!(p.kill_list, vec!["C:\\ace.exe".to_string()]);
        assert!(parse_config("bogus_key 1\n").is_err());
    }
}
