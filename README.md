# Less Retarded Windows NT

**LRWNT** -- short, cryptic, and yes, `LRWNT.COM` is the joke: the
executable, not the domain. A .COM file is 64 KB max, single segment,
loads at offset 100h and just runs. Tiny, pinned, no loader ceremony,
no paging your rescue rope to disk. That is the whole ethos in a
filename.

Vaporwave face: **Windows 2002**. Anachronistic in both directions,
too late to be retro, too early to be modern, a product that should
have existed and got erased.

House sibling of Less Retarded PowerShell and Less Retarded File
Manager. Public repo, because this one definitely gets binary U
updates.

## The idea

Keep the NT kernel. Keep Win32. Keep DWM. Chop everything north of
the hip bones: Explorer, the shell, the taskbar, the start menu,
window management policy. Replace the anointed program with:

- **Rust** native shell components, one process each, where memory
  safety and latency matter.
- **BEAM / Elixir** supervision in a separate process, where fault
  tolerance and hot code reload matter. Every shell component is a
  supervised process; crash it and it restarts in milliseconds;
  hot-swap shell policy without logging out.

Normal Windows programs still run, because they talk to Win32, not
to Explorer. Explorer is just a program Microsoft anointed. Replace
the anointed program, keep the substrate.

NT originally stood for New Technology (and, before marketing got to
it, N-Ten, after the Intel i860 codename; increment every letter of
VMS and you get WNT). This project keeps the NT part honest.

## Manifesto: latency is the product

Everybody prioritizes throughput. Guess what: a large percentage of
computers are owned by humans or live in offices, people go home at
night and sleep, and the machine sits idle. We are not aiming for
24-hour max throughput. That is idiotic. What we want is done, done,
done: when a human is sitting at the keyboard, the machine is
responsive.

Back in the day we had one CPU and 64 KB of system RAM and the thing
responded instantly. There is no reason, in an era where the average
person has six cores chilling and 32 GB of RAM, not to devote one
core and half a gig of RAM to drawing the screen and responding to
mouse and keyboard input. Pin it. Pin the shit. When it comes to
human factors that has vast effects on productivity, so the overall
throughput of the system, now that nobody is raging on it, is better.

**The riot test:** imagine this had shipped for a decade, pinned
human interface, instant response, and then an update removed it so
batch jobs running all night got 3 percent more efficient, while the
machine became a piece of dog shit to use in an office. People would
riot. Flip that around and it tells you there is demand for this.
It is an improvement.

Benchmarks measure what finishes, not what it felt like. A human at
a keyboard is a latency workload with a rage meter, and rage is
throughput loss no benchmark captures. Consumer operating systems
tested like servers is not a defense, it is a confession.

### The incident that started this (2026-12-24)

A browser fork leaked: 638 processes, 74 GB private memory, RAM free
0.28 GB of 31.91 GB, pagefile 76.5 GB in use. Mouse frozen.
Ctrl+Alt+Delete pressed a hundred times: black screen, the secure
desktop paging itself in from disk. The emergency path depended on
the thing that was failing. Twice in one morning.

The hardware is ready for better. Non-maskable interrupts exist.
Linux even has Magic SysRq, kernel-level, Alt+SysRq+F calls the OOM
killer regardless of userspace -- and then distros restrict it by
default and hide it behind an obscure combo, which is functionally
the same as not existing when your mouse will not move.
Ctrl+Alt+Delete is where every human on Earth already looks. Put the
rescue there. Being different for its own sake is prick behavior.

The handler for a rescue path cannot be more than a few hundred
kilobytes. Pin it in RAM. Never take it out. Swapping out your own
rescue rope is architectural malpractice.

Audio is the one path Windows treats as sacred: MMCSS boosts audio
threads above almost everything because a glitching buffer is
audible in a way a lagging mouse apparently is not. You could, in
principle, sonify your windowing toolkit to a Raspberry Pi over an
audio cable and get better scheduling guarantees than the desktop
gets. That is not a serious proposal; it is an indictment.

## AUTOEXEC.BAT was right

AUTOEXEC.BAT and CONFIG.SYS were the last time the boot process was
yours: two text files, you read every line, you knew exactly what
loaded and in what order, and if it broke you edited the line.
HIMEM.SYS, EMM386, FILES=40, squeezing drivers into upper memory
blocks so your game got its 600K conventional.

Compare now: hundreds of services, registry hives, scheduled tasks,
startup items phoning home, and when it breaks you get a spinner.
The machine used to boot by reading your handwriting.

LRWNT brings back a boot file you can read top to bottom:
`LRWNT.BAT`, one readable line per component, in load order, nothing
loads that is not written there. If it is not in the file, it does
not run. That is the most honest feature on the list.

## Phases

1. **Emergency daemon** (`lrwnt-daemon`): tiny Rust service, pinned
   pages (VirtualLock), realtime thread + MMCSS, preallocated
   zero-allocation hot path, global hotkey kills the biggest memory
   hog or a named list, watchdog kills leakers before thrash starts.
   Plum tray icon, U button binary update.
2. **Supervised shell components**: taskbar (AppBar API), launcher,
   window switcher, each its own Rust process under an Elixir
   supervisor tree.
3. **The flip**: shell registry value from Explorer to the LRWNT
   supervisor, Explorer one hotkey away as fallback. Reversible in
   seconds, which matters on your only system.

See PLAN.md for the full phased plan and STATE.json for status.

## House rules

- ASCII only in code, scripts, and specs.
- Plum house visual: wash #17101F, panel #241831, border #4A3560,
  text #E8DFF2, muted #B3A3C7, accent #8E6FB8. Pixel fonts, no
  clipping, no orange, no rainbow.
- U button self-update is standard: save state, pull or binary
  update, verify, swap only on success, restart preserving state,
  old version on failure. Public repo, unauthenticated, SHA256
  mandatory for binary updates.
- Eager install and test upfront, never lazy on-first-use.
- Full listings, never patches.
- SPIT and COMMIT: small verified units, PLAN.md + STATE.json,
  verify then commit then push after every unit.
- The mouse is the boss. The human interface is not one process
  among 600 competing with a leaking browser. They are not peers.


## Build 2 shell first attempt, v0.2.0, 2026-12-26

Run run.bat: tests, build, taskbar preview alongside Explorer.
Launcher features house apps. Desktop flipper shortcuts via
make-desktop-shortcuts.bat. PANIC restore and Ctrl+Alt+E rescue.
Gamepad pointer system-wide while shell runs. See MISSING.md for
honest enumeration vs Explorer. Never flip without rollback
proven and Penny explicit word.


## Build 3 Win+X menu, v0.3.0, 2026-12-26

Penny order: Win+X menu she loves, Installed Apps, Settings,
Task Manager, Terminal, Run, Shutdown/restart/logoff. Always
admin, no admin/non-admin duplicates: one Terminal, elevated
only, Task Manager and Registry Editor elevated too. All Win+X
items duplicated on the start/launcher menu, even with a custom
launcher.txt. Win+X intercepted by low-level keyboard hook in
preview and shell mode, right-click START and tray menu also
open it. Power actions confirm first. Flip still gated.
