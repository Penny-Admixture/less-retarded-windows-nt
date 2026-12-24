// Windows layer scaffold. cfg-gated: on non-Windows these are stubs
// so cargo check/test pass on the VM. Real implementations land in
// unit 3 and are verified on Penny's PC, never claimed from the VM.
//
// Unit 3 checklist (PC verify each):
// - Process enumeration + private bytes (Toolhelp / PSAPI).
// - Kill process tree by pid; kill named list by full path.
// - VirtualLock daemon pages; preallocated buffers; zero-alloc
//   hot path (hotkey handler allocates nothing, opens no GUI).
// - Realtime priority class + MMCSS registration (Pro Audio).
// - CPU affinity: daemon pinned to one core.
// - Global hotkey registration (default ctrl+alt+k).
// - Commit free / RAM free query for watchdog.
// - Plum tray icon + status; U button binary update (unit 5).

#[cfg(windows)]
pub fn platform_name() -> &'static str {
    "windows"
}

#[cfg(not(windows))]
pub fn platform_name() -> &'static str {
    "stub-non-windows"
}
