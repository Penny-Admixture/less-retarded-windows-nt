// lrwnt-daemon entry. Phase 1 scaffold: prints policy and platform,
// exits. Daemon loop, hotkey, watchdog, tray land in units 3-5,
// verified on PC. ASCII only. The mouse is the boss.

mod windows;

use lrwnt_daemon::Policy;

fn main() {
    let policy = Policy::default();
    println!("LRWNT.COM -- Less Retarded Windows NT, phase 1 daemon scaffold");
    println!("platform: {}", windows::platform_name());
    println!("hotkey: {}", policy.hotkey);
    println!("kill list: {:?}", policy.kill_list);
    println!("commit free floor bytes: {}", policy.commit_free_floor);
    println!("status: scaffold only, daemon loop is unit 3-4, PC verified");
}
