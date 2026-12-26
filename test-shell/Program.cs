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
        Console.WriteLine("checks pass=" + _pass +
            " fail=" + _fail);
        return _fail == 0 ? 0 : 1;
    }
}
