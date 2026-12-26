// LRWNT shell core logic. Platform-independent, unit-tested on VM.
// No WinForms, no registry, no P/Invoke in this file. ASCII only.
using System;
using System.Collections.Generic;

namespace LrwShell
{
    public sealed class LauncherEntry
    {
        public string Name = "";
        public string Group = "";
        // Candidate paths tried in order. %PROJECTS% expands to
        // C:\Users\llm_development, %DESKTOP% to the Desktop folder.
        public string[] Candidates = new string[0];
        public string Args = "";
        public bool HouseApp;
        // Always admin, Penny 2026-12-26: no admin/non-admin
        // duplicates. Elevated entries launch with runas verb.
        public bool Elevated;
        // Non-empty for shell actions: run, shutdown, restart,
        // logoff. Resolve returns SELF:<action> for these.
        public string Action = "";
    }

    public static class Catalog
    {
        // House apps featured first, per Penny 2026-12-26: start menu
        // shape copied from Windows, contents only stuff she cares
        // about, home-built apps on it like its own OS.
        public static List<LauncherEntry> Default()
        {
            var list = new List<LauncherEntry>();
            list.Add(House("Less Retarded PowerShell",
                "%PROJECTS%\\less-retarded-powershell\\run.bat"));
            list.Add(House("Less Retarded File Manager",
                "%PROJECTS%\\less-retarded-file-manager\\run.bat"));
            list.Add(House("TreeSize",
                "%PROJECTS%\\treesize\\run.bat"));
            list.Add(House("Goose QT",
                "%PROJECTS%\\goose-qt\\run.bat",
                "%PROJECTS%\\goose_qt\\run.bat"));
            list.Add(House("Cloud Fastlane",
                "%PROJECTS%\\cloud-fastlane\\run.bat"));
            list.Add(House("Diffusion Runner",
                "%PROJECTS%\\diffusion-runner\\run.bat"));
            list.Add(House("Blackbox API",
                "%PROJECTS%\\blackbox-api\\pc-worker\\run.bat"));
            list.Add(House("Finn Game",
                "%PROJECTS%\\finn-game\\run.bat"));
            list.Add(House("Projects Folder",
                "%PROJECTS%"));
            list.Add(House("Desktop Folder",
                "%DESKTOP%"));
            // Win+X items duplicated on start menu, Penny
            // 2026-12-26: duplication acceptable, start at least.
            list.AddRange(WinX());
            list.Add(Sys("File Explorer (fallback)", "explorer.exe"));
            list.Add(Sys("Registry Editor (always admin)",
                "regedit.exe", true));
            list.Add(Sys("Notepad", "notepad.exe"));
            return list;
        }

        private static LauncherEntry House(string name, params string[] c)
        {
            return new LauncherEntry
            {
                Name = name, Group = "HOUSE APPS",
                Candidates = c, HouseApp = true
            };
        }

        private static LauncherEntry Sys(string name, string path,
            bool elevated = false)
        {
            return new LauncherEntry
            {
                Name = name, Group = "SYSTEM",
                Candidates = new[] { path }, HouseApp = false,
                Elevated = elevated
            };
        }

        // Win+X menu, Penny 2026-12-26: she loves Win+X, wants
        // Installed Apps, Settings, Task Manager, Terminal, Run,
        // Shutdown/restart/logoff. Always admin, no admin and
        // non-admin duplicates: one Terminal, elevated only.
        public static List<LauncherEntry> WinX()
        {
            var list = new List<LauncherEntry>();
            list.Add(Wx("Installed Apps",
                "ms-settings:appsfeatures", false, ""));
            list.Add(Wx("Settings", "ms-settings:", false, ""));
            list.Add(Wx("Task Manager", "taskmgr.exe", true, ""));
            list.Add(new LauncherEntry
            {
                Name = "Terminal (always admin)",
                Group = "WIN+X",
                Candidates = new[] { "wt.exe", "powershell.exe" },
                Elevated = true
            });
            list.Add(Wx("Run...", "", false, "run"));
            list.Add(Wx("Shutdown...", "", false, "shutdown"));
            list.Add(Wx("Restart...", "", false, "restart"));
            list.Add(Wx("Log Off...", "", false, "logoff"));
            return list;
        }

        private static LauncherEntry Wx(string name, string path,
            bool elevated, string action)
        {
            return new LauncherEntry
            {
                Name = name, Group = "WIN+X",
                Candidates = path.Length == 0
                    ? new string[0] : new[] { path },
                Elevated = elevated, Action = action
            };
        }

        public static string Expand(string path, string projects,
            string desktop)
        {
            if (path == null) return "";
            return path
                .Replace("%PROJECTS%", projects)
                .Replace("%DESKTOP%", desktop);
        }

        // First existing candidate wins. Bare names (explorer.exe,
        // ms-settings:) pass through for ShellExecute resolution.
        public static string Resolve(LauncherEntry e, string projects,
            string desktop, Func<string, bool> exists)
        {
            if (!string.IsNullOrEmpty(e.Action))
                return "SELF:" + e.Action;
            foreach (string c in e.Candidates)
            {
                string p = Expand(c, projects, desktop);
                if (p.IndexOf('\\') < 0 && p.IndexOf(':') < 0)
                    return p;
                if (p.StartsWith("ms-settings:",
                    StringComparison.OrdinalIgnoreCase))
                    return p;
                if (p.EndsWith(":", StringComparison.Ordinal))
                    return p;
                if (exists(p)) return p;
            }
            return null;
        }

        // launcher.txt: one entry per line, Name | Group | Path | Args
        // Lines starting with # are comments. Unknown shape is an
        // error, never silently skipped.
        public static List<LauncherEntry> ParseLauncher(string text)
        {
            var list = new List<LauncherEntry>();
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] parts = line.Split('|');
                if (parts.Length < 3)
                    throw new FormatException(
                        "launcher line " + (i + 1) +
                        ": want Name | Group | Path");
                list.Add(new LauncherEntry
                {
                    Name = parts[0].Trim(),
                    Group = parts[1].Trim(),
                    Candidates = new[] { parts[2].Trim() },
                    Args = parts.Length > 3 ? parts[3].Trim() : "",
                    HouseApp = parts[1].Trim().Equals("HOUSE APPS",
                        StringComparison.OrdinalIgnoreCase)
                });
            }
            return list;
        }
    }

    public enum WatchdogAction
    {
        DoNothing,
        RestoreExplorer
    }

    public static class WatchdogPolicy
    {
        // Shell crashed or vanished while it is the registered shell
        // and Explorer is not running: restore explorer.exe as shell
        // and launch it. Clean intentional exit (flip back / logout
        // in progress) does nothing. Explorer already running means
        // a human already rescued the session: do nothing.
        public static WatchdogAction Decide(bool shellAlive,
            bool cleanExit, bool explorerRunning,
            bool lrwntIsRegisteredShell)
        {
            if (shellAlive) return WatchdogAction.DoNothing;
            if (cleanExit) return WatchdogAction.DoNothing;
            if (explorerRunning) return WatchdogAction.DoNothing;
            if (!lrwntIsRegisteredShell)
                return WatchdogAction.DoNothing;
            return WatchdogAction.RestoreExplorer;
        }

        // Boot stability: shell must write its stable marker within
        // the window after logon. No marker + no shell = crash on
        // login, restore. Marker present = proven, stand down.
        // Build 5 emergency 2026-12-26: kill switch and preview
        // mode stand the watchdog down completely. Watchdog only
        // ever restores in shell mode, never preview, and never
        // when Penny pulled the kill switch.
        public static WatchdogAction Decide(bool shellAlive,
            bool cleanExit, bool explorerRunning,
            bool lrwntIsRegisteredShell, bool killSwitch,
            bool shellMode)
        {
            if (killSwitch) return WatchdogAction.DoNothing;
            if (!shellMode) return WatchdogAction.DoNothing;
            return Decide(shellAlive, cleanExit, explorerRunning,
                lrwntIsRegisteredShell);
        }

        public static WatchdogAction DecideBoot(bool stableMarker,
            bool shellAlive, double secondsSinceLogon,
            double windowSeconds, bool explorerRunning,
            bool killSwitch, bool shellMode)
        {
            if (killSwitch) return WatchdogAction.DoNothing;
            if (!shellMode) return WatchdogAction.DoNothing;
            return DecideBoot(stableMarker, shellAlive,
                secondsSinceLogon, windowSeconds, explorerRunning);
        }

        public static WatchdogAction DecideBoot(bool stableMarker,
            bool shellAlive, double secondsSinceLogon,
            double windowSeconds, bool explorerRunning)
        {
            if (stableMarker) return WatchdogAction.DoNothing;
            if (shellAlive) return WatchdogAction.DoNothing;
            if (explorerRunning) return WatchdogAction.DoNothing;
            if (secondsSinceLogon < windowSeconds)
                return WatchdogAction.DoNothing;
            return WatchdogAction.RestoreExplorer;
        }
    }

    // Build 5 emergency: two preview taskbars, cant kill, build
    // locked. One instance only, kill-switch file every instance
    // and the watchdog poll, Exit that truly exits.
    public static class KillSwitchCore
    {
        public const string FileName = "KILL-LRWNT.txt";
        public const string MutexName =
            "Local\\LRWNT-Shell-SingleInstance-v1";
        public static bool IsPreviewMode(string mode)
        {
            return mode == "--preview" ||
                mode == "--preview-desktop" ||
                string.IsNullOrEmpty(mode);
        }
        public static bool IsShellMode(string mode)
        {
            return mode == "--shell";
        }
        public static bool NeedsSingleInstance(string mode)
        {
            return IsPreviewMode(mode) || IsShellMode(mode);
        }
        public static bool IsKillMode(string mode)
        {
            return mode == "--kill-all" || mode == "--kill" ||
                mode == "--exit";
        }
        // Running instance sees kill file: exit now, no restore
        // in preview, watchdog stands down in shell mode too.
        public static bool ShouldExit(bool killFilePresent)
        {
            return killFilePresent;
        }
        public static bool WatchdogStandsDown(
            bool killFilePresent, bool shellMode)
        {
            return killFilePresent || !shellMode;
        }
    }

    public sealed class FlipPlan
    {
        public string CurrentShell = "";
        public string NewShell = "";
        public bool AlreadyThere;
        public bool NeedsConfirm = true;
        public string ConfirmText = "";
    }

    public static class Flip
    {
        public const string ExplorerShell = "explorer.exe";

        public static bool IsLrwnt(string shellValue)
        {
            if (string.IsNullOrEmpty(shellValue)) return false;
            return shellValue.IndexOf("LrwShell",
                StringComparison.OrdinalIgnoreCase) >= 0
                || shellValue.IndexOf("lrwnt",
                StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static FlipPlan ToLrwnt(string current, string exePath)
        {
            string target = "\"" + exePath + "\" --shell";
            return new FlipPlan
            {
                CurrentShell = current ?? "",
                NewShell = target,
                AlreadyThere = IsLrwnt(current),
                ConfirmText =
                    "Flip the Windows shell to LRWNT?\n\n" +
                    "Current shell: " + (current ?? "(none)") + "\n" +
                    "New shell: " + target + "\n\n" +
                    "You will be logged out. Log back in to LRWNT.\n" +
                    "Rollback: PANIC restore Explorer shortcut, " +
                    "Ctrl+Alt+E in the shell, or the watchdog " +
                    "auto-restores explorer.exe if the shell crashes.\n\n" +
                    "Are you fucking sure bro?"
            };
        }

        public static FlipPlan ToExplorer(string current)
        {
            return new FlipPlan
            {
                CurrentShell = current ?? "",
                NewShell = ExplorerShell,
                AlreadyThere = string.Equals(
                    (current ?? "").Trim(), ExplorerShell,
                    StringComparison.OrdinalIgnoreCase),
                ConfirmText =
                    "Flip the Windows shell back to Explorer?\n\n" +
                    "Current shell: " + (current ?? "(none)") + "\n" +
                    "New shell: explorer.exe\n\n" +
                    "You will be logged out. Log back in to " +
                    "normal Windows.\n\nAre you fucking sure bro?"
            };
        }
    }

    public static class WindowFilter
    {
        // Taskbar buttons: visible, titled, not tool windows, not
        // our own shell windows.
        public static bool ShowOnTaskbar(bool visible, string title,
            bool toolWindow, bool ownProcess)
        {
            if (!visible) return false;
            if (toolWindow) return false;
            if (ownProcess) return false;
            if (string.IsNullOrWhiteSpace(title)) return false;
            return true;
        }

        public static string ButtonLabel(string title, int max)
        {
            if (title == null) return "";
            string t = title.Trim();
            if (t.Length <= max) return t;
            return t.Substring(0, max - 3) + "...";
        }
    }

    public static class ClockText
    {
        public static string Format(DateTime now)
        {
            return now.ToString("h:mm tt") + "\n" +
                now.ToString("ddd MMM d");
        }
    }
}

namespace LrwShell
{
    public static class GamepadCurve
    {
        // Precision curve: fine near center, fast at edge.
        // Input -1..1, deadzone 0.12, output px per 16ms tick.
        public static double Curve(double v)
        {
            double a = Math.Abs(v);
            if (a < 0.12) return 0;
            double t = (a - 0.12) / 0.88;
            double px = 1.5 * t + 26.0 * t * t * t;
            return Math.Sign(v) * px;
        }
    }
}

namespace LrwShell
{
    public static class TriggerSpeed
    {
        // Penny trigger idea 2026-12-26, configurable, analog
        // proportional not binary. Left trigger slows pointer
        // for precision dial-in, right trigger speeds pointer
        // to gun to the vicinity, release returns normal.
        // Trigger values 0..255. LT full = 0.15x, RT full = 4x.
        // Both pulled: effects multiply, can cancel to near 1x.
        public static double Multiplier(int leftTrigger,
            int rightTrigger)
        {
            double lt = Clamp01(leftTrigger / 255.0);
            double rt = Clamp01(rightTrigger / 255.0);
            double slow = 1.0 - 0.85 * lt;
            double fast = 1.0 + 3.0 * rt;
            return slow * fast;
        }

        private static double Clamp01(double v)
        {
            if (v < 0) return 0;
            if (v > 1) return 1;
            return v;
        }

        // Magnifier while LT held: optional, default off until
        // Penny tries it. Config line magnifier=on enables.
        public static bool MagnifierEnabled(string configText)
        {
            if (string.IsNullOrEmpty(configText)) return false;
            bool on = false;
            foreach (string raw in configText.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Equals("magnifier=on",
                    StringComparison.OrdinalIgnoreCase))
                    on = true;
                if (line.Equals("magnifier=off",
                    StringComparison.OrdinalIgnoreCase))
                    on = false;
            }
            return on;
        }
    }
}

namespace LrwShell
{
    public static class PowerPlan
    {
        // Shutdown/restart/logoff always confirm first.
        public static string ConfirmText(string action)
        {
            if (action == "shutdown")
                return "Shut down the computer now?\n\n" +
                    "Unsaved work will be lost.\n\n" +
                    "Are you fucking sure bro?";
            if (action == "restart")
                return "Restart the computer now?\n\n" +
                    "Unsaved work will be lost.\n\n" +
                    "Are you fucking sure bro?";
            if (action == "logoff")
                return "Log off now?\n\n" +
                    "Unsaved work will be lost.\n\n" +
                    "Are you fucking sure bro?";
            return "";
        }

        // shutdown.exe arguments, empty for logoff (ExitWindowsEx).
        public static string ShutdownArgs(string action)
        {
            if (action == "shutdown") return "/s /t 0";
            if (action == "restart") return "/r /t 0";
            return "";
        }

        public static bool IsPowerAction(string action)
        {
            return action == "shutdown" || action == "restart"
                || action == "logoff";
        }
    }

    public static class RunCommand
    {
        // Run dialog input: trimmed, empty means do nothing.
        public static string Normalize(string input)
        {
            if (input == null) return "";
            return input.Trim();
        }
    }
}

namespace LrwShell
{
    // Build 4 freestanding desktop, Penny 2026-12-26: own
    // desktop surface, wallpaper or house background, icons,
    // right-click menu. Explorer goes away in shell mode.
    public static class DesktopCore
    {
        // Icon label: hide shortcut extensions, keep the rest.
        public static string Label(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return "";
            string[] hide = { ".lnk", ".url", ".website" };
            foreach (string ext in hide)
                if (fileName.EndsWith(ext,
                    StringComparison.OrdinalIgnoreCase))
                    return fileName.Substring(0,
                        fileName.Length - ext.Length);
            return fileName;
        }

        // Sort: folders first, then name. Stable, predictable.
        public static int Compare(string a, bool aDir,
            string b, bool bDir)
        {
            if (aDir != bDir) return aDir ? -1 : 1;
            return string.Compare(a, b,
                StringComparison.OrdinalIgnoreCase);
        }

        // Grid position, column-major like Windows desktop:
        // fill down a column, then next column right.
        public static void GridPos(int index, int rows,
            int cellW, int cellH, int pad,
            out int x, out int y)
        {
            if (rows < 1) rows = 1;
            int col = index / rows;
            int row = index % rows;
            x = pad + col * cellW;
            y = pad + row * cellH;
        }

        public static int RowsFor(int height, int cellH, int pad)
        {
            int rows = (height - pad * 2) / cellH;
            return rows < 1 ? 1 : rows;
        }

        // config.txt wallpaper=<path> or wallpaper=house.
        // Last line wins. Empty means house background.
        public static string WallpaperSetting(string configText)
        {
            string found = "";
            if (string.IsNullOrEmpty(configText)) return found;
            foreach (string raw in configText.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("wallpaper=",
                    StringComparison.OrdinalIgnoreCase))
                    found = line.Substring(10).Trim();
            }
            return found;
        }

        public static bool UseHouseBackground(string setting,
            bool fileExists)
        {
            if (string.IsNullOrEmpty(setting)) return true;
            if (setting.Equals("house",
                StringComparison.OrdinalIgnoreCase)) return true;
            return !fileExists;
        }

        // Right-click desktop menu, in order. Actions are
        // handled by DesktopForm / Program.RunMode.
        public static string[] MenuItems()
        {
            return new[]
            {
                "Refresh desktop",
                "Open Desktop folder",
                "New folder",
                "New text file",
                "-",
                "Launcher (START)",
                "Win+X menu",
                "Terminal (always admin)",
                "Run...",
                "-",
                "Choose wallpaper...",
                "House background",
                "Startup apps audit...",
                "-",
                "Flip back to Explorer...",
                "PANIC restore Explorer now",
                "Exit LRWNT (kill switch)"
            };
        }
    }

    // Startup-apps audit, critical pre-flip: Explorer runs Run
    // keys and Startup folders at logon. A custom shell must
    // run them itself or things Penny needs silently stop.
    public sealed class StartupEntry
    {
        public string Source = "";   // HKCU Run, Startup folder...
        public string Name = "";
        public string Command = "";
        public bool Enabled = true;
    }

    public static class StartupCore
    {
        // StartupApproved registry value: first byte 2 = enabled,
        // 3 = disabled. Missing value means enabled.
        public static bool ApprovedEnabled(byte[] value)
        {
            if (value == null || value.Length == 0) return true;
            return value[0] != 3;
        }

        // Skip our own shell and Explorer from the launch list.
        public static bool ShouldLaunch(StartupEntry e)
        {
            if (e == null || !e.Enabled) return false;
            string c = (e.Command ?? "").ToLowerInvariant();
            if (c.Contains("lrwshell")) return false;
            if (c.Trim() == "explorer.exe") return false;
            return c.Trim().Length > 0;
        }

        // Dedupe same name+command across sources, keep first.
        public static List<StartupEntry> Dedupe(
            List<StartupEntry> entries)
        {
            var seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var outList = new List<StartupEntry>();
            foreach (var e in entries)
            {
                string key = e.Name + "|" + e.Command;
                if (seen.Add(key)) outList.Add(e);
            }
            return outList;
        }

        public static string Report(List<StartupEntry> entries,
            string when)
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("LRWNT startup apps audit, " + when);
            sb.AppendLine("Explorer runs these at logon. In LRWNT " +
                "shell mode, LRWNT runs the enabled ones itself.");
            sb.AppendLine("Review anything you do not recognize " +
                "BEFORE flipping. Disabled entries stay disabled.");
            sb.AppendLine("");
            int enabled = 0;
            foreach (var e in entries)
            {
                if (ShouldLaunch(e)) enabled++;
                sb.AppendLine((e.Enabled ? "[enabled]  " :
                    "[disabled] ") + e.Source + " | " + e.Name);
                sb.AppendLine("    " + e.Command);
            }
            sb.AppendLine("");
            sb.AppendLine("Total listed: " + entries.Count +
                ". LRWNT will launch at logon: " + enabled + ".");
            return sb.ToString();
        }
    }
}
