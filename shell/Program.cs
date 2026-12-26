// LRWNT shell, Build 5, v0.5.0. Penny order 2026-12-26:
// Freestanding shell world: own desktop, wallpaper or house
// background, right-click desktop menu, startup-apps audit and
// logon launch. Win+X always admin duplicated on start.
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
//   --preview-desktop    windowed desktop test, Explorer stays
//   --startup-audit      list Run keys + Startup folders, exit
//   --selftest           print catalog and flip plans, exit
//   --kill-all           kill switch + kill every LrwShell
// Build 5 emergency: single-instance mutex, kill-switch file
// polled by shell and watchdog, Exit truly exits, watchdog
// shell-mode only, run.bat kills before build.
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
        public static string KillFile
        {
            get
            {
                return Path.Combine(StateDir,
                    KillSwitchCore.FileName);
            }
        }
        public static bool KillSwitchActive()
        {
            try { return File.Exists(KillFile); }
            catch { return false; }
        }
        public static void WriteKillSwitch()
        {
            try
            {
                File.WriteAllText(KillFile,
                    DateTime.Now.ToString("o") + " kill\n");
            }
            catch { }
        }
        public static void ClearKillSwitch()
        {
            try { File.Delete(KillFile); } catch { }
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
        // Low-level keyboard hook intercepts Win+X in preview
        // (Explorer owns it) and in shell mode alike.
        [DllImport("user32.dll", CharSet = CharSet.Auto,
            SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int id,
            HookProc cb, IntPtr mod, uint threadId);
        [DllImport("user32.dll", CharSet = CharSet.Auto,
            SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern IntPtr CallNextHookEx(IntPtr hook,
            int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Auto,
            SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")]
        public static extern void keybd_event(byte vk, byte scan,
            uint flags, IntPtr extra);
        public delegate IntPtr HookProc(int code, IntPtr w,
            IntPtr l);
        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;
        public const int VK_X = 0x58;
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
                    "Win+X menu, right-click START also opens it. " +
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
                bool elevated = e.Elevated;
                b.Click += (s, ev) =>
                {
                    launch(target + "|" + args + "|" +
                        (elevated ? "1" : "0"));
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
            AddShellButton(flow, "Desktop preview window...",
                "--preview-desktop", launch);
            AddShellButton(flow, "Startup apps audit...",
                "--startup-audit", launch);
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
                {
                    var custom = Catalog.ParseLauncher(
                        File.ReadAllText(cfg));
                    // Win+X items on start menu at least, even
                    // with a custom launcher.txt.
                    foreach (var wx in Catalog.WinX())
                    {
                        bool present = false;
                        foreach (var c in custom)
                            if (c.Name == wx.Name) present = true;
                        if (!present) custom.Add(wx);
                    }
                    return custom;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("launcher.txt error: " + ex.Message,
                    "LRWNT");
            }
            return Catalog.Default();
        }
    }

    // Win+X menu, Penny 2026-12-26. Same items duplicated on
    // start launcher. Always admin, no duplicates.
    internal sealed class WinXForm : Form
    {
        public WinXForm(Action<string> launch)
        {
            Text = "LRWNT Win+X";
            BackColor = Theme.Wash;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(380, 520);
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
            flow.Controls.Add(new Label
            {
                Text = "WIN+X", Font = Theme.F(16),
                ForeColor = Theme.Text, AutoSize = true
            });
            flow.Controls.Add(new Label
            {
                Text = "Always admin. No non-admin duplicates.",
                Font = Theme.F(9), ForeColor = Theme.Muted,
                AutoSize = true
            });
            foreach (var e in Catalog.WinX())
            {
                string resolved = Catalog.Resolve(e,
                    Paths.Projects, Paths.Desktop,
                    p => File.Exists(p) || Directory.Exists(p));
                var b = Theme.Btn(e.Name, 13);
                b.Size = new Size(340, 46);
                b.TextAlign = ContentAlignment.MiddleLeft;
                string target = resolved;
                string args = e.Args;
                bool elevated = e.Elevated;
                b.Click += (s, ev) =>
                {
                    Hide();
                    launch(target + "|" + args + "|" +
                        (elevated ? "1" : "0"));
                };
                flow.Controls.Add(b);
            }
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Hide();
            };
            Deactivate += (s, e) => Hide();
        }

        public void Toggle()
        {
            if (Visible) Hide();
            else { Show(); Activate(); }
        }
    }

    // Run dialog, Win+R shape: type a program, folder, or
    // document, Enter opens it via ShellExecute.
    internal sealed class RunForm : Form
    {
        private readonly TextBox _box;
        public RunForm()
        {
            Text = "Run";
            BackColor = Theme.Wash;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(460, 150);
            var label = new Label
            {
                Text = "Type the name of a program, folder, " +
                    "or document, and LRWNT will open it.",
                Font = Theme.F(10), ForeColor = Theme.Text,
                Location = new Point(12, 12),
                Size = new Size(430, 36)
            };
            Controls.Add(label);
            _box = new TextBox
            {
                Font = Theme.F(12),
                Location = new Point(12, 54),
                Size = new Size(430, 30)
            };
            Controls.Add(_box);
            var ok = Theme.Btn("Run", 12);
            ok.Size = new Size(110, 38);
            ok.Location = new Point(222, 96);
            ok.Click += (s, e) => Go();
            Controls.Add(ok);
            var cancel = Theme.Btn("Cancel", 12);
            cancel.Size = new Size(110, 38);
            cancel.Location = new Point(340, 96);
            cancel.Click += (s, e) => Hide();
            Controls.Add(cancel);
            AcceptButton = ok;
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) Hide();
            };
        }

        public void ShowRun()
        {
            _box.Text = "";
            Show();
            Activate();
            _box.Focus();
        }

        private void Go()
        {
            string cmd = RunCommand.Normalize(_box.Text);
            if (cmd.Length == 0) return;
            Hide();
            DesktopForm.LaunchPath(cmd, "");
        }
    }

    internal sealed class DesktopForm : Form
    {
        // Freestanding desktop, Build 4. Shell mode: fullscreen
        // bottom-most surface, Explorer gone, this IS the desktop.
        // Preview mode: normal window so Penny can test icons,
        // wallpaper, and right-click menu while Explorer stays.
        private readonly bool _shellMode;
        private Image _wallpaper;

        public DesktopForm(bool shellMode)
        {
            _shellMode = shellMode;
            Text = shellMode ? "LRWNT Desktop"
                : "LRWNT Desktop preview - Explorer still running";
            BackColor = Theme.Wash;
            ForeColor = Theme.Text;
            DoubleBuffered = true;
            if (shellMode)
            {
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                var area = Screen.PrimaryScreen.Bounds;
                Bounds = new Rectangle(area.Left, area.Top,
                    area.Width, area.Height - 48);
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                ShowInTaskbar = true;
                Size = new Size(1100, 700);
                StartPosition = FormStartPosition.CenterScreen;
            }
            ContextMenuStrip = BuildMenu();
            Resize += (s, e) => LayoutIcons();
            LoadWallpaper();
            RefreshIcons();
            if (shellMode) SendToBack();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (_wallpaper != null)
            {
                e.Graphics.DrawImage(_wallpaper, ClientRectangle);
                return;
            }
            // House background: plum gradient, big title, no
            // picture needed. Sleek modern house style.
            using (var brush = new System.Drawing.Drawing2D.
                LinearGradientBrush(ClientRectangle, Theme.Wash,
                Theme.Panel,
                System.Drawing.Drawing2D.
                LinearGradientMode.ForwardDiagonal))
                e.Graphics.FillRectangle(brush, ClientRectangle);
            using (var f = new Font("Segoe UI", 42,
                FontStyle.Bold))
            using (var b = new SolidBrush(Color.FromArgb(
                70, Theme.Accent)))
                e.Graphics.DrawString("LESS RETARDED\nWINDOWS NT",
                    f, b, ClientSize.Width - 620,
                    ClientSize.Height - 220);
            using (var f = new Font("Segoe UI", 13,
                FontStyle.Bold))
            using (var b = new SolidBrush(Theme.Muted))
                e.Graphics.DrawString(
                    "Windows 2002 - right-click desktop for menu",
                    f, b, ClientSize.Width - 620,
                    ClientSize.Height - 90);
        }

        private string ConfigText()
        {
            string cfg = Path.Combine(Paths.StateDir, "config.txt");
            return File.Exists(cfg) ? File.ReadAllText(cfg) : "";
        }

        private void LoadWallpaper()
        {
            if (_wallpaper != null)
            { _wallpaper.Dispose(); _wallpaper = null; }
            string setting = DesktopCore.WallpaperSetting(
                ConfigText());
            bool exists = setting.Length > 0 &&
                File.Exists(setting);
            if (DesktopCore.UseHouseBackground(setting, exists))
                return;
            try { _wallpaper = Image.FromFile(setting); }
            catch { _wallpaper = null; }
        }

        private void SaveWallpaperSetting(string value)
        {
            string cfg = Path.Combine(Paths.StateDir, "config.txt");
            var lines = new List<string>();
            foreach (string raw in ConfigText().Split('\n'))
                if (!raw.Trim().StartsWith("wallpaper=",
                    StringComparison.OrdinalIgnoreCase) &&
                    raw.Trim().Length > 0)
                    lines.Add(raw.Trim());
            lines.Add("wallpaper=" + value);
            File.WriteAllText(cfg, string.Join("\n", lines) + "\n");
            LoadWallpaper();
            Invalidate();
        }

        public void RefreshIcons()
        {
            var old = new List<Control>();
            foreach (Control c in Controls) old.Add(c);
            Controls.Clear();
            foreach (var c in old) c.Dispose();
            var entries = new List<string>();
            try
            {
                entries.AddRange(Directory.GetFileSystemEntries(
                    Paths.Desktop));
                string common = Environment.GetFolderPath(
                    Environment.SpecialFolder.CommonDesktopDirectory);
                if (!string.IsNullOrEmpty(common) &&
                    Directory.Exists(common))
                    entries.AddRange(
                        Directory.GetFileSystemEntries(common));
            }
            catch { }
            entries.Sort((a, b) => DesktopCore.Compare(
                Path.GetFileName(a), Directory.Exists(a),
                Path.GetFileName(b), Directory.Exists(b)));
            foreach (string p in entries)
            {
                string path = p;
                var b = new Button
                {
                    Text = DesktopCore.Label(Path.GetFileName(p)),
                    Font = Theme.F(9), ForeColor = Theme.Text,
                    BackColor = Color.FromArgb(120, Theme.Panel),
                    FlatStyle = FlatStyle.Flat,
                    Size = new Size(104, 92),
                    TextAlign = ContentAlignment.BottomCenter,
                    TextImageRelation =
                        TextImageRelation.ImageAboveText,
                    Cursor = Cursors.Hand
                };
                b.FlatAppearance.BorderColor = Theme.Border;
                b.FlatAppearance.BorderSize = 1;
                try
                {
                    Icon icon = Icon.ExtractAssociatedIcon(p);
                    if (icon != null)
                        b.Image = icon.ToBitmap();
                }
                catch { }
                b.DoubleClick += (s, e) => LaunchPath(path, "");
                var menu = new ContextMenuStrip();
                menu.Items.Add("Open", null,
                    (s, e) => LaunchPath(path, ""));
                menu.Items.Add("Open containing folder", null,
                    (s, e) => LaunchPath(
                        Path.GetDirectoryName(path), ""));
                menu.Items.Add("Rename...", null,
                    (s, e) => RenameIcon(path));
                menu.Items.Add("Refresh desktop", null,
                    (s, e) => RefreshIcons());
                b.ContextMenuStrip = menu;
                Controls.Add(b);
            }
            LayoutIcons();
        }

        private void LayoutIcons()
        {
            int rows = DesktopCore.RowsFor(ClientSize.Height,
                100, 14);
            for (int i = 0; i < Controls.Count; i++)
            {
                int x, y;
                DesktopCore.GridPos(i, rows, 112, 100, 14,
                    out x, out y);
                Controls[i].Location = new Point(x, y);
            }
        }

        private void RenameIcon(string path)
        {
            string current = Path.GetFileName(path);
            using (var f = new Form
            {
                Text = "Rename", Size = new Size(420, 150),
                FormBorderStyle = FormBorderStyle.FixedToolWindow,
                StartPosition = FormStartPosition.CenterScreen,
                BackColor = Theme.Wash, ForeColor = Theme.Text
            })
            {
                var box = new TextBox
                {
                    Text = current, Font = Theme.F(12),
                    Location = new Point(12, 16),
                    Size = new Size(380, 30)
                };
                var ok = Theme.Btn("Rename", 12);
                ok.Size = new Size(110, 38);
                ok.Location = new Point(282, 60);
                ok.DialogResult = DialogResult.OK;
                f.Controls.Add(box);
                f.Controls.Add(ok);
                f.AcceptButton = ok;
                if (f.ShowDialog() != DialogResult.OK) return;
                string name = box.Text.Trim();
                if (name.Length == 0 || name == current) return;
                try
                {
                    string dest = Path.Combine(
                        Path.GetDirectoryName(path), name);
                    if (Directory.Exists(path))
                        Directory.Move(path, dest);
                    else File.Move(path, dest);
                    RefreshIcons();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Rename failed: " +
                        ex.Message, "LRWNT Desktop");
                }
            }
        }

        private ContextMenuStrip BuildMenu()
        {
            var menu = new ContextMenuStrip();
            foreach (string item in DesktopCore.MenuItems())
            {
                if (item == "-")
                { menu.Items.Add(new ToolStripSeparator()); continue; }
                string label = item;
                menu.Items.Add(label, null,
                    (s, e) => MenuAction(label));
            }
            return menu;
        }

        private void MenuAction(string label)
        {
            if (label == "Refresh desktop") RefreshIcons();
            else if (label == "Open Desktop folder")
                LaunchPath(Paths.Desktop, "");
            else if (label == "New folder") NewItem(true);
            else if (label == "New text file") NewItem(false);
            else if (label == "Launcher (START)")
                Program.DesktopAction("launcher");
            else if (label == "Win+X menu")
                Program.DesktopAction("winx");
            else if (label == "Terminal (always admin)")
                LaunchPath("wt.exe", "", true);
            else if (label == "Run...")
                Program.RunMode("--run");
            else if (label == "Choose wallpaper...")
            {
                using (var d = new OpenFileDialog
                {
                    Title = "Choose wallpaper",
                    Filter = "Images|*.jpg;*.jpeg;*.png;*.bmp"
                })
                    if (d.ShowDialog() == DialogResult.OK)
                        SaveWallpaperSetting(d.FileName);
            }
            else if (label == "House background")
                SaveWallpaperSetting("house");
            else if (label == "Startup apps audit...")
                Program.RunMode("--startup-audit");
            else if (label == "Flip back to Explorer...")
                Program.FlipFlow(false);
            else if (label == "PANIC restore Explorer now")
                Program.PanicRestore();
            else if (label == "Exit LRWNT (kill switch)")
                Program.ExitTruly(_shellMode);
        }

        private void NewItem(bool folder)
        {
            string baseName = folder ? "New folder" : "New text file";
            string ext = folder ? "" : ".txt";
            string dest = Path.Combine(Paths.Desktop,
                baseName + ext);
            int n = 2;
            while (File.Exists(dest) || Directory.Exists(dest))
                dest = Path.Combine(Paths.Desktop,
                    baseName + " " + n++ + ext);
            try
            {
                if (folder) Directory.CreateDirectory(dest);
                else File.WriteAllText(dest, "");
                RefreshIcons();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Create failed: " + ex.Message,
                    "LRWNT Desktop");
            }
        }

        public static void LaunchPath(string target, string args,
            bool elevated = false)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = target,
                    Arguments = args ?? "",
                    UseShellExecute = true
                };
                if (elevated) psi.Verb = "runas";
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
        private readonly WinXForm _winx;
        private IntPtr _hook;
        private Native.HookProc _hookProc;
        private readonly GamepadPointer _gamepad;
        private readonly NotifyIcon _tray;
        private readonly bool _shellMode;
        private bool _appBarRegistered;

        public TaskbarForm(bool shellMode)
        {
            _shellMode = shellMode;
            Text = "LRWNT Taskbar v0.5.0 Build 5";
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
                "LRWNT v0.5.0 Build 5. U binary update lands " +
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
            _winx = new WinXForm(OnLaunch);
            Program.DesktopAction = what =>
            {
                if (what == "launcher")
                { _launcher.Show(); _launcher.Activate(); }
                if (what == "winx") _winx.Toggle();
            };
            start.Click += (s, e) =>
            {
                if (_launcher.Visible) _launcher.Hide();
                else { _launcher.Show(); _launcher.Activate(); }
            };
            // Right-click START opens Win+X, discoverable
            // fallback if the keyboard hook is ever blocked.
            start.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right) _winx.Toggle();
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
            menu.Items.Add("Win+X menu", null,
                (s, e) => _winx.Toggle());
            menu.Items.Add("PANIC restore Explorer", null,
                (s, e) => Program.PanicRestore());
            menu.Items.Add("Flip back to Explorer...", null,
                (s, e) => Program.FlipFlow(false));
            menu.Items.Add(_shellMode
                ? "Exit LRWNT (restore Explorer)"
                : "Exit LRWNT (kill switch)", null,
                (s, e) => Program.ExitTruly(_shellMode));
            _tray.ContextMenuStrip = menu;
            _tray.DoubleClick += (s, e) =>
            { _launcher.Show(); _launcher.Activate(); };

            var timer = new System.Windows.Forms.Timer
            { Interval = 1000 };
            timer.Tick += (s, e) =>
            {
                if (KillSwitchCore.ShouldExit(
                    Paths.KillSwitchActive()))
                    Program.ExitTruly(_shellMode);
                RefreshBar();
            };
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
                // Backup Win+X hotkey, MOD_WIN 0x0008. Fails in
                // preview where Explorer owns it, hook below is
                // primary. In shell mode either path works.
                Native.RegisterHotKey(Handle, 3, 0x0008,
                    (uint)Keys.X);
                InstallWinXHook();
                if (_shellMode) Program.MarkStableSoon();
            };
            FormClosed += (s, e) =>
            {
                if (_hook != IntPtr.Zero)
                    Native.UnhookWindowsHookEx(_hook);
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
                if (id == 3) _winx.Toggle();
            }
            base.WndProc(ref m);
        }

        private void InstallWinXHook()
        {
            _hookProc = HookCallback;
            try
            {
                _hook = Native.SetWindowsHookEx(
                    Native.WH_KEYBOARD_LL, _hookProc,
                    Native.GetModuleHandle(null), 0);
            }
            catch { _hook = IntPtr.Zero; }
        }

        private IntPtr HookCallback(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 &&
                (w.ToInt32() == Native.WM_KEYDOWN ||
                 w.ToInt32() == Native.WM_SYSKEYDOWN))
            {
                int vk = Marshal.ReadInt32(l);
                bool winDown =
                    Native.GetAsyncKeyState(Native.VK_LWIN) < 0 ||
                    Native.GetAsyncKeyState(Native.VK_RWIN) < 0;
                if (vk == Native.VK_X && winDown)
                {
                    // Dummy key so Explorer does not open Start
                    // on Win release, then swallow the X.
                    Native.keybd_event(0xFF, 0, 0, IntPtr.Zero);
                    Native.keybd_event(0xFF, 0, 0x0002,
                        IntPtr.Zero);
                    BeginInvoke(new Action(() => _winx.Toggle()));
                    return (IntPtr)1;
                }
            }
            return Native.CallNextHookEx(_hook, code, w, l);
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
            string[] parts = spec.Split(new[] { '|' }, 3);
            if (parts[0] == "SELF")
            {
                Program.RunMode(parts[1]);
                return;
            }
            if (parts[0].StartsWith("SELF:"))
            {
                Program.RunMode("--" +
                    parts[0].Substring(5));
                return;
            }
            DesktopForm.LaunchPath(parts[0],
                parts.Length > 1 ? parts[1] : "",
                parts.Length > 2 && parts[2] == "1");
        }
    }

    // Startup apps: Explorer normally runs Run keys and Startup
    // folders at logon. Freestanding shell must do it itself.
    internal static class StartupApps
    {
        public static List<StartupEntry> Collect()
        {
            var list = new List<StartupEntry>();
            AddRun(list, Registry.CurrentUser, "HKCU Run",
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                @"Software\Microsoft\Windows\CurrentVersion\" +
                @"Explorer\StartupApproved\Run");
            AddRun(list, Registry.LocalMachine, "HKLM Run",
                @"Software\Microsoft\Windows\CurrentVersion\Run",
                @"Software\Microsoft\Windows\CurrentVersion\" +
                @"Explorer\StartupApproved\Run");
            AddFolder(list, Environment.GetFolderPath(
                Environment.SpecialFolder.Startup),
                "User Startup folder");
            AddFolder(list, Environment.GetFolderPath(
                Environment.SpecialFolder.CommonStartup),
                "Common Startup folder");
            return StartupCore.Dedupe(list);
        }

        private static void AddRun(List<StartupEntry> list,
            RegistryKey root, string source, string keyPath,
            string approvedPath)
        {
            try
            {
                using (var k = root.OpenSubKey(keyPath))
                using (var a = root.OpenSubKey(approvedPath))
                {
                    if (k == null) return;
                    foreach (string name in k.GetValueNames())
                    {
                        byte[] approved = a == null ? null
                            : a.GetValue(name) as byte[];
                        list.Add(new StartupEntry
                        {
                            Source = source, Name = name,
                            Command = (k.GetValue(name) ?? "")
                                .ToString(),
                            Enabled = StartupCore
                                .ApprovedEnabled(approved)
                        });
                    }
                }
            }
            catch { }
        }

        private static void AddFolder(List<StartupEntry> list,
            string folder, string source)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) ||
                    !Directory.Exists(folder)) return;
                foreach (string p in
                    Directory.GetFileSystemEntries(folder))
                    list.Add(new StartupEntry
                    {
                        Source = source,
                        Name = Path.GetFileName(p),
                        Command = p, Enabled = true
                    });
            }
            catch { }
        }

        public static string WriteAudit()
        {
            string report = StartupCore.Report(Collect(),
                DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            string path = Path.Combine(Paths.StateDir,
                "startup-audit.txt");
            File.WriteAllText(path, report);
            return path;
        }

        // Shell mode only, once per logon session. Marker keyed
        // to logon-ish boot time so shell restart does not
        // relaunch everything.
        public static void LaunchAtLogon()
        {
            string marker = Path.Combine(Paths.StateDir,
                "startup-launched.txt");
            string stamp = DateTime.Now.ToString("yyyyMMddHH");
            try
            {
                if (File.Exists(marker) &&
                    File.ReadAllText(marker).Trim() == stamp)
                    return;
                File.WriteAllText(marker, stamp);
            }
            catch { }
            foreach (var e in Collect())
            {
                if (!StartupCore.ShouldLaunch(e)) continue;
                try
                {
                    if (e.Command.Contains("\\") &&
                        (File.Exists(e.Command) ||
                         Directory.Exists(e.Command)))
                        DesktopForm.LaunchPath(e.Command, "");
                    else
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = "/c start \"\" " + e.Command,
                            UseShellExecute = false,
                            CreateNoWindow = true
                        });
                }
                catch { }
            }
        }
    }

    internal static class Program
    {
        // Desktop menu reaches launcher/Win+X owned by taskbar.
        public static Action<string> DesktopAction = delegate { };
        private static Mutex _mutex;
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
            if (KillSwitchCore.IsKillMode(mode))
            {
                KillAll();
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
            if (mode == "--startup-audit")
            {
                string path = StartupApps.WriteAudit();
                MessageBox.Show(File.ReadAllText(path) +
                    "\nSaved: " + path, "LRWNT startup audit");
                return;
            }
            bool shellMode = mode == "--shell";
            if (KillSwitchCore.NeedsSingleInstance(mode))
            {
                bool created;
                _mutex = new Mutex(true,
                    KillSwitchCore.MutexName, out created);
                if (!created)
                {
                    MessageBox.Show(
                        "LRWNT is already running. " +
                        "Duplicate instance exiting. " +
                        "Kill switch: " + Paths.KillFile,
                        "LRWNT single instance");
                    return;
                }
                // Fresh start revives: stale kill file from a
                // previous kill must not murder this launch.
                // Kill file written AFTER this point is live.
                Paths.ClearKillSwitch();
            }
            if (shellMode)
            {
                SpawnWatchdog();
                StartupApps.WriteAudit();
                var desktop = new DesktopForm(true);
                desktop.Show();
                StartupApps.LaunchAtLogon();
            }
            if (mode == "--preview-desktop")
            {
                var preview = new DesktopForm(false);
                preview.Show();
            }
            Application.Run(new TaskbarForm(shellMode));
        }

        // Exit that truly exits. Preview: kill switch written so
        // watchdog and any sibling stand down, then hard exit,
        // no Explorer restore because Explorer never left.
        // Shell: kill switch, Explorer restored, hard exit.
        public static void ExitTruly(bool shellMode)
        {
            Paths.WriteKillSwitch();
            if (shellMode) PanicRestore();
            try { Application.Exit(); } catch { }
            Environment.Exit(0);
        }

        // --kill-all: write kill switch, give pollers time to
        // exit themselves, force-kill survivors except self,
        // verify, clear switch so next launch is clean.
        public static void KillAll()
        {
            Paths.WriteKillSwitch();
            int self = Process.GetCurrentProcess().Id;
            DateTime deadline = DateTime.Now.AddSeconds(3);
            while (DateTime.Now < deadline &&
                OtherShellPids(self).Count > 0)
                Thread.Sleep(250);
            int forced = 0;
            foreach (int pid in OtherShellPids(self))
            {
                try
                {
                    Process.GetProcessById(pid).Kill();
                    forced++;
                }
                catch { }
            }
            deadline = DateTime.Now.AddSeconds(3);
            while (DateTime.Now < deadline &&
                OtherShellPids(self).Count > 0)
                Thread.Sleep(250);
            int left = OtherShellPids(self).Count;
            Paths.ClearKillSwitch();
            MessageBox.Show(
                "LRWNT kill-all done. Force-killed: " + forced +
                ". Remaining LrwShell: " + left + ".",
                "LRWNT kill switch");
        }

        private static List<int> OtherShellPids(int self)
        {
            var list = new List<int>();
            foreach (var pr in
                Process.GetProcessesByName("LrwShell"))
                if (pr.Id != self) list.Add(pr.Id);
            return list;
        }

        public static void RunMode(string mode)
        {
            if (mode == "--flip-to-lrwnt") FlipFlow(true);
            else if (mode == "--flip-to-explorer") FlipFlow(false);
            else if (mode == "--panic-restore") PanicRestore();
            else if (mode == "--make-shortcuts")
                MakeShortcuts(true);
            else if (mode == "--run") new RunForm().ShowRun();
            else if (mode == "--startup-audit")
            {
                string path = StartupApps.WriteAudit();
                MessageBox.Show(File.ReadAllText(path) +
                    "\nSaved: " + path, "LRWNT startup audit");
            }
            else if (mode == "--preview-desktop")
                new DesktopForm(false).Show();
            else if (mode == "--shutdown") PowerFlow("shutdown");
            else if (mode == "--restart") PowerFlow("restart");
            else if (mode == "--logoff" || mode == "--logout")
                PowerFlow("logoff");
        }

        public static void LogOut()
        {
            Native.ExitWindowsEx(0, 0);
        }

        // Shutdown/restart/logoff confirm, then act.
        public static void PowerFlow(string action)
        {
            if (!PowerPlan.IsPowerAction(action)) return;
            var r = MessageBox.Show(
                PowerPlan.ConfirmText(action), "LRWNT Win+X",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r != DialogResult.Yes) return;
            if (action == "logoff") { LogOut(); return; }
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "shutdown.exe",
                    Arguments = PowerPlan.ShutdownArgs(action),
                    UseShellExecute = true,
                    CreateNoWindow = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Power action failed: " +
                    ex.Message, "LRWNT");
            }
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
            string confirm = plan.ConfirmText;
            if (toLrwnt)
            {
                string auditPath = StartupApps.WriteAudit();
                confirm += "\n\nStartup audit written: " +
                    auditPath + "\nLRWNT will launch enabled " +
                    "startup apps itself at logon. Review the " +
                    "audit first if you have not.";
            }
            var r = MessageBox.Show(confirm,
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
            // Kill switch first: watchdog stands down, running
            // shell/preview polls and exits, no restore fight.
            Paths.WriteKillSwitch();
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
            // Spawned only in shell mode. Kill switch or preview
            // means stand down instantly, restore nothing.
            DateTime start = DateTime.Now;
            while (true)
            {
                Thread.Sleep(500);
                if (KillSwitchCore.WatchdogStandsDown(
                    Paths.KillSwitchActive(), true))
                    return;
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
                    explorer, Paths.KillSwitchActive(), true);
                var crash = WatchdogPolicy.Decide(alive, false,
                    explorer, Flip.IsLrwnt(ShellReg.Current()),
                    Paths.KillSwitchActive(), true);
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
            WriteBat("KILL LRWNT.bat", "--kill-all");
            if (tell)
                MessageBox.Show(
                    "Desktop shortcuts made: Flip to LRWNT, " +
                    "Flip back to Explorer, PANIC restore " +
                    "Explorer, LRWNT taskbar preview, " +
                    "KILL LRWNT.",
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
            sb.AppendLine("LRWNT shell v0.5.0 Build 5 selftest");
            sb.AppendLine("current shell: " + ShellReg.Current());
            foreach (var e in Catalog.Default())
                sb.AppendLine(e.Group + " | " + e.Name + " | " +
                    (Catalog.Resolve(e, Paths.Projects,
                        Paths.Desktop,
                        p => File.Exists(p) ||
                            Directory.Exists(p)) ?? "(not found)"));
            foreach (var e in Catalog.WinX())
                sb.AppendLine("WIN+X | " + e.Name + " | " +
                    (e.Elevated ? "always admin | " : "") +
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
