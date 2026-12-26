using System;
using LrwShell;

internal static class Program
{
    private static int _pass, _fail;
    private static void Check(bool ok, string name)
    {
        if (ok) { _pass++; Console.WriteLine("PASS " + name); }
        else { _fail++; Console.WriteLine("FAIL " + name); }
    }

    private static int Main()
    {
        var cat = Catalog.Default();
        Check(cat.Count >= 14, "catalog size");
        Check(cat[0].HouseApp, "house apps featured first");
        bool hasLrfm = false, hasGoose = false, hasDiff = false;
        foreach (var e in cat)
        {
            if (e.Name.Contains("File Manager")) hasLrfm = true;
            if (e.Name.Contains("Goose")) hasGoose = true;
            if (e.Name.Contains("Diffusion")) hasDiff = true;
        }
        Check(hasLrfm && hasGoose && hasDiff, "house entries present");
        Check(Catalog.Expand("%PROJECTS%\\x", "P", "D") == "P\\x",
            "expand projects");
        var e1 = new LauncherEntry
        {
            Name = "t",
            Candidates = new[] { "%PROJECTS%\\a\\run.bat",
                "%PROJECTS%\\b\\run.bat" }
        };
        Check(Catalog.Resolve(e1, "P", "D",
            p => p.Contains("\\b\\")) == "P\\b\\run.bat",
            "resolve first existing");
        Check(Catalog.Resolve(e1, "P", "D", p => false) == null,
            "resolve missing null");
        var bare = new LauncherEntry
        { Name = "x", Candidates = new[] { "explorer.exe" } };
        Check(Catalog.Resolve(bare, "P", "D", p => false) ==
            "explorer.exe", "bare name passes through");
        var parsed = Catalog.ParseLauncher(
            "# c\nFoo | HOUSE APPS | %PROJECTS%\\foo\\run.bat\n" +
            "Bar | SYSTEM | notepad.exe | a.txt\n");
        Check(parsed.Count == 2 && parsed[0].HouseApp &&
            parsed[1].Args == "a.txt", "launcher parse");
        bool threw = false;
        try { Catalog.ParseLauncher("bogus line\n"); }
        catch { threw = true; }
        Check(threw, "launcher rejects bad line");

        Check(WatchdogPolicy.Decide(false, false, false, true) ==
            WatchdogAction.RestoreExplorer, "watchdog crash restore");
        Check(WatchdogPolicy.Decide(true, false, false, true) ==
            WatchdogAction.DoNothing, "watchdog alive quiet");
        Check(WatchdogPolicy.Decide(false, true, false, true) ==
            WatchdogAction.DoNothing, "watchdog clean exit quiet");
        Check(WatchdogPolicy.Decide(false, false, true, true) ==
            WatchdogAction.DoNothing, "watchdog explorer up quiet");
        Check(WatchdogPolicy.Decide(false, false, false, false) ==
            WatchdogAction.DoNothing, "watchdog not shell quiet");
        Check(WatchdogPolicy.DecideBoot(false, false, 60, 45,
            false) == WatchdogAction.RestoreExplorer,
            "boot crash restore");
        Check(WatchdogPolicy.DecideBoot(true, false, 60, 45,
            false) == WatchdogAction.DoNothing,
            "boot stable quiet");
        Check(WatchdogPolicy.DecideBoot(false, false, 10, 45,
            false) == WatchdogAction.DoNothing,
            "boot window quiet");

        var plan = Flip.ToLrwnt("explorer.exe",
            @"C:\x\LrwShell.exe");
        Check(!plan.AlreadyThere &&
            plan.NewShell.Contains("--shell") &&
            plan.ConfirmText.Contains("Are you fucking sure bro?"),
            "flip to lrwnt plan");
        Check(Flip.ToLrwnt("\"C:\\x\\LrwShell.exe\" --shell",
            @"C:\x\LrwShell.exe").AlreadyThere,
            "flip already lrwnt");
        Check(Flip.ToExplorer("explorer.exe").AlreadyThere,
            "flip already explorer");
        Check(!Flip.ToExplorer("\"C:\\x\\LrwShell.exe\" --shell")
            .AlreadyThere, "flip back needed");

        Check(WindowFilter.ShowOnTaskbar(true, "Foo", false,
            false), "taskbar shows normal");
        Check(!WindowFilter.ShowOnTaskbar(true, "Foo", true,
            false), "taskbar hides tool");
        Check(!WindowFilter.ShowOnTaskbar(true, "", false,
            false), "taskbar hides untitled");
        Check(!WindowFilter.ShowOnTaskbar(false, "Foo", false,
            false), "taskbar hides invisible");
        Check(WindowFilter.ButtonLabel(
            "123456789012345678901234567890", 28).EndsWith("..."),
            "label truncates");

        Check(GamepadCurve.Curve(0.05) == 0, "pad deadzone");
        Check(GamepadCurve.Curve(0.3) > 0 &&
            GamepadCurve.Curve(0.3) < 2, "pad fine near center");
        Check(GamepadCurve.Curve(1.0) > 20, "pad fast at edge");
        Check(GamepadCurve.Curve(-1.0) < -20, "pad negative");
        Check(GamepadCurve.Curve(0.6) > GamepadCurve.Curve(0.3) * 3,
            "pad curve nonlinear");

        Check(Math.Abs(TriggerSpeed.Multiplier(0,0)-1.0)<0.001,
            "trigger release normal");
        Check(TriggerSpeed.Multiplier(255,0) < 0.2,
            "LT full slow dial-in");
        Check(TriggerSpeed.Multiplier(0,255) > 3.9,
            "RT full fast gun");
        Check(TriggerSpeed.Multiplier(128,0) >
            TriggerSpeed.Multiplier(255,0) &&
            TriggerSpeed.Multiplier(128,0) < 1.0,
            "LT analog proportional");
        Check(TriggerSpeed.Multiplier(0,128) > 1.0 &&
            TriggerSpeed.Multiplier(0,128) <
            TriggerSpeed.Multiplier(0,255),
            "RT analog proportional");
        Check(!TriggerSpeed.MagnifierEnabled(""),
            "magnifier default off");
        Check(TriggerSpeed.MagnifierEnabled("magnifier=on"),
            "magnifier opt in");
        Check(!TriggerSpeed.MagnifierEnabled(
            "magnifier=on\nmagnifier=off"),
            "magnifier last wins off");

        // Build 3 Win+X, always admin, no duplicates.
        var wx = Catalog.WinX();
        Check(wx.Count == 8, "winx eight items");
        string[] want = { "Installed Apps", "Settings",
            "Task Manager", "Terminal", "Run", "Shutdown",
            "Restart", "Log Off" };
        bool allWant = true;
        foreach (string w in want)
        {
            bool found = false;
            foreach (var e in wx)
                if (e.Name.Contains(w)) found = true;
            if (!found) allWant = false;
        }
        Check(allWant, "winx items present");
        int terminals = 0; bool termElevated = false;
        foreach (var e in cat)
            if (e.Name.Contains("Terminal"))
            { terminals++; termElevated = e.Elevated; }
        Check(terminals == 1 && termElevated,
            "one terminal always admin no duplicate");
        bool startHasWinX = true;
        foreach (var e in wx)
        {
            bool found = false;
            foreach (var c in cat)
                if (c.Name == e.Name && c.Group == "WIN+X")
                    found = true;
            if (!found) startHasWinX = false;
        }
        Check(startHasWinX, "winx duplicated on start menu");
        Check(Catalog.Resolve(wx[0], "P", "D", p => false) ==
            "ms-settings:appsfeatures", "installed apps uri");
        Check(Catalog.Resolve(wx[4], "P", "D", p => false) ==
            "SELF:run", "run action resolve");
        Check(wx[2].Elevated, "task manager always admin");
        Check(PowerPlan.ConfirmText("shutdown")
            .Contains("Are you fucking sure bro?"),
            "shutdown confirms");
        Check(PowerPlan.ShutdownArgs("shutdown") == "/s /t 0" &&
            PowerPlan.ShutdownArgs("restart") == "/r /t 0" &&
            PowerPlan.ShutdownArgs("logoff") == "",
            "power args");
        Check(PowerPlan.IsPowerAction("restart") &&
            !PowerPlan.IsPowerAction("run"), "power action set");
        Check(RunCommand.Normalize("  notepad  ") == "notepad" &&
            RunCommand.Normalize("   ") == "" &&
            RunCommand.Normalize(null) == "", "run normalize");
        // Build 4 freestanding desktop + startup audit.
        Check(DesktopCore.Label("Foo.lnk") == "Foo" &&
            DesktopCore.Label("a.txt") == "a.txt" &&
            DesktopCore.Label("x.URL") == "x", "desktop labels");
        Check(DesktopCore.Compare("z", true, "a", false) < 0 &&
            DesktopCore.Compare("a", false, "b", false) < 0,
            "desktop sort folders first");
        int gx, gy;
        DesktopCore.GridPos(0, 5, 112, 100, 14, out gx, out gy);
        Check(gx == 14 && gy == 14, "grid first cell");
        DesktopCore.GridPos(5, 5, 112, 100, 14, out gx, out gy);
        Check(gx == 126 && gy == 14, "grid column major");
        Check(DesktopCore.RowsFor(700, 100, 14) == 6,
            "grid rows");
        Check(DesktopCore.WallpaperSetting(
            "wallpaper=C:\\a.jpg\nwallpaper=house") == "house",
            "wallpaper last wins");
        Check(DesktopCore.UseHouseBackground("", false) &&
            DesktopCore.UseHouseBackground("house", true) &&
            DesktopCore.UseHouseBackground("C:\\gone.jpg", false) &&
            !DesktopCore.UseHouseBackground("C:\\a.jpg", true),
            "house background fallback");
        bool menuOk = false;
        foreach (string m in DesktopCore.MenuItems())
            if (m.Contains("PANIC")) menuOk = true;
        Check(menuOk && DesktopCore.MenuItems().Length >= 14,
            "desktop right-click menu");
        Check(StartupCore.ApprovedEnabled(null) &&
            StartupCore.ApprovedEnabled(new byte[]{2}) &&
            !StartupCore.ApprovedEnabled(new byte[]{3}),
            "startup approved byte");
        var se = new StartupEntry { Source="HKCU Run",
            Name="x", Command="C:\\x.exe", Enabled=true };
        var sd = new StartupEntry { Source="HKCU Run",
            Name="y", Command="C:\\y.exe", Enabled=false };
        var ss = new StartupEntry { Source="HKCU Run",
            Name="self", Command="LrwShell.exe --shell",
            Enabled=true };
        Check(StartupCore.ShouldLaunch(se) &&
            !StartupCore.ShouldLaunch(sd) &&
            !StartupCore.ShouldLaunch(ss), "startup launch filter");
        var dup = StartupCore.Dedupe(new System.Collections.
            Generic.List<StartupEntry>{se, se, sd});
        Check(dup.Count == 2, "startup dedupe");
        string rep = StartupCore.Report(dup, "now");
        Check(rep.Contains("will launch at logon: 1") &&
            rep.Contains("[disabled]"), "startup report");
        // Build 5 emergency kill switch / single instance.
        Check(KillSwitchCore.NeedsSingleInstance("--preview") &&
            KillSwitchCore.NeedsSingleInstance("--preview-desktop") &&
            KillSwitchCore.NeedsSingleInstance("--shell") &&
            !KillSwitchCore.NeedsSingleInstance("--watchdog") &&
            !KillSwitchCore.NeedsSingleInstance("--kill-all"),
            "single instance modes");
        Check(KillSwitchCore.IsKillMode("--kill-all") &&
            KillSwitchCore.IsKillMode("--exit") &&
            !KillSwitchCore.IsKillMode("--preview"),
            "kill modes");
        Check(KillSwitchCore.ShouldExit(true) &&
            !KillSwitchCore.ShouldExit(false), "kill file exits");
        Check(KillSwitchCore.WatchdogStandsDown(true, true) &&
            KillSwitchCore.WatchdogStandsDown(false, false) &&
            !KillSwitchCore.WatchdogStandsDown(false, true),
            "watchdog stands down kill or preview");
        Check(WatchdogPolicy.Decide(false, false, false, true,
            true, true) == WatchdogAction.DoNothing,
            "watchdog kill switch no restore");
        Check(WatchdogPolicy.Decide(false, false, false, true,
            false, false) == WatchdogAction.DoNothing,
            "watchdog preview no restore");
        Check(WatchdogPolicy.Decide(false, false, false, true,
            false, true) == WatchdogAction.RestoreExplorer,
            "watchdog shell crash still restores");
        Check(WatchdogPolicy.DecideBoot(false, false, 60, 45,
            false, true, true) == WatchdogAction.DoNothing &&
            WatchdogPolicy.DecideBoot(false, false, 60, 45,
            false, false, false) == WatchdogAction.DoNothing,
            "boot kill or preview no restore");
        bool exitMenu = false;
        foreach (string m in DesktopCore.MenuItems())
            if (m.Contains("Exit LRWNT")) exitMenu = true;
        Check(exitMenu, "desktop exit kill switch menu");
        Check(KillSwitchCore.FileName == "KILL-LRWNT.txt" &&
            KillSwitchCore.MutexName.Contains("SingleInstance"),
            "kill file and mutex names");
        Console.WriteLine("checks pass=" + _pass +
            " fail=" + _fail);
        return _fail == 0 ? 0 : 1;
    }
}
