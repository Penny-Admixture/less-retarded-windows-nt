# MISSING.md -- LRWNT shell vs Explorer, enumerated honestly

Build 4, v0.4.0, 2026-12-26. This file is the
enumeration Penny asked for: start using it, find what is missing,
write it here, fix in order of pain.

## What the shell provides now

- Taskbar at bottom, AppBar edge reservation, plum house visual.
- START button and launcher: Windows start-menu shape, contents
  only stuff Penny cares about. House apps featured first: Less
  Retarded PowerShell, Less Retarded File Manager, TreeSize,
  Goose QT, Cloud Fastlane, Diffusion Runner, Blackbox API,
  Finn Game, Projects and Desktop folders. WIN+X group duplicated on start: Installed Apps, Settings,
  Task Manager and Terminal always admin, Run, Shutdown/
  restart/logoff with confirm. System: Explorer fallback,
  Registry Editor always admin, Notepad. Editable via %LOCALAPPDATA%\LRWNT\launcher.txt
  (Name | Group | Path | Args). Missing targets show not found,
  never a dead click.
- Running windows as taskbar buttons: click activate/restore,
  right-click close/minimize. Refresh every second.
- Clock with date. Tiny U button upper area of taskbar (binary
  update lands with first public release; placeholder says so).
- Own tray icon with menu: launcher, panic restore, flip back.
- Freestanding desktop, Build 4: shell mode is a fullscreen
  bottom-most desktop surface, Explorer gone. Icons from user
  plus common Desktop folders with real associated icons,
  folders first, column-major grid, double-click opens,
  right-click icon Open / containing folder / Rename / Refresh.
  Wallpaper picture from config wallpaper=<path>, or house
  plum gradient background default, choose/reset from desktop
  right-click menu. Desktop right-click: Refresh, Open Desktop
  folder, New folder, New text file, Launcher, Win+X,
  Terminal always admin, Run, Choose wallpaper, House
  background, Startup apps audit, Flip back, PANIC.
  Preview: --preview-desktop windowed desktop plus taskbar,
  Explorer stays, test everything before any flip. run.bat
  now starts preview-desktop.
- Gamepad pointer, system-wide while shell runs: left stick
  pointer with precision curve (fine near center, fast at edge),
  A left click, B right click, Start confirm, hold A drag,
  LT analog slow dial-in, RT analog fast gun to vicinity,
  release returns normal, right stick scroll, LB/RB page
  scroll, Back button or Ctrl+Alt+G toggles, PAD ON/OFF shown on
  taskbar, controls advertised in launcher help. Optional magnifying
  lens while LT held, default off, enable magnifier=on in
  %LOCALAPPDATA%\LRWNT\config.txt.
- Flipper: Desktop shortcuts Flip to LRWNT, Flip back to
  Explorer, PANIC restore Explorer, taskbar preview. Confirm
  dialog says are you fucking sure bro, shows current and new
  shell values, logs out on yes. Registry backup written to
  %LOCALAPPDATA%\LRWNT\shell-backup.txt before every change.
- Watchdog: shell spawns watchdog child. Shell crash or crash
  on login (no stable marker in 45 seconds) auto-restores
  explorer.exe in registry and launches Explorer. Ctrl+Alt+E
  panic hotkey does the same instantly, no confirm.
- Preview mode: taskbar runs alongside Explorer, touches no
  registry. This is the daily-driver-safe way to test.

## What keeps working without Explorer, and why

File open/save pickers are NOT Explorer. They are comdlg32 /
Common Item Dialog, part of Windows itself, called by each app.
They keep working under a custom shell, with the same places
bar and recent files. Same for: normal apps (Win32 citizens),
Alt+Tab (Windows itself, until our carousel replaces it),
Win+L lock, Ctrl+Alt+Delete secure desktop, DWM window frames,
notifications from apps that use the Windows notification API
(they queue; the toast surface is Explorer-hosted, see below),
print dialogs, font dialogs, color pickers.

## Missing vs Explorer, in pain order

1. Tray host: other apps tray icons do NOT appear. Hosting
   Shell_NotifyIcon is a real protocol (hidden window, icon
   messages, balloon forwarding). Our own icon shows; Discord,
   Steam, cloud-fastlane tray icons do not. Biggest daily gap.
2. Toast notifications surface: Windows queues them, Explorer
   draws them. No toasts in shell mode yet.
3. Alt+Tab carousel: Penny two-level design (within app group
   3D carousel, Shift+Alt+Tab between groups) not built.
   Windows built-in Alt+Tab still works meanwhile.
4. Start menu search: launcher is a fixed list, no type-to-find
   across installed apps, no pinned/recent, no jump lists.
5. Taskbar polish: no window thumbnails on hover, no grouping,
   no pinning, no badges/progress, no multi-monitor taskbars,
   no auto-hide, no right-click taskbar menu, clock click does
   nothing (no calendar flyout).
6. Desktop remaining: no drag arrange or saved icon positions,
   no delete-to-recycle-bin, no multi-select, no Recycle Bin /
   This PC special icons, wallpaper stretch only no fit modes,
   single monitor desktop. Rename, context menus, wallpaper
   picker, house background landed Build 4.
7. System tray flyouts: volume, network, battery, clock
   calendar, action center, quick settings. Settings app still
   opens from launcher for all of these.
8. Explorer windows themselves: file browsing is Less Retarded
   File Manager job now; Explorer still launchable as fallback.
   Shell namespace extensions, Libraries, This PC view gone
   unless Explorer opened.
9. Context menus on taskbar/desktop, drag files to taskbar
   buttons, shake/snap assist (snap itself is DWM, assist
   flyout is Explorer).
10. Startup apps: Build 4 audits HKCU/HKLM Run keys with
    StartupApproved disabled state plus user/common Startup
    folders, writes %LOCALAPPDATA%\LRWNT\startup-audit.txt,
    flip confirm references it, shell mode launches enabled
    entries itself once per logon hour marker. Still review
    the audit on Penny PC before flip; RunOnce, scheduled
    tasks, and services are Windows, not shell, and keep
    working regardless.
11. U button binary update: placeholder. Public release plus
    SHA256 swap per house standard is next unit.
12. Emergency daemon phase 1 (Rust, pinned, hotkey kill hog):
    scaffold core only, not merged into shell yet.
13. Accessibility: narrator/magnifier are Windows, keep working;
    our taskbar has no screen-reader labels yet.
14. IME/language indicator, pen/touch keyboard button, widgets,
    search box, Copilot button: absent, mostly on purpose.

## Pre-flip checklist, never skip

- Preview mode used for a real session, taskbar/launcher/gamepad
  verified on Penny PC.
- PANIC shortcut tested in preview: registry untouched in
  preview, Explorer launches.
- Flip back shortcut present on Desktop before flipping.
- Startup audit reviewed on Penny PC: Run keys plus Startup
  folders listed in startup-audit.txt, enabled set launches.
- Penny explicit word to flip. Her only system. No exceptions.
