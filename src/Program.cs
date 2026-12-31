using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

#if GUIDE
[assembly: AssemblyTitle("Verdant Guide")]
[assembly: AssemblyProduct("Verdant Guide")]
#else
[assembly: AssemblyTitle("Verdant")]
[assembly: AssemblyProduct("Verdant")]
#endif
[assembly: AssemblyDescription("Verdant • Conway’s Game of Life")]
[assembly: AssemblyVersion("1.4.0.0")]

namespace Verdant
{
    internal sealed class Settings
    {
#if GUIDE
        private const string Path = @"Software\VerdantGuideSaver";
#else
        private const string Path = @"Software\VerdantSaver";
#endif
        public int Style, Size = 1, Speed = 1, Brightness = 1, Palette;
        public Color Tint
        {
            get
            {
                if (Palette == 1) return Color.FromArgb(242, 188, 116);
                if (Palette == 2) return Color.FromArgb(106, 200, 239);
                return Color.FromArgb(81, 236, 142);
            }
        }

        private static int Read(RegistryKey key, string name, int fallback)
        {
            object value = key.GetValue(name);
            return value is int && (int)value >= 0 && (int)value <= 2 ? (int)value : fallback;
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Path))
                {
                    if (key == null) return s;
                    s.Palette = Read(key, "Palette", s.Palette);
                    s.Style = Read(key, "Style", s.Style);
                    s.Size = Read(key, "Size", s.Size);
                    s.Speed = Read(key, "Speed", s.Speed);
                    s.Brightness = Read(key, "Brightness", s.Brightness);
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (System.IO.IOException) { }
            return s;
        }

        public void Save()
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(Path))
            {
                key.SetValue("Palette", Palette);
                key.SetValue("Style", Style);
                key.SetValue("Size", Size);
                key.SetValue("Speed", Speed);
                key.SetValue("Brightness", Brightness);
            }
        }
    }

    internal static class Native
    {
        [DllImport("user32.dll")] internal static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr window, out Rectangle bounds);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo { public uint Size, Time; }
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LastInputInfo data);

        internal static uint LastInputTime()
        {
            LastInputInfo data = new LastInputInfo { Size = (uint)Marshal.SizeOf(typeof(LastInputInfo)) };
            return GetLastInputInfo(ref data) ? data.Time : 0;
        }
    }

    internal static class Program
    {
        internal static string Parse(string[] args, out IntPtr owner)
        {
            owner = IntPtr.Zero;
            if (args.Length == 0) return "c";
            string[] parts = args[0].Trim().TrimStart('/', '-').Split(':', ' ');
            string raw = parts.Length > 1 && parts[1] != "" ? parts[1] : args.Length > 1 ? args[1] : "";
            long handle;
            if (long.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out handle)
                && handle > 0 && (IntPtr.Size == 8 || handle <= int.MaxValue))
                owner = new IntPtr(handle);
            return parts[0].ToLowerInvariant();
        }

        [STAThread]
        private static void Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            IntPtr parent;
            string mode = Parse(args, out parent);
            Settings settings = Settings.Load();
            if (mode == "s") Saver.Run(settings, null);
            else if (mode == "p" && Native.IsWindow(parent))
            {
                using (Preview window = new Preview(parent, settings)) Application.Run(window);
            }
            else if (mode == "c")
            {
                using (Preferences window = new Preferences(settings))
                {
                    if (Native.IsWindow(parent)) window.ShowDialog(new WindowHandle(parent));
                    else window.ShowDialog();
                }
            }
        }

        private sealed class WindowHandle : IWin32Window
        {
            public IntPtr Handle { get; private set; }
            public WindowHandle(IntPtr handle) { Handle = handle; }
        }
    }

    internal sealed class Display : Control
    {
        private readonly Timer timer = new Timer();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly int seed;
        private Settings settings;
        private Field field;
#if GUIDE
        private Guide.Overlay overlay;
#endif
        private readonly List<Rectangle> changes = new List<Rectangle>();
        private readonly bool quickStart;
        private int ticks;

        public Display(Settings options, int seedValue, bool instant)
        {
            settings = options;
            seed = seedValue;
            quickStart = instant;
            Dock = DockStyle.Fill;
            BackColor = Color.Black;
            // The field keeps its own copy of the frame, so Windows Forms
            // does not need to buffer the whole window again.
            SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true);
            timer.Interval = FrameTime();
            timer.Tick += delegate { Advance(); };
        }

        // About 21 frames a second, or 16 on battery. Windows timers move in
        // steps of about 15.6 ms.
        private static int FrameTime()
        {
            return SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline ? 62 : 46;
        }

        public void Apply(Settings options)
        {
            settings = options;
            Clear();
            Invalidate();
        }

        private void Clear()
        {
            if (field != null) field.Dispose();
            field = null;
#if GUIDE
            if (overlay != null) overlay.Dispose();
            overlay = null;
#endif
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Apply(settings);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            timer.Enabled = Visible;
        }

        private void Advance()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0 || !IsHandleCreated) return;
            if (++ticks % 100 == 0)
            {
                int interval = FrameTime();
                if (timer.Interval != interval) timer.Interval = interval;
            }
            if (field == null)
            {
                field = new Field(ClientSize, settings, seed);
#if GUIDE
                overlay = new Guide.Overlay(ClientSize, settings.Tint);
#endif
                clock.Restart();
            }
            double time = clock.Elapsed.TotalSeconds + (quickStart ? 3 : 0);
            field.Render(time);
            field.Surface.TakeChanges(changes);
#if GUIDE
            if (overlay.Render(field.Surface, changes, time + (quickStart ? 16 : 0)))
                changes.Add(new Rectangle(overlay.Left, 0, field.Surface.Width - overlay.Left, field.Surface.Height));
#endif
            using (Graphics window = CreateGraphics()) Present(window, changes, false);
        }

        // Sends only the listed areas to the screen.
        private void Present(Graphics window, List<Rectangle> areas, bool all)
        {
            IntPtr dc = window.GetHdc();
            try
            {
                foreach (Rectangle area in areas)
                {
                    Rectangle r = area;
#if GUIDE
                    if (overlay.Active) r = Rectangle.FromLTRB(r.Left, r.Top, Math.Min(r.Right, overlay.Left), r.Bottom);
#endif
                    field.Surface.Present(dc, r, 0);
                }
#if GUIDE
                if (!overlay.Active) return;
                overlay.Surface.TakeChanges(changes);
                if (all)
                {
                    changes.Clear();
                    changes.Add(new Rectangle(0, 0, overlay.Surface.Width, overlay.Surface.Height));
                }
                foreach (Rectangle area in changes) overlay.Surface.Present(dc, area, overlay.Left);
#endif
            }
            finally { window.ReleaseHdc(dc); }
        }

        // Windows asks for a repaint when the window first appears or was covered.
        protected override void OnPaint(PaintEventArgs e)
        {
            if (field == null) Advance();
            if (field == null) return;
            Present(e.Graphics, new List<Rectangle> { ClientRectangle }, true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                Clear();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class Preview : Form
    {
        private readonly IntPtr host;
        private readonly Timer monitor = new Timer();

        public Preview(IntPtr parent, Settings settings)
        {
            host = parent;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Controls.Add(new Display(settings, Environment.TickCount, true));
            Fit();
            monitor.Interval = 300;
            monitor.Tick += delegate { Fit(); };
            monitor.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                if (host != IntPtr.Zero)
                {
                    p.Parent = host;
                    p.Style = (p.Style & ~unchecked((int)0x80000000)) | 0x40000000; // WS_CHILD
                }
                return p;
            }
        }

        private void Fit()
        {
            Rectangle rect;
            if (!Native.GetClientRect(host, out rect)) Close();
            else Bounds = rect; // A client rectangle always starts at (0,0).
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) monitor.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class Saver : Form, IMessageFilter
    {
        private readonly Settings settings;
        private readonly Timer monitor = new Timer();
        private Point origin;
        private readonly Screen screen;
        private readonly int seed;
        private bool closing;

        private Saver(Screen screen, Settings settings, int seed)
        {
            this.settings = settings;
            this.screen = screen;
            this.seed = seed;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Bounds = screen.Bounds;
            Controls.Add(new Display(settings, seed, false));
        }

        public static void Run(Settings settings, Form owner)
        {
            using (Saver main = new Saver(Screen.PrimaryScreen, settings, Environment.TickCount))
            {
                Cursor.Hide();
                Application.AddMessageFilter(main);
                try
                {
                    main.Shown += delegate { main.StartScreens(); };
                    if (owner == null) Application.Run(main);
                    else main.ShowDialog(owner);
                }
                finally
                {
                    Application.RemoveMessageFilter(main);
                    Cursor.Show();
                }
            }
        }

        private void StartScreens()
        {
            int index = 0;
            foreach (Screen other in Screen.AllScreens)
            {
                if (other.Primary) continue;
                Saver second = new Saver(other, settings, unchecked(seed + ++index * 7919));
                second.Show(this);
                second.Bounds = other.Bounds;
            }
            Bounds = screen.Bounds;
            Activate();
            origin = Cursor.Position;
            // A background launcher may not have permission to transfer focus.
            // In that case Windows still reports the last input timestamp,
            // so the first input dismisses the saver without taking focus.
            uint initialInput = Native.LastInputTime();
            bool hadFocus = Control.FromHandle(Native.GetForegroundWindow()) is Saver;
            monitor.Interval = 100;
            monitor.Tick += delegate
            {
                Point point = Cursor.Position;
                if (Math.Abs(point.X - origin.X) > 5 || Math.Abs(point.Y - origin.Y) > 5)
                    ExitSaver("Pointer moved");
                else if (Screen.AllScreens.Length != OwnedForms.Length + 1 || Screen.PrimaryScreen.Bounds != Bounds)
                    ExitSaver("Screen configuration changed");
                else
                {
                    IntPtr foreground = Native.GetForegroundWindow();
                    if (Control.FromHandle(foreground) is Saver) hadFocus = true;
                    else if (hadFocus && foreground != IntPtr.Zero) ExitSaver("Another application has focus");
                    else if (Native.LastInputTime() != initialInput) ExitSaver("Input outside the saver");
                }
            };
            monitor.Start();
        }

        private void ExitSaver(string reason)
        {
            if (closing) return;
            closing = true;
            Console.Error.WriteLine(reason);
            monitor.Stop();
            Close();
        }

        public bool PreFilterMessage(ref Message message)
        {
            switch (message.Msg)
            {
                case 0x100: case 0x104: // key down, system key down
                case 0x201: case 0x204: case 0x207: case 0x20A: case 0x20B: case 0x20E:
                case 0x246: // pointer down
                    ExitSaver("Key or pointer input");
                    return true;
            }
            return false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) monitor.Dispose();
            base.Dispose(disposing);
        }
    }
}
