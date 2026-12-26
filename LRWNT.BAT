# LRWNT.BAT -- the boot file you can read top to bottom.
# AUTOEXEC.BAT was right. If it is not written here, it does not run.
# One line per component, in load order.
#
# daemon config, phase 1 Rust scaffold
hotkey ctrl+alt+k
kill C:\Program Files\Ace\Ace\Application\ace.exe
commit_free_floor_gb 4
named_min_private_mb 512
#
# shell, Build 4 freestanding desktop 2026-12-26
component taskbar
component launcher
component desktop
component startup-apps
component gamepad-pointer
component watchdog
#
# not yet, listed so the file tells the truth:
# component tray-host
# component alt-tab-carousel
# component toast-surface
# component emergency-daemon
