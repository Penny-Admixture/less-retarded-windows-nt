// LRWNT shell, Build 2, v0.2.0. First attempt, Penny order
// 2026-12-26. Taskbar, launcher, desktop icons, clock, own tray
// icon, shell flipper with confirm, watchdog auto-restore,
// panic restore, gamepad pointer. ASCII only. Plum house visual.
//
// Modes:
//   (none) / --preview   taskbar alongside Explorer, no flip
//   --shell              run as the registered Windows shell
//   --flip-to-lrwnt      confirm, set Winlogon Shell, log out
//   --flip-to-explorer   confirm, set explorer.exe, log out
//   --panic-restore      no confirm: registry back to explorer.exe
//                        and launch Explorer right now
//   --watchdog <pid>     watch shell pid, auto-restore on crash
//   --make-shortcuts     Desktop flipper shortcuts
//   --selftest           print catalog and flip plans, exit
//
// NEVER flip Penny shell without her explicit word after rollback
// proven. This program only flips when a human clicks the flipper
// and answers the confirm. Preview mode touches no registry.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LrwShell
{
    internal static class Theme
    {
        public static readonly Color Wash = Color.FromArgb(0x17, 0x10, 0x1F);
        public static readonly Color Panel = Color.FromArgb(0x24, 0x18, 0x31);
        public static readonly Color Border = Color.FromArgb(0x4A, 0x35, 0x60);
        public static readonly Color Text = Color.FromArgb(0xE8, 0xDF, 0xF2);
        public static readonly Color Muted = Color.FromArgb(0xB3, 0xA3, 0xC7);
        public static readonly Color Accent = Color.FromArgb(0x8E, 0x6F, 0xB8);
        public static Font F(float size)
        {
            return new Font("Segoe UI", size, FontStyle.Bold);
        }
        public static Button Btn(string text, float size)
        {
            var b = new Button
            {
                Text = text, Font = F(size), ForeColor = Text,
                BackColor = Panel, FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand, AutoSize = false
            };
            b.FlatAppearance.BorderColor = Border;
            b.FlatAppearance.BorderSize = 1;
            return b;
        }
    }

    internal static class Paths
    {
        public static string Projects = @"C:\Users\llm_development";
        public static string Desktop
        {
            get
            {
                string d = Environment.GetFolderPath(
                    Environment.SpecialFolder.DesktopDirectory);
                return string.IsNullOrEmpty(d)
                    ? Projects + @"\Desktop" : d;
            }
        }
        public static string StateDir
        {
            get
            {
                string d = Path.Combine(
                    Environment.GetFolderPath(
                        Environment.SpecialFolder.LocalApplicationData),
                    "LRWNT");
                Directory.CreateDirectory(d);
                return d;
            }
        }
        public static string Exe
        {
            get { return Application.ExecutablePath; }
        }
    }

    internal static class ShellReg
    {
        private const string Key =
            @"Software\Microsoft\Windows NT\CurrentVersion\Winlogon";
        public static string Current()
        {
            using (var k = Registry.CurrentUser.OpenSubKey(Key))
            {
                if (k == null) return "";
                object v = k.GetValue("Shell");
                return v == null ? "" : v.ToString();
            }
        }
        public static void Set(string value)
        {
            // Backup before every change. Rollback is a file, not
            // a memory.
            try
            {
                File.WriteAllText(Path.Combine(Paths.StateDir,
                    "shell-backup.txt"),
                    DateTime.Now.ToString("o") + " was: " +
                    Current() + "\nset to: " + value + "\n");
            }
            catch { }
            using (var k = Registry.CurrentUser.CreateSubKey(Key))
                k.SetValue("Shell", value, RegistryValueKind.String);
        }
    }

    internal static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumProc cb, IntPtr p);
        public delegate bool EnumProc(IntPtr h, IntPtr p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr h,
            StringBuilder s, int max);
        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr h,
            out uint pid);
        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr h, uint msg,
            IntPtr w, IntPtr l);
        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr h, int id,
            uint mods, uint vk);
        [DllImport("user32.dll")]
        public static extern bool ExitWindowsEx(uint flags,
            uint reason);
        [DllImport("shell32.dll")]
        public static extern uint SHAppBarMessage(uint msg,
            ref AppBarData data);
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect
        {
            public int Left, Top, Right, Bottom;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct AppBarData
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public Rect rc;
            public IntPtr lParam;
        }
        // XInput gamepad.
        [DllImport("xinput1_4.dll")]
        public static extern uint XInputGetState(uint index,
            ref XInputState state);
        [StructLayout(LayoutKind.Sequential)]
        public struct XInputGamepad
        {
            public ushort Buttons;
            public byte LeftTrigger, RightTrigger;
            public short ThumbLX, ThumbLY, ThumbRX, ThumbRY;
        }
        [StructLayout(LayoutKind.Sequential)]
        public struct XInputState
        {
            public uint Packet;
            public XInputGamepad Gamepad;
        }
        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")]
        public static extern void mouse_event(uint flags, uint dx,
            uint dy, uint data, IntPtr extra);
        public const uint MOUSE_LEFTDOWN = 0x0002;
        public const uint MOUSE_LEFTUP = 0x0004;
        public const uint MOUSE_RIGHTDOWN = 0x0008;
        public const uint MOUSE_RIGHTUP = 0x0010;
        public const uint MOUSE_WHEEL = 0x0800;
        public const int SW_RESTORE = 9;
        public const int SW_MINIMIZE = 6;
        public const uint WM_CLOSE = 0x0010;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
    }

    internal sealed class WinEntry
    {
        public IntPtr H;
        public string Title = "";
    }

    internal static class WindowsList
    {
        public static List<WinEntry> Running()
        {
            var list = new List<WinEntry>();
            int self = Process.GetCurrentProcess().Id;
            Native.EnumWindows((h, p) =>
            {
                var sb = new StringBuilder(512);
                Native.GetWindowText(h, sb, 512);
                uint pid;
                Native.GetWindowThreadProcessId(h, out pid);
                int ex = Native.GetWindowLong(h,
                    Native.GWL_EXSTYLE);
                bool tool = (ex & Native.WS_EX_TOOLWINDOW) != 0;
                if (WindowFilter.ShowOnTaskbar(
                    Native.IsWindowVisible(h), sb.ToString(),
                    tool, pid == (uint)self))
                    list.Add(new WinEntry
                    { H = h, Title = sb.ToString() });
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public static void Activate(IntPtr h)
        {
            if (Native.IsIconic(h))
                Native.ShowWindow(h, Native.SW_RESTORE);
            Native.SetForegroundWindow(h);
        }
    }

    // Gamepad pointer, Penny idea 2026-12-26. Left stick moves
    // pointer with precision curve, right stick scrolls, A left
    // click, B right click / back, RT drag (hold left), LT scroll
    // modifier hold, Start confirms (left click in menus = A too),
    // Back toggles. Hotkey Ctrl+Alt+G toggles. System-wide while
    // shell runs because it drives the real cursor.
    internal sealed class GamepadPointer : IDisposable
    {
        public bool Enabled = true;
        private readonly System.Windows.Forms.Timer _timer;
        private ushort _prevButtons;
        private bool _dragging;
        private double _fracX, _fracY, _scrollAcc;
        public event Action<bool> Toggled;

        public const ushort BTN_A = 0x1000;
        public const ushort BTN_B = 0x2000;
        public const ushort BTN_BACK = 0x0020;
        public const ushort BTN_START = 0x0010;
        public const ushort BTN_LB = 0x0100;
        public const ushort BTN_RB = 0x0200;

        public GamepadPointer()
        {
            _timer = new System.Windows.Forms.Timer
            { Interval = 16 };
            _timer.Tick += (s, e) => Tick();
            _timer.Start();
        }

        public void Toggle()
        {
            Enabled = !Enabled;
            if (!Enabled && _dragging)
            {
                Native.mouse_event(Native.MOUSE_LEFTUP, 0, 0, 0,
                    IntPtr.Zero);
                _dragging = false;
            }
            if (Toggled != null) Toggled(Enabled);
        }

        public static double Curve(double v)
        { return GamepadCurve.Curve(v); }

        private void Tick()
        {
            var st = new Native.XInputState();
            uint r;
            try { r = Native.XInputGetState(0, ref st); }
            catch { return; }
            if (r != 0) return;
            var g = st.Gamepad;
            ushort pressed = (ushort)(g.Buttons & ~_prevButtons);
            _prevButtons = g.Buttons;
            if ((pressed & BTN_BACK) != 0) Toggle();
            if (!Enabled) return;
            // A held = left button held, so hold A to drag.
            bool aDown = (g.Buttons & BTN_A) != 0 ||
                (g.Buttons & BTN_START) != 0;
            if (aDown && !_dragging)
            {
                Native.mouse_event(Native.MOUSE_LEFTDOWN, 0, 0, 0,
                    IntPtr.Zero);
                _dragging = true;
            }
            if (!aDown && _dragging)
            {
                Native.mouse_event(Native.MOUSE_LEFTUP, 0, 0, 0,
                    IntPtr.Zero);
                _dragging = false;
            }
            if ((pressed & BTN_B) != 0)
                Click(Native.MOUSE_RIGHTDOWN,
                    Native.MOUSE_RIGHTUP);
            // Triggers are analog speed, Penny 2026-12-26:
            // LT slows for dial-in, RT guns to vicinity.
            double speed = TriggerSpeed.Multiplier(
                g.LeftTrigger, g.RightTrigger);
            Magnifier.Update(g.LeftTrigger > 40);
            double lx = g.ThumbLX / 32767.0;
            double ly = g.ThumbLY / 32767.0;
            {
                _fracX += Curve(lx) * speed;
                _fracY += Curve(-ly) * speed;
                int dx = (int)_fracX, dy = (int)_fracY;
                _fracX -= dx; _fracY -= dy;
                if (dx != 0 || dy != 0)
                {
                    Point p;
                    if (Native.GetCursorPos(out p))
                        Native.SetCursorPos(p.X + dx, p.Y + dy);
                }
            }
            // Right stick scrolls. LB/RB page scroll.
            Scroll((g.ThumbRY / 32767.0) * 10.0);
            if ((pressed & BTN_RB) != 0) Scroll(-40);
            if ((pressed & BTN_LB) != 0) Scroll(40);
        }

        private void Scroll(double amount)
        {
            if (Math.Abs(amount) < 0.12) return;
            _scrollAcc += amount;
            int notches = (int)_scrollAcc;
            if (notches == 0) return;
            _scrollAcc -= notches;
            Native.mouse_event(Native.MOUSE_WHEEL, 0, 0,
                (uint)(notches * 12), IntPtr.Zero);
        }

        private static void Click(uint down, uint up)
        {
            Native.mouse_event(down, 0, 0, 0, IntPtr.Zero);
            Native.mouse_event(up, 0, 0, 0, IntPtr.Zero);
        }

        public void Dispose()
        {
            _timer.Stop();
            _timer.Dispose();
        }
    }


    // Optional magnifying lens while LT held, default off.
    // Enable with magnifier=on in %LOCALAPPDATA%\LRWNT\config.txt
    internal static class Magnifier
    {
        private static Form _form;
        private static PictureBox _box;
        private static bool? _enabled;
        public static bool Enabled
        {
            get
            {
                if (_enabled == null)
                {
                    string cfg = Path.Combine(Paths.StateDir,
                        "config.txt");
                    _enabled = File.Exists(cfg) &&
                        TriggerSpeed.MagnifierEnabled(
                            File.ReadAllText(cfg));
                }
                return _enabled.Value;
            }
        }
        public static void Update(bool ltHeld)
        {
            if (!Enabled) return;
            if (!ltHeld)
            {
                if (_form != null) _form.Hide();
                return;
            }
            if (_form == null)
            {
                _box = new PictureBox
                { Dock = DockStyle.Fill,
                  SizeMode = PictureBoxSizeMode.StretchImage };
                _form = new Form
                {
                    Text = "LRWNT magnifier",
                    FormBorderStyle = FormBorderStyle.FixedToolWindow,
                    Size = new Size(360, 360), TopMost = true,
                    ShowInTaskbar = false,
                    StartPosition = FormStartPosition.Manual,
                    Location = new Point(12, 12)
                };
                _form.Controls.Add(_box);
            }
            Point p;
            if (!Native.GetCursorPos(out p)) return;
            var bmp = new Bitmap(120, 120);
            using (var gr = Graphics.FromImage(bmp))
                gr.CopyFromScreen(p.X - 60, p.Y - 60, 0, 0,
                    new Size(120, 120));
            var old = _box.Image;
            _box.Image = bmp;
            if (old != null) old.Dispose();
            if (!_form.Visible) _form.Show();
        }
    }

    internal sealed class LauncherForm : Form
    {
        public LauncherForm(Action<string> launch)
        {
            Text = "LRWNT Launcher";
            BackColor = Theme.Wash;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(460, 640);
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(area.Left + 8,
                area.Bottom - Height - 56);
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false, BackColor = Theme.Wash,
                Padding = new Padding(10)
            };
            Controls.Add(flow);
            var title = new Label
            {
                Text = "LESS RETARDED WINDOWS NT",
                Font = Theme.F(16), ForeColor = Theme.Text,
                AutoSize = true
            };
            flow.Controls.Add(title);
            var help = new Label
            {
                Text = "Gamepad: left stick pointer, A click, " +
                    "B right click, hold A drag, LT analog slow " +
                    "dial-in, RT analog fast gun, right stick " +
                    "scroll, LB/RB page, Start confirm, " +
                    "Back or Ctrl+Alt+G toggle pointer. " +
                    "Ctrl+Alt+E panic Explorer.",
                Font = Theme.F(9), ForeColor = Theme.Muted,
                MaximumSize = new Size(420, 0), AutoSize = true
            };
            flow.Controls.Add(help);
            List<LauncherEntry> entries = LoadEntries();
            string group = null;
            foreach (var e in entries)
            {
                if (e.Group != group)
                {
                    group = e.Group;
                    flow.Controls.Add(new Label
                    {
                        Text = group, Font = Theme.F(11),
                        ForeColor = Theme.Accent, AutoSize = true,
                        Margin = new Padding(0, 12, 0, 4)
                    });
                }
                string resolved = Catalog.Resolve(e, Paths.Projects,
                    Paths.Desktop,
                    p => File.Exists(p) || Directory.Exists(p));
                var b = Theme.Btn(
                    (e.HouseApp ? "* " : "") + e.Name +
                    (resolved == null ? "  (not found)" : ""), 12);
                b.Size = new Size(420, 40);
                b.TextAlign = ContentAlignment.MiddleLeft;
                b.Enabled = resolved != null;
                string target = resolved;
                string args = e.Args;
                b.Click += (s, ev) =>
                {
                    launch(target + "|" + args);
                    Hide();
                };
                flow.Controls.Add(b);
            }
            flow.Controls.Add(new Label
            {
                Text = "SHELL", Font = Theme.F(11),
                ForeColor = Theme.Accent, AutoSize = true,
                Margin = new Padding(0, 12, 0, 4)
            });
            AddShellButton(flow, "Flip to LRWNT shell...",
                "--flip-to-lrwnt", launch);
            AddShellButton(flow, "Flip back to Explorer...",
                "--flip-to-explorer", launch);
            AddShellButton(flow, "PANIC restore Explorer now",
                "--panic-restore", launch);
            AddShellButton(flow, "Make Desktop flipper shortcuts",
                "--make-shortcuts", launch);
            AddShellButton(flow, "Log out", "--logout", launch);
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Hide();
            };
            Deactivate += (s, e) => Hide();
        }

        private void AddShellButton(FlowLayoutPanel flow,
            string text, string mode, Action<string> launch)
        {
            var b = Theme.Btn(text, 12);
            b.Size = new Size(420, 40);
            b.TextAlign = ContentAlignment.MiddleLeft;
            b.Click += (s, e) =>
            {
                Hide();
                launch("SELF|" + mode);
            };
            flow.Controls.Add(b);
        }

        public static List<LauncherEntry> LoadEntries()
        {
            string cfg = Path.Combine(Paths.StateDir,
                "launcher.txt");
            try
            {
                if (File.Exists(cfg))
                    return Catalog.ParseLauncher(
                        File.ReadAllText(cfg));
            }
            catch (Exception ex)
            {
                MessageBox.Show("launcher.txt error: " + ex.Message,
                    "LRWNT");
            }
            return Catalog.Default();
        }
    }

    internal sealed class DesktopForm : Form
    {
        // Minimal desktop: icons from Desktop folder, double click
        // opens. Only shown in --shell mode. Explorer desktop
        // features missing are listed in MISSING.md.
        public DesktopForm()
        {
            Text = "LRWNT Desktop";
            BackColor = Theme.Wash;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            var area = Screen.PrimaryScreen.Bounds;
            Bounds = new Rectangle(area.Left, area.Top,
                area.Width, area.Height - 48);
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = true, BackColor = Theme.Wash,
                Padding = new Padding(14)
            };
            Controls.Add(flow);
            try
            {
                foreach (string p in Directory.GetFileSystemEntries(
                    Paths.Desktop))
                {
                    string path = p;
                    var b = Theme.Btn(Path.GetFileName(p), 10);
                    b.Size = new Size(170, 54);
                    b.DoubleClick += (s, e) => LaunchPath(path, "");
                    flow.Controls.Add(b);
                }
            }
            catch { }
            SendToBack();
        }

        public static void LaunchPath(string target, string args)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = target,
                    Arguments = args ?? "",
                    UseShellExecute = true
                };
                if (target.EndsWith(".bat",
                    StringComparison.OrdinalIgnoreCase))
                    psi.WorkingDirectory =
                        Path.GetDirectoryName(target);
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Launch failed: " + target +
                    "\n" + ex.Message, "LRWNT");
            }
        }
    }

    internal sealed class TaskbarForm : Form
    {
        private readonly FlowLayoutPanel _wins;
        private readonly Label _clock;
        private readonly Label _pad;
        private readonly LauncherForm _launcher;
        private readonly GamepadPointer _gamepad;
        private readonly NotifyIcon _tray;
        private readonly bool _shellMode;
        private bool _appBarRegistered;

        public TaskbarForm(bool shellMode)
        {
            _shellMode = shellMode;
            Text = "LRWNT Taskbar v0.2.0 Build 2";
            BackColor = Theme.Panel;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            var area = Screen.PrimaryScreen.Bounds;
            Bounds = new Rectangle(area.Left,
                area.Bottom - 48, area.Width, 48);

            var start = Theme.Btn("* START", 13);
            start.Size = new Size(120, 40);
            start.Location = new Point(6, 4);
            Controls.Add(start);

            _wins = new FlowLayoutPanel
            {
                Location = new Point(134, 4),
                Size = new Size(area.Width - 134 - 300, 40),
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false, AutoScroll = true,
                BackColor = Theme.Panel
            };
            Controls.Add(_wins);

            _pad = new Label
            {
                Text = "PAD ON", Font = Theme.F(9),
                ForeColor = Theme.Accent, AutoSize = true,
                Location = new Point(area.Width - 292, 16)
            };
            Controls.Add(_pad);

            var u = Theme.Btn("U", 12);
            u.Size = new Size(36, 40);
            u.Location = new Point(area.Width - 220, 4);
            u.Click += (s, e) => MessageBox.Show(
                "LRWNT v0.2.0 Build 2. U binary update lands " +
                "with first public release. For now: git pull " +
                "plus run.bat in less-retarded-windows-nt.",
                "LRWNT");
            Controls.Add(u);

            _clock = new Label
            {
                Font = Theme.F(10), ForeColor = Theme.Text,
                AutoSize = true, TextAlign =
                    ContentAlignment.MiddleRight,
                Location = new Point(area.Width - 176, 6)
            };
            Controls.Add(_clock);

            _launcher = new LauncherForm(OnLaunch);
            start.Click += (s, e) =>
            {
                if (_launcher.Visible) _launcher.Hide();
                else { _launcher.Show(); _launcher.Activate(); }
            };

            _gamepad = new GamepadPointer();
            _gamepad.Toggled += on =>
            {
                _pad.Text = on ? "PAD ON" : "PAD OFF";
                _pad.ForeColor = on ? Theme.Accent : Theme.Muted;
            };

            _tray = new NotifyIcon
            {
                Text = "LRWNT shell. Ctrl+Alt+E panic Explorer. " +
                    "Ctrl+Alt+G gamepad pointer.",
                Visible = true,
                Icon = SystemIcons.Application
            };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Launcher", null,
                (s, e) => { _launcher.Show(); _launcher.Activate(); });
            menu.Items.Add("PANIC restore Explorer", null,
                (s, e) => Program.PanicRestore());
            menu.Items.Add("Flip back to Explorer...", null,
                (s, e) => Program.FlipFlow(false));
            menu.Items.Add("Exit taskbar (preview only)", null,
                (s, e) => Close());
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) =>
            { _launcher.Show(); _launcher.Activate(); };

            var timer = new System.Windows.Forms.Timer
            { Interval = 1000 };
            timer.Tick += (s, e) => RefreshBar();
            timer.Start();
            RefreshBar();

            Load += (s, e) =>
            {
                RegisterAppBar();
                // Ctrl+Alt+E panic, Ctrl+Alt+G gamepad toggle.
                Native.RegisterHotKey(Handle, 1, 0x0002 | 0x0001,
                    (uint)Keys.E);
                Native.RegisterHotKey(Handle, 2, 0x0002 | 0x0001,
                    (uint)Keys.G);
                if (_shellMode) Program.MarkStableSoon();
            };
            FormClosed += (s, e) =>
            {
                _tray.Visible = false;
                _gamepad.Dispose();
                if (_appBarRegistered)
                {
                    var d = new Native.AppBarData
                    {
                        cbSize = (uint)Marshal.SizeOf(
                            typeof(Native.AppBarData)),
                        hWnd = Handle
                    };
                    Native.SHAppBarMessage(0x00000001, ref d);
                }
            };
        }

        private void RegisterAppBar()
        {
            try
            {
                var d = new Native.AppBarData
                {
                    cbSize = (uint)Marshal.SizeOf(
                        typeof(Native.AppBarData)),
                    hWnd = Handle,
                    uEdge = 3, // ABE_BOTTOM
                    rc = new Native.Rect
                    {
                        Left = Bounds.Left, Top = Bounds.Top,
                        Right = Bounds.Right, Bottom = Bounds.Bottom
                    }
                };
                Native.SHAppBarMessage(0x00000000, ref d); // NEW
                Native.SHAppBarMessage(0x00000002, ref d); // SETPOS
                _appBarRegistered = true;
            }
            catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) // WM_HOTKEY
            {
                int id = m.WParam.ToInt32();
                if (id == 1) Program.PanicRestore();
                if (id == 2) _gamepad.Toggle();
            }
            base.WndProc(ref m);
        }

        private void RefreshBar()
        {
            _clock.Text = ClockText.Format(DateTime.Now);
            var wins = WindowsList.Running();
            // Rebuild only when set changed, avoid flicker churn.
            if (_wins.Controls.Count == wins.Count)
            {
                bool same = true;
                for (int i = 0; i < wins.Count; i++)
                    if ((string)_wins.Controls[i].Tag !=
                        wins[i].H.ToString() + wins[i].Title)
                    { same = false; break; }
                if (same) return;
            }
            _wins.SuspendLayout();
            _wins.Controls.Clear();
            foreach (var w in wins)
            {
                IntPtr h = w.H;
                var b = Theme.Btn(
                    WindowFilter.ButtonLabel(w.Title, 28), 10);
                b.Size = new Size(190, 40);
                b.Tag = h.ToString() + w.Title;
                b.Click += (s, e) => WindowsList.Activate(h);
                var menu = new ContextMenuStrip();
                menu.Items.Add("Close window", null, (s, e) =>
                    Native.PostMessage(h, Native.WM_CLOSE,
                        IntPtr.Zero, IntPtr.Zero));
                menu.Items.Add("Minimize", null, (s, e) =>
                    Native.ShowWindow(h, Native.SW_MINIMIZE));
                b.ContextMenuStrip = menu;
                _wins.Controls.Add(b);
            }
            _wins.ResumeLayout();
        }

        private void OnLaunch(string spec)
        {
            string[] parts = spec.Split(new[] { '|' }, 2);
            if (parts[0] == "SELF")
            {
                Program.RunMode(parts[1]);
                return;
            }
            DesktopForm.LaunchPath(parts[0],
                parts.Length > 1 ? parts[1] : "");
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            string mode = args.Length > 0 ? args[0] : "--preview";
            if (mode == "--watchdog")
            {
                int pid = args.Length > 1
                    ? int.Parse(args[1]) : 0;
                Watchdog(pid);
                return;
            }
            if (mode == "--selftest")
            {
                SelfTest();
                return;
            }
            if (mode == "--panic-restore")
            {
                PanicRestore();
                return;
            }
            if (mode == "--make-shortcuts")
            {
                MakeShortcuts(true);
                return;
            }
            if (mode == "--flip-to-lrwnt")
            {
                FlipFlow(true);
                return;
            }
            if (mode == "--flip-to-explorer")
            {
                FlipFlow(false);
                return;
            }
            bool shellMode = mode == "--shell";
            if (shellMode)
            {
                SpawnWatchdog();
                var desktop = new DesktopForm();
                desktop.Show();
            }
            Application.Run(new TaskbarForm(shellMode));
        }

        public static void RunMode(string mode)
        {
            if (mode == "--flip-to-lrwnt") FlipFlow(true);
            else if (mode == "--flip-to-explorer") FlipFlow(false);
            else if (mode == "--panic-restore") PanicRestore();
            else if (mode == "--make-shortcuts")
                MakeShortcuts(true);
            else if (mode == "--logout") LogOut();
        }

        public static void LogOut()
        {
            Native.ExitWindowsEx(0, 0);
        }

        public static void FlipFlow(bool toLrwnt)
        {
            string current = ShellReg.Current();
            FlipPlan plan = toLrwnt
                ? Flip.ToLrwnt(current, Paths.Exe)
                : Flip.ToExplorer(current);
            if (plan.AlreadyThere)
            {
                MessageBox.Show("Already there. Current shell: " +
                    current, "LRWNT flipper");
                return;
            }
            var r = MessageBox.Show(plan.ConfirmText,
                "LRWNT flipper", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            ShellReg.Set(plan.NewShell);
            if (toLrwnt)
            {
                File.WriteAllText(Path.Combine(Paths.StateDir,
                    "pending-stable.txt"),
                    DateTime.Now.ToString("o"));
                try
                {
                    File.Delete(Path.Combine(Paths.StateDir,
                        "stable.txt"));
                }
                catch { }
            }
            MessageBox.Show("Shell set to: " + plan.NewShell +
                "\nLogging out now. Log back in.",
                "LRWNT flipper");
            LogOut();
        }

        // Panic: registry back, Explorer launched now, no logout,
        // no confirm. The rescue path never asks permission.
        public static void PanicRestore()
        {
            try { ShellReg.Set(Flip.ExplorerShell); } catch { }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    UseShellExecute = true
                });
            }
            catch { }
        }

        private static void SpawnWatchdog()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = Paths.Exe,
                    Arguments = "--watchdog " +
                        Process.GetCurrentProcess().Id,
                    UseShellExecute = false,
                    CreateNoWindow = true
                });
            }
            catch { }
        }

        public static void MarkStableSoon()
        {
            var t = new System.Windows.Forms.Timer
            { Interval = 15000 };
            t.Tick += (s, e) =>
            {
                t.Stop();
                try
                {
                    File.WriteAllText(Path.Combine(
                        Paths.StateDir, "stable.txt"),
                        DateTime.Now.ToString("o"));
                }
                catch { }
            };
            t.Start();
        }

        private static void Watchdog(int shellPid)
        {
            DateTime start = DateTime.Now;
            while (true)
            {
                Thread.Sleep(2000);
                bool alive = false;
                try
                {
                    Process.GetProcessById(shellPid);
                    alive = true;
                }
                catch { alive = false; }
                bool explorer = Process.GetProcessesByName(
                    "explorer").Length > 0;
                bool stable = File.Exists(Path.Combine(
                    Paths.StateDir, "stable.txt"));
                var boot = WatchdogPolicy.DecideBoot(stable, alive,
                    (DateTime.Now - start).TotalSeconds, 45,
                    explorer);
                var crash = WatchdogPolicy.Decide(alive, false,
                    explorer, Flip.IsLrwnt(ShellReg.Current()));
                if (boot == WatchdogAction.RestoreExplorer ||
                    crash == WatchdogAction.RestoreExplorer)
                {
                    PanicRestore();
                    return;
                }
                if (stable && !alive) return;
                if ((DateTime.Now - start).TotalHours > 12)
                    return;
            }
        }

        public static void MakeShortcuts(bool tell)
        {
            // .bat shortcuts: readable, no COM, double-clickable.
            WriteBat("Flip to LRWNT.bat", "--flip-to-lrwnt");
            WriteBat("Flip back to Explorer.bat",
                "--flip-to-explorer");
            WriteBat("PANIC restore Explorer.bat",
                "--panic-restore");
            WriteBat("LRWNT taskbar preview.bat", "--preview");
            if (tell)
                MessageBox.Show(
                    "Desktop shortcuts made: Flip to LRWNT, " +
                    "Flip back to Explorer, PANIC restore " +
                    "Explorer, LRWNT taskbar preview.",
                    "LRWNT");
        }

        private static void WriteBat(string name, string mode)
        {
            string text = "@echo off\r\n" +
                "rem LRWNT flipper. Readable on purpose.\r\n" +
                "\"" + Paths.Exe + "\" " + mode + "\r\n";
            File.WriteAllText(Path.Combine(Paths.Desktop, name),
                text);
        }

        private static void SelfTest()
        {
            var sb = new StringBuilder();
            sb.AppendLine("LRWNT shell v0.2.0 Build 2 selftest");
            sb.AppendLine("current shell: " + ShellReg.Current());
            foreach (var e in Catalog.Default())
                sb.AppendLine(e.Group + " | " + e.Name + " | " +
                    (Catalog.Resolve(e, Paths.Projects,
                        Paths.Desktop,
                        p => File.Exists(p) ||
                            Directory.Exists(p)) ?? "(not found)"));
            sb.AppendLine(Flip.ToLrwnt("explorer.exe",
                Paths.Exe).ConfirmText);
            MessageBox.Show(sb.ToString(), "LRWNT selftest");
        }
    }
}
