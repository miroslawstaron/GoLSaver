using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

internal static class WindowsTests
{
    private static string executable;
    [DllImport("user32.dll")] private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, int message, IntPtr wparam, IntPtr lparam);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rectangle rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, int flags);
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    private delegate bool WindowVisitor(IntPtr window, IntPtr param);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowVisitor visitor, IntPtr param);

    private static void WaitFor(Func<bool> done, string description)
    {
        Stopwatch watch = Stopwatch.StartNew();
        do
        {
            Application.DoEvents();
            Thread.Sleep(20);
            if (done()) return;
        } while (watch.ElapsedMilliseconds < 5000);
        throw new Exception("Timed out: " + description);
    }

    private static void Run(string mode, Action<Process> test)
    {
        using (Process child = Process.Start(new ProcessStartInfo(executable, mode)
            { UseShellExecute = false, RedirectStandardError = true }))
        {
            try
            {
                test(child);
                WaitFor(delegate { return child.HasExited; }, mode + " exit");
                if (child.ExitCode != 0) throw new Exception("Exit code " + child.ExitCode);
                Console.WriteLine("Passed: " + executable + " " + mode);
            }
            finally
            {
                if (!child.HasExited) child.Kill();
            }
        }
    }

    private static IntPtr WaitForWindow(Process child)
    {
        // A form hidden from the taskbar has an invisible owner, so .NET's
        // MainWindowHandle can be zero even when the saver is on screen.
        IntPtr found = IntPtr.Zero;
        WaitFor(delegate {
            if (child.HasExited) throw new Exception("Process exited early: " + child.ExitCode);
            EnumWindows(delegate(IntPtr window, IntPtr unused) {
                int process;
                GetWindowThreadProcessId(window, out process);
                if (process == child.Id && IsWindowVisible(window) && Screen.FromHandle(window).Primary)
                    found = window;
                return found == IntPtr.Zero;
            }, IntPtr.Zero);
            return found != IntPtr.Zero;
        }, "window creation");
        return found;
    }

    private static void CaptureClient(IntPtr window, string name)
    {
        Rectangle area;
        if (!GetClientRect(window, out area)) throw new Exception("Missing client area");
        using (Bitmap frame = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb))
        {
            using (Graphics output = Graphics.FromImage(frame))
            {
                IntPtr dc = output.GetHdc();
                try
                {
                    if (!PrintWindow(window, dc, 1)) throw new Exception("PrintWindow failed");
                }
                finally { output.ReleaseHdc(dc); }
            }
            frame.Save(@"artifacts\" + name + ".png", ImageFormat.Png);
        }
    }

    [STAThread]
    public static void Main()
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        TestEdition("Verdant.scr", "");
        TestEdition("VerdantGuide.scr", "Guide");
    }

    private static void TestEdition(string file, string prefix)
    {
        executable = file;
        using (Form host = new Form())
        {
            host.ClientSize = new Size(160, 100);
            IntPtr parent = host.Handle;
            Run("/p " + parent, delegate(Process child) {
                IntPtr embedded = IntPtr.Zero;
                WaitFor(delegate {
                    embedded = FindWindowEx(parent, IntPtr.Zero, null, null);
                    return embedded != IntPtr.Zero;
                }, "embedded preview");
                host.ClientSize = new Size(196, 128);
                WaitFor(delegate {
                    Rectangle rect;
                    return GetClientRect(embedded, out rect) && rect.Size == host.ClientSize;
                }, "preview resize");
                host.Dispose();
            });
        }
        Run("/c", delegate(Process child) {
            IntPtr dialog = WaitForWindow(child);
            Thread.Sleep(700);
            CaptureClient(dialog, prefix + "Settings");
            PostMessage(dialog, 0x10, IntPtr.Zero, IntPtr.Zero);
        });
        Run("/s", delegate(Process child) {
            IntPtr window = WaitForWindow(child);
            if (child.HasExited) throw new Exception("Full-screen mode exited early. " + child.StandardError.ReadToEnd());
            Rectangle area;
            if (!GetClientRect(window, out area) || area.Size != Screen.PrimaryScreen.Bounds.Size)
                throw new Exception("Expected " + Screen.PrimaryScreen.Bounds.Size + ", got " + area.Size);
            PostMessage(window, 0x100, new IntPtr(27), IntPtr.Zero);
        });
    }
}
