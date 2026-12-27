// Gloomy Cursor for Windows: the see-through window the bear lives in, the pointer and the tray icon.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Gloomy Cursor")]
[assembly: AssemblyProduct("Gloomy Cursor")]
[assembly: AssemblyDescription("A little pink bear that follows your cursor")]
[assembly: AssemblyVersion("1.25.0.0")]
[assembly: AssemblyFileVersion("1.25.0.0")]

static class Win {
    [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SZ { public int W, H; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public PT At; }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSE { public PT At; public int Data, Flags, Time; public IntPtr Extra; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr Wnd; public int Id; public IntPtr W, L; public int Time; public PT At; }
    public delegate IntPtr Hook(int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr w, IntPtr dst, ref PT at, ref SZ size, IntPtr src, ref PT from, int key, ref BLEND b, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr w);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr w, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] public static extern int GetDeviceCaps(IntPtr dc, int i);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out PT p);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool GetCursorInfo(ref CURSORINFO c);
    [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr inst, IntPtr name);
    [DllImport("user32.dll")] public static extern IntPtr CreateCursor(IntPtr inst, int x, int y, int w, int h, byte[] and, byte[] xor);
    [DllImport("user32.dll")] public static extern bool SetSystemCursor(IntPtr c, int id);
    [DllImport("user32.dll")] public static extern bool SystemParametersInfo(int a, int b, IntPtr c, int d);
    [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Hook f, IntPtr mod, int thread);
    [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr w, int a, int b);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string n);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern int GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr i);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
    public static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
}

/// Hides the arrow while the bear stands in for it, and gives it back.
static class Arrow {
    static readonly int[] kinds = { 32512, 32513, 32514, 32515, 32516, 32642, 32643, 32644, 32645, 32646, 32648, 32649, 32650 };
    public static bool Hidden;
    public static void Hide(bool h) {
        if (h == Hidden) return; Hidden = h; if (!h) { Restore(); return; }
        var and = new byte[128]; for (int i = 0; i < 128; i++) and[i] = 255; foreach (int k in kinds) Win.SetSystemCursor(Win.CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, new byte[128]), k);
    }
    public static void Restore() { Win.SystemParametersInfo(0x57, 0, IntPtr.Zero, 0); }
    /// Whether what is under the pointer asks for the busy one.
    public static bool Busy { get { var c = new Win.CURSORINFO(); c.Size = Marshal.SizeOf(c); return Win.GetCursorInfo(ref c) && c.Cursor != IntPtr.Zero && (c.Cursor == Win.LoadCursor(IntPtr.Zero, (IntPtr)32650) || c.Cursor == Win.LoadCursor(IntPtr.Zero, (IntPtr)32514)); } }
}

/// The few things it remembers, in one small text file.
static class Prefs {
    static readonly Dictionary<string, string> all = new Dictionary<string, string>(); static string file;
    public static void Load(string f) { file = f; try { foreach (string l in File.ReadAllLines(f)) { int i = l.IndexOf('='); if (i > 0) all[l.Substring(0, i)] = l.Substring(i + 1); } } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static string Get(string k, string d) { string v; return all.TryGetValue(k, out v) ? v : d; }
    public static void Set(string k, string v) { all[k] = v; if (file == null) return; try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllLines(file, all.Select(x => x.Key + "=" + x.Value).ToArray()); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public static double Scale { get { double v; return double.TryParse(Get("scale", "0.6"), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? Sums.Clamp(v, 0.3, 1.2) : 0.6; } set { Set("scale", value.ToString(CultureInfo.InvariantCulture)); } }
    public static bool Visible { get { return Get("visible", "1") == "1"; } set { Set("visible", value ? "1" : "0"); } }
    /// arrow, dot or none.
    public static string Marker { get { return Get("marker", "dot"); } set { Set("marker", value); } }
    public static string Dot { get { return Get("dotColor", "pink"); } set { Set("dotColor", value); } }
    public static bool Nappy { get { return Get("skin", "none") == "nappy"; } set { Set("skin", value ? "nappy" : "none"); } }
    public static bool Spanish { get { return Get("lang", CultureInfo.CurrentUICulture.TwoLetterISOLanguageName) == "es"; } set { Set("lang", value ? "es" : "en"); } }
    public static string Say(string es, string en) { return Spanish ? es : en; }
}

/// A see-through window that clicks go through, always on top, showing one picture.
sealed class Ghost : Form {
    IntPtr dc, bits, old; Size size; byte alpha = 255; public Point At; bool drawn;
    public Ghost() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Size = new Size(1, 1); }
    protected override bool ShowWithoutActivation { get { return true; } }
    // layered, transparent to the mouse, no taskbar button, never active, on top
    protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8; return c; } }
    public void Picture(Bitmap b) {
        if (dc == IntPtr.Zero) dc = Win.CreateCompatibleDC(IntPtr.Zero);
        IntPtr h = b.GetHbitmap(Color.FromArgb(0)), was = Win.SelectObject(dc, h); if (bits == IntPtr.Zero) old = was; else Win.DeleteObject(bits); bits = h; size = b.Size; drawn = true;
    }
    public void Put(Point p) {
        if (!drawn) return; At = p; var at = new Win.PT { X = p.X, Y = p.Y }; var s = new Win.SZ { W = size.Width, H = size.Height }; var from = new Win.PT(); var b = new Win.BLEND { Alpha = alpha, Format = 1 };
        Win.UpdateLayeredWindow(Handle, IntPtr.Zero, ref at, ref s, dc, ref from, 0, ref b, 2);
    }
    public void Out(bool o) { alpha = o ? (byte)0 : (byte)255; Put(At); }
    public void Raise() { Win.SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13 | 0x200); }
    protected override void Dispose(bool d) { if (dc != IntPtr.Zero) { if (bits != IntPtr.Zero) { Win.SelectObject(dc, old); Win.DeleteObject(bits); } Win.DeleteDC(dc); dc = IntPtr.Zero; } base.Dispose(d); }
}

/// Draws the bear into a picture of its own, see-through around it.
sealed class Painter : IDisposable {
    public const double Box = 260, X0 = 130, Y0 = 70; public readonly BearRig Rig = new BearRig { Detail = 56 }; Bitmap one, two; byte[] sum, part;
    public Bitmap Draw(Pose p, double s, double turn) {
        int w = Math.Max(1, (int)Math.Ceiling(Box * s)); if (one == null || one.Width != w) { Dispose(); one = new Bitmap(w, w, PixelFormat.Format32bppPArgb); two = new Bitmap(w, w, PixelFormat.Format32bppPArgb); sum = new byte[w * w * 4]; part = new byte[w * w * 4]; }
        var sheets = Rig.Build(p); if (sheets.Count == 1) { paint(one, sheets[0].Draw, s, turn); return one; }
        // a true mix of the drawings, so that the edges they share stay exactly as they are
        var mix = new float[sum.Length]; foreach (var q in sheets) { paint(two, q.Draw, s, turn); copy(two, part, false); float k = (float)q.Weight; for (int i = 0; i < part.Length; i++) mix[i] += part[i] * k; }
        for (int i = 0; i < sum.Length; i++) sum[i] = (byte)Math.Min(255, mix[i] + 0.5f); copy(one, sum, true); return one;
    }
    static void paint(Bitmap b, Action<Graphics> draw, double s, double turn) {
        using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Transparent); g.TranslateTransform((float)(X0 * s), (float)((Box - Y0) * s)); g.RotateTransform((float)(-turn / Sums.DEG)); g.ScaleTransform((float)s, (float)-s); draw(g); }
    }
    static void copy(Bitmap b, byte[] a, bool into) { BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), into ? ImageLockMode.WriteOnly : ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); if (into) Marshal.Copy(a, 0, d.Scan0, a.Length); else Marshal.Copy(d.Scan0, a, 0, a.Length); b.UnlockBits(d); }
    public void Dispose() { if (one != null) { one.Dispose(); two.Dispose(); one = null; } }
}

sealed class BearApp : ApplicationContext {
    public readonly BearController Bear = new BearController(); readonly Painter painter = new Painter(); Ghost bearWindow, dotWindow; readonly Control home = new Control();
    readonly NotifyIcon tray = new NotifyIcon(); readonly ConcurrentQueue<Action> events = new ConcurrentQueue<Action>(); readonly Stopwatch clock = Stopwatch.StartNew();
    SheetForm sheet; Win.Hook hook; volatile bool running = true; int waiting; double last, drawnAt, dotSize = 1, shownDot, raisedAt, hideUntil, busyAt = -9; bool away, wasBusy; V2? downAt; volatile bool shot; public int Frames; public double Cost;
    /// Points to pixels, from the main screen.
    public static double Dpi = 1;

    public BearApp(bool window) {
        home.CreateControl(); IntPtr force = home.Handle; Bear.Scale = Prefs.Scale / BearRig.Big; BearRig.Nappy = Prefs.Nappy;
        tray.Icon = FaceIcon(32); tray.Text = "Gloomy Cursor"; tray.ContextMenuStrip = new ContextMenuStrip(); tray.ContextMenuStrip.Opening += (s, e) => { menu(); e.Cancel = false; }; menu(); tray.DoubleClick += (s, e) => ShowSheet(); tray.Visible = true;
        Rebuild();
        // The mouse is listened to apart from the drawing, so that nothing here can ever slow it down.
        new Thread(listen) { IsBackground = true, Name = "mouse" }.Start(); new Thread(beat) { IsBackground = true, Name = "frames" }.Start(); new Thread(keys) { IsBackground = true, Name = "keys", Priority = ThreadPriority.AboveNormal }.Start();
        if (window) ShowSheet();
    }

    void listen() {
        hook = (code, w, l) => {
            if (code >= 0 && (int)w != 0x200) {
                var m = (Win.MOUSE)Marshal.PtrToStructure(l, typeof(Win.MOUSE)); int what = (int)w; var at = new V2(m.At.X, -m.At.Y) / Dpi; int wheel = (short)(m.Data >> 16);
                events.Enqueue(() => mouse(what, at, wheel));
            }
            return Win.CallNextHookEx(IntPtr.Zero, code, w, l);
        };
        Win.SetWindowsHookEx(14, hook, Win.GetModuleHandle(null), 0); Win.MSG q; while (Win.GetMessage(out q, IntPtr.Zero, 0, 0) > 0) { }
    }
    void mouse(int what, V2 at, int wheel) {
        if (!Prefs.Visible) return;
        if (what == 0x201) { downAt = at; Bear.Press(Tap.Left); } else if (what == 0x202) { downAt = null; Bear.Drop(); } else if (what == 0x204) Bear.Press(Tap.Right); else if (what == 0x207) Bear.Press(Tap.Both);
        else if (what == 0x20A) Bear.Scroll(wheel / 120.0 * 36);
    }
    /// A picture is asked for at each refresh of the screen, never faster than some sixty times a second.
    void beat() {
        double before = 0; var c = Stopwatch.StartNew();
        while (running) {
            double t = c.Elapsed.TotalSeconds; if (Win.DwmFlush() != 0 || c.Elapsed.TotalSeconds - t < 0.002) Thread.Sleep(12);
            t = c.Elapsed.TotalSeconds; if (t - before < 1 / 75.0) continue; before = t;
            if (Interlocked.CompareExchange(ref waiting, 1, 0) == 0) { try { home.BeginInvoke((Action)frame); } catch (InvalidOperationException) { return; } }
        }
    }
    /// Win and Shift together start a screenshot: it steps out of the picture before the S is even pressed.
    void keys() {
        bool was = false; while (running) { bool k = (Win.Down(0x5B) || Win.Down(0x5C)) && Win.Down(0x10); if (k && !was) shot = true; was = k; Thread.Sleep(5); }
    }

    public void Rebuild() {
        if (bearWindow != null) { bearWindow.Close(); dotWindow.Close(); bearWindow = dotWindow = null; }
        if (Prefs.Visible) { bearWindow = new Ghost(); dotWindow = new Ghost(); bearWindow.Show(); dotWindow.Show(); last = 0; } ApplyMarker();
    }
    public void ApplyMarker() { Bear.Close = Prefs.Marker == "none"; Bear.Apart = Prefs.Marker == "dot"; shownDot = 0; Arrow.Hide(Prefs.Visible && Prefs.Marker != "arrow" && !away); }
    public void SetScale(double s) { Prefs.Scale = s; Bear.Scale = s / BearRig.Big; }

    void frame() {
        double t0 = clock.Elapsed.TotalSeconds;
        try {
            Action e; while (events.TryDequeue(out e)) e(); if (bearWindow == null) return;
            double now = t0, dt = last == 0 ? 1 / 60.0 : Math.Min(now - last, 0.08); last = now; Win.PT m; if (!Win.GetCursorPos(out m)) return; var p = new V2(m.X, -m.Y) / Dpi;
            bool down = Win.Down(Win.GetSystemMetrics(23) != 0 ? 2 : 1); if (down && downAt != null && (p - downAt.Value).Len > 24) { Bear.Grab(); downAt = null; }
            // some drops never tell us the button went up
            if (Bear.Carrying && !down) Bear.Drop();
            if (now - busyAt > 0.1) { busyAt = now; bool b = Arrow.Busy; if (b) Bear.SetLoading(true, 0); else if (wasBusy) Bear.SetLoading(false, 2); wasBusy = b; }
            Bear.Pointer(p); Bear.Update(dt); step(now); if (away) return;
            if (now - raisedAt > 1) { raisedAt = now; bearWindow.Raise(); dotWindow.Raise(); }
            dot(m, down || Win.Down(1) || Win.Down(2), dt);
            double turn, s = Bear.Scale * Dpi; V2 at = Bear.Place(out turn) * Dpi; if (now - drawnAt >= Bear.DrawEvery / 60.0 - 0.005) { drawnAt = now; bearWindow.Picture(painter.Draw(Bear.Pose, s, turn)); }
            bearWindow.Put(new Point((int)Math.Round(at.X - Painter.X0 * s), (int)Math.Round(-at.Y - (Painter.Box - Painter.Y0) * s)));
        } finally { Interlocked.Exchange(ref waiting, 0); Frames++; Cost += clock.Elapsed.TotalSeconds - t0; }
    }
    void step(double now) {
        if (shot) { shot = false; hideUntil = now + 0.8; }
        if ((Win.Down(0x5B) || Win.Down(0x5C)) && Win.Down(0x10)) hideUntil = now + 0.8; else if (now < hideUntil && snipping()) hideUntil = now + 0.5;
        bool h = now < hideUntil; if (h == away) return; away = h; bearWindow.Out(h); dotWindow.Out(h); Arrow.Hide(!h && Prefs.Marker != "arrow");
    }
    /// The screenshot tool is in front, choosing an area.
    static bool snipping() { int pid; Win.GetWindowThreadProcessId(Win.GetForegroundWindow(), out pid); try { using (var p = Process.GetProcessById(pid)) return p.ProcessName == "SnippingTool" || p.ProcessName == "ScreenClippingHost"; } catch (ArgumentException) { return false; } catch (InvalidOperationException) { return false; } }

    /// The exact spot a click lands on. It shrinks while a button is down.
    void dot(Win.PT m, bool down, double dt) {
        dotSize += ((down ? 0.65 : 1) - dotSize) * (1 - Math.Exp(-dt / 0.03)); int w = (int)(14 * Dpi);
        if (Prefs.Marker != "dot") { if (shownDot != -1) { shownDot = -1; using (var b = new Bitmap(1, 1, PixelFormat.Format32bppPArgb)) dotWindow.Picture(b); dotWindow.Put(new Point(m.X, m.Y)); } return; }
        if (Math.Abs(shownDot - dotSize) > 0.01) { shownDot = dotSize; using (var b = new Bitmap(w, w, PixelFormat.Format32bppPArgb)) { using (Graphics g = Graphics.FromImage(b)) using (var c = new SolidBrush(DotColor)) { g.SmoothingMode = SmoothingMode.AntiAlias; float r = (float)(4.5 * Dpi * dotSize); g.FillEllipse(c, w / 2f - r, w / 2f - r, 2 * r, 2 * r); } dotWindow.Picture(b); } }
        dotWindow.Put(new Point(m.X - w / 2, m.Y - w / 2));
    }
    public static Color Ink(int h) { return Color.FromArgb(h >> 16 & 255, h >> 8 & 255, h & 255); }
    public static Color DotColor { get { return Ink(Prefs.Dot == "pink" ? BearRig.PINK : BearRig.LINE); } }

    void menu() {
        var m = tray.ContextMenuStrip.Items; m.Clear(); Func<string, bool, Action, ToolStripMenuItem> item = (t, on, f) => { var i = new ToolStripMenuItem(t) { Checked = on }; i.Click += (s, e) => f(); return i; };
        m.Add(item(Prefs.Say("Mostrar osito", "Show bear"), Prefs.Visible, () => { Prefs.Visible = !Prefs.Visible; Rebuild(); }));
        var sub = new ToolStripMenuItem(Prefs.Say("Puntero", "Pointer")); m.Add(sub);
        foreach (var k in new[] { new[] { "arrow", Prefs.Say("Flecha", "Arrow") }, new[] { "dot", Prefs.Say("Punto", "Dot") }, new[] { "none", Prefs.Say("Solo el osito", "Only the bear") } }) { string id = k[0]; sub.DropDownItems.Add(item(k[1], Prefs.Marker == id, () => { Prefs.Marker = id; ApplyMarker(); })); }
        m.Add(new ToolStripSeparator()); m.Add(item(Prefs.Say("Abrir la ventana…", "Open the window…"), false, ShowSheet)); m.Add(new ToolStripSeparator()); m.Add(item(Prefs.Say("Salir", "Quit"), false, Quit));
    }
    public void ShowSheet() {
        if (sheet == null) { sheet = new SheetForm(this); sheet.FormClosed += (s, e) => sheet = null; sheet.Show(); }
        if (sheet.WindowState == FormWindowState.Minimized) sheet.WindowState = FormWindowState.Normal; sheet.Activate(); Win.SetForegroundWindow(sheet.Handle);
    }
    public SheetForm Sheet { get { return sheet; } }
    public void Call(Action f) { home.BeginInvoke(f); }
    public void Quit() { running = false; Arrow.Hide(false); tray.Visible = false; ExitThread(); }

    public static Bitmap FaceImage(int px) { var b = new Bitmap(px, px, PixelFormat.Format32bppPArgb); using (Graphics g = Graphics.FromImage(b)) BearRig.Face(g, new RectangleF(0, 0, px, px)); return b; }
    static Icon FaceIcon(int px) { using (Bitmap b = FaceImage(px)) { IntPtr h = b.GetHicon(); try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { /* the icon keeps using it for as long as the app runs */ } } }
}

static class Program {
    static void icon(string file) {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 }; var png = sizes.Select(s => { using (var b = BearApp.FaceImage(s)) using (var m = new MemoryStream()) { b.Save(m, ImageFormat.Png); return m.ToArray(); } }).ToArray();
        using (var w = new BinaryWriter(File.Create(file))) {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length); int at = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++) { w.Write((byte)(sizes[i] & 255)); w.Write((byte)(sizes[i] & 255)); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(at); at += png[i].Length; }
            foreach (var p in png) w.Write(p);
        }
    }
    static void aware() { try { if (Win.SetProcessDpiAwarenessContext((IntPtr)(-4))) return; } catch (EntryPointNotFoundException) { } Win.SetProcessDPIAware(); }

    [STAThread]
    static int Main(string[] a) {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture; aware(); IntPtr dc = Win.GetDC(IntPtr.Zero); BearApp.Dpi = Win.GetDeviceCaps(dc, 88) / 96.0; Win.ReleaseDC(IntPtr.Zero, dc);
        if (a.Length == 2 && a[0] == "--icon") { icon(a[1]); return 0; }
        // a second, tiny copy waits for the first to end, whatever ends it, and gives the arrow back
        if (a.Length == 2 && a[0] == "--watch") { try { using (var p = Process.GetProcessById(int.Parse(a[1]))) p.WaitForExit(); } catch (ArgumentException) { } Arrow.Restore(); return 0; }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        if (a.Length == 2 && a[0] == "--test") return Tests.Run(a[1]);
#endif
        bool first; using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\BearCursorShow", out first)) {
            // only one bear at a time: opening it again brings up its window
            if (!first) { show.Set(); return 0; }
            // the folder keeps its first name, so that nobody loses their settings
            Prefs.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bear Cursor", "settings.txt")); Arrow.Restore();
            Process.Start(new ProcessStartInfo(Application.ExecutablePath, "--watch " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
            var app = new BearApp(true); ThreadPool.RegisterWaitForSingleObject(show, (s, late) => app.Call(app.ShowSheet), null, -1, false);
            Application.Run(app); Arrow.Restore();
        }
        return 0;
    }
}
