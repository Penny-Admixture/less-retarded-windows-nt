# PLAN.md -- Less Retarded Windows NT (LRWNT / Windows 2002)

Created 2026-12-24. Public repo:
https://github.com/Penny-Admixture/less-retarded-windows-nt
Public because binary U updates are wanted from the start.

## Origin incident

2026-12-24 morning, Penny's PC (HP OMEN 30L, Ryzen 5 3600, 6 cores,
32 GB RAM, Windows 11): Ace browser fork leaked twice.
First episode: 638 ace.exe processes, 74 GB private / 25.6 GB working
set, RAM free 0.28 GB of 31.91 GB, commit free 1.2 GB of 127.9 GB,
pagefile 96 GB allocated, 76.5 GB in use. Cloud-fastlane died of
system memory exhaustion. Penny killed Ace herself; RAM free back to
21.62 GB. Second episode ~07:32 EST: mouse frozen, Ctrl+Alt+Delete
black screen (secure desktop paging in), tunnel daemon unresponsive,
hard power contemplated. Recovered ~07:55 EST; Ace 0 processes,
updater services already Disabled, RAM free 24.1 GB.

Design conclusion: the rescue path must be pinned in RAM, realtime,
zero-allocation, and must kill the hog before thrash, not after.

## Architecture

- Keep: NT kernel, Win32 subsystem, DWM, drivers. Normal Windows
  programs keep running; they talk to Win32, not Explorer.
- Chop: Explorer shell, taskbar, start menu, shell policy.
- Rust native components, one process each (memory safety, latency).
- BEAM/Elixir supervisor, separate process (fault tolerance, hot
  reload, restart-in-milliseconds). Port protocol between Rust
  components and the supervisor; crash isolation preserved.
  wxErlang rejected for the shell: threaded C++ driver, a programmer
  error can crash the emulator. Elixir Desktop / LiveView noted as
  UI option for later components, not phase 1.
- Boot file: LRWNT.BAT, readable top to bottom, one line per
  component in load order. Nothing loads that is not written there.
  AUTOEXEC.BAT / CONFIG.SYS homage, and a real constraint.

## Phase 1 -- Emergency daemon (lrwnt-daemon)

Goal: the button. Solves the 2026-12-24 pain directly.

- Tiny Rust binary, no GUI beyond plum tray icon.
- VirtualLock its own pages: guaranteed resident, never written to
  pagefile. Preallocated buffers; zero allocation on the hot path.
- Realtime priority thread + MMCSS registration (borrow the audio
  path's guarantees legitimately).
- CPU affinity: pin daemon to one core; optionally set affinity on
  hog processes to keep them off that core.
- Global hotkey (default Ctrl+Alt+K, configurable): kill biggest
  memory hog by private bytes, or named kill list (e.g. ace.exe by
  full path), process tree included. No dialogs, nothing to page in.
- Watchdog: poll commit free / RAM free on a preallocated timer;
  below threshold, kill the top leaker automatically before thrash.
  Named-list processes get lower thresholds than unknown processes.
- Job objects with memory limits on known leakers (phase 1.5):
  kernel caps them before thrash instead of killing after.
- Logging: append-only, preallocated buffer, plain English, what was
  killed, how much it held, memory before/after.
- Tray: plum house visual (wash #17101F, panel #241831, border
  #4A3560, text #E8DFF2, muted #B3A3C7, accent #8E6FB8), pixel font,
  status line, U button.
- U button binary update per house standard: public unauthenticated
  release check, version refuse same/downgrade, staged download,
  SHA256 mandatory, helper swap with .previous.exe rollback, state
  in %LOCALAPPDATA%, plain status, old version relaunched on failure.
- Installer: per-user, Start Menu "Penny Admixture", unsigned fine,
  SmartScreen note in readme. run.bat for dev checkout (goto style,
  no parenthesized blocks, no parens in echo lines, explicit build
  job cap --parallel 1).
- Config: one readable text file, LRWNT.BAT style lines, hotkey,
  kill list, thresholds. No registry spelunking to configure.

Phase 1 units (SPIT and COMMIT, verify-commit-push each):
1. Repo scaffold: README manifesto, PLAN.md, STATE.json, Cargo
   workspace, cfg-gated Windows code so non-Windows check passes.
2. Core logic, platform-independent: hog ranking, threshold policy,
   kill-list matching, config parse. Unit tests on VM.
3. Windows layer: process enumeration, private bytes, kill tree,
   VirtualLock, realtime + MMCSS, hotkey registration. PC verify.
4. Watchdog loop + logging. PC verify with a synthetic leaker.
5. Tray icon + plum status window + U button. Screenshot proof.
6. Installer + first public release + live U test to next version.

## Phase 2 -- Supervised shell components

- Elixir supervisor tree owns components; port protocol spec first.
- Taskbar via AppBar API (reserve screen edge properly).
- Launcher (start menu replacement): keyboard-first, instant,
  pinned/indexed, no web search, no ads, no phoning home.
- Window switcher: Alt+Tab replacement, thumbnails via DWM.
  Penny's alt-tab carousel design (2026-12-24): flat alt-tab is
  drowned when one app has many windows (10 Ace browser windows on
  equal footing with everything else). Two-level switching instead:
  Alt+Tab cycles windows within the current app group on a 3D
  carousel, foreground window full size, sibling windows receding
  behind it so stack depth is visible, live DWM thumbnails.
  Shift+Alt+Tab cycles between app groups. First which app, then
  which window of it, matching how people actually think. Vista
  Flip3D was the precedent for spatial window switching; Microsoft
  killed it instead of fixing it, and it never solved grouping.
  This design fixes the grouping problem Flip3D ignored. Gamepad
  input alongside keyboard per house rule.
- Clock / tray host / notification sink, minimal.
- Each component its own Rust process; supervisor restarts crashed
  components, hot-swaps policy code without logout.
- LRWNT.BAT lists components in load order; supervisor reads it.
- Explorer still runs alongside during phase 2; components are
  additive and individually killable. No flag day.

## Phase 3 -- The flip

- Shell registry value (Winlogon Shell) from explorer.exe to LRWNT
  supervisor launcher.
- Explorer one hotkey away as fallback, always. Reversible in
  seconds; tested rollback before first flip, on Penny's word only,
  because this is her only system.
- Boot file LRWNT.BAT is the whole startup story. Audit: nothing
  else auto-loads that Penny did not write down.
- Success criterion: mouse never waits on a leaking browser again;
  rescue hotkey works under synthetic memory exhaustion; shell
  component crash is a blink, not a logout.

## Non-goals

- Not a kernel. Not a driver (phase 1-3 userspace only).
- Not a Windows replacement; Win32 programs are citizens.
- No throughput benchmarking as a design input. Latency for the
  human at the keyboard is the metric; rage is throughput loss.
- No lazy/on-first-use downloads. Eager install, tested upfront.

## Risks / honest limits

- Userspace cannot reserve a core against the kernel itself, nor pin
  DWM/winlogon. The secure desktop can still page in slowly; the
  daemon's job is to kill the hog before that state, and to remain
  kill-capable inside it via hotkey.
- Realtime priority misuse can starve the system; daemon thread
  sleeps on hotkey/timer, never spins.
- Killing the biggest hog can kill the wrong thing; named list
  first, threshold + confirmation-free only for named list,
  biggest-hog kill is hotkey-only (human decision) in phase 1.
- Shell replacement touches logon; phase 3 gated on tested rollback
  and Penny's explicit word.

## Verification

- VM: cargo check/test for platform-independent core (cfg-gated
  Windows APIs). Toolchain may be absent on VM; document, do not fake.
- PC: build via run.bat, synthetic leaker test, hotkey kill test,
  watchdog threshold test, tray screenshot proof, live U update test.
- Every unit: verify, commit, push, update STATE.json.


## Build 2 -- Shell first attempt, 2026-12-26

Penny order: taskbar, launcher copying Windows shape with house
apps featured, desktop flipper shortcut with are-you-sure confirm,
watchdog auto-restore, panic restore, enumerate missing vs
Explorer in MISSING.md. Gamepad pointer added same night: left
stick precision curve, A click, B right click, RT drag, right
stick scroll, LT scroll modifier, LB/RB page, Start confirm,
Back or Ctrl+Alt+G toggle, controls advertised in launcher.

Implementation note: shell is C# WinForms, house-proven stack
(LRP, LRFM), builds and tests on VM. Rust emergency daemon stays
phase 1 scaffold, merges later. File pickers are comdlg32/Common
Item Dialog in Windows itself, not Explorer, keep working.
Preview mode runs alongside Explorer, touches no registry.
Flip gated: rollback proven plus Penny explicit word, always.


## Build 3 -- Win+X menu, 2026-12-26

Win+X: Installed Apps, Settings, Task Manager, Terminal
(always admin, single entry, wt.exe then powershell.exe
fallback), Run dialog, Shutdown/restart/logoff with confirm.
Duplicated on start menu. Hook intercepts Win+X alongside
Explorer in preview and in shell mode. Watchdog, panic, and
gamepad unchanged. Flip gated on rollback proven plus Penny
explicit word.
