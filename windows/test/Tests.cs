// Only in the test build: draws every move, runs the bear without a screen, then runs the real thing and takes pictures of it.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Tests {
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(int f, int x, int y, int d, IntPtr e);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr w);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int how);
    static StreamWriter log; static int bad;
    static void check(bool ok, string what) { log.WriteLine((ok ? "ok   " : "FAIL ") + what); if (!ok) bad++; log.Flush(); }

    public static int Run(string dir) {
        Directory.CreateDirectory(dir); using (log = new StreamWriter(Path.Combine(dir, "log.txt"))) {
            try { poses(Path.Combine(dir, "poses.png")); alone(); live(dir); } catch (Exception e) { check(false, e.ToString()); } finally { Arrow.Restore(); }
            log.WriteLine(bad == 0 ? "ALL OK" : bad + " FAILED");
        }
        return bad;
    }
    static void poses(string file) {
        double[] times = { 0.12, 0.35, 0.6, 0.85 }, yaws = { 0, 60, 150, -110 };
        using (var b = new Bitmap(12 * 200, 4 * 200, PixelFormat.Format32bppPArgb)) {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            using (Graphics g = Graphics.FromImage(b)) {
                g.Clear(Color.White);
                for (int r = 0; r < 4; r++) for (int c = 0; c < 12; c++) { Pose p = Clips.At((Clip)c, times[r]); p[Pose.YAW] += (Clips.Face((Clip)c) ?? ((Clip)c == Clip.Hang ? 0 : -28 * Sums.DEG)) + yaws[r] * Sums.DEG; var s = g.Save(); g.TranslateTransform(c * 200 + 100, r * 200 + 160); g.ScaleTransform(1, -1); new BearRig { Detail = 56, Wears = r % 2 == 1 }.Draw(g, p); g.Restore(s); }
            }
            log.WriteLine("48 pictures in " + t0.ElapsedMilliseconds + " ms"); b.Save(file, ImageFormat.Png);
        }
    }
    /// A minute and a half of mouse, without a mouse.
    static void alone() {
        var b = new BearController { Scale = 0.52 }; var seen = new HashSet<Clip>(); bool sane = true; double most = 0; V2 at = new V2(600, -400), was = new V2(0, 0); int n = 0;
        Action<double, Func<double, V2>> go = (d, f) => { for (double t = 0; t < d; t += 1 / 60.0) { at = f(t); b.Pointer(at); b.Update(1 / 60.0); seen.Add(b.Clip); double a; V2 q = b.Place(out a); if (double.IsNaN(q.X + q.Y + a) || b.Pose.n.Any(x => double.IsNaN(x) || Math.Abs(x) > 1000)) sane = false; if (n++ > 0) most = Math.Max(most, (q - was).Len); was = q; } };
        V2 o = at; go(1, t => o); go(3, t => o + new V2(60 * t, 10 * t)); o = at; go(2, t => o + new V2(700 * t, 0)); o = at; foreach (Tap k in new[] { Tap.Left, Tap.Right, Tap.Both }) { b.Press(k); go(0.8, t => o); }
        for (int i = 0; i < 30; i++) { b.Scroll(36); go(0.05, t => o); } go(1.5, t => o); b.Grab(); go(1.5, t => o + new V2(-200 * t, 0)); b.Drop(); o = at; go(1, t => o);
        go(1.5, t => o + new V2(120 * Math.Sin(t * 22), 0)); go(4, t => o); b.SetLoading(true, 0); go(4, t => o); b.SetLoading(false, 0); go(32, t => o);
        check(sane, "no nonsense numbers"); foreach (Clip c in Enum.GetValues(typeof(Clip))) check(seen.Contains(c), "plays " + c); check(most < 60, "never jumps: at most " + most.ToString("0.0") + " points between two pictures");
    }
    static void shoot(string file) { Rectangle r = Screen.PrimaryScreen.Bounds; using (var b = new Bitmap(r.Width, r.Height)) { using (Graphics g = Graphics.FromImage(b)) { IntPtr to = g.GetHdc(), from = GetDC(IntPtr.Zero); BitBlt(to, 0, 0, r.Width, r.Height, from, r.X, r.Y, 0x40CC0020); ReleaseDC(IntPtr.Zero, from); g.ReleaseHdc(to); } b.Save(file, ImageFormat.Png); } }
    /// The app as it is, with a pointer that moves by itself.
    static void live(string dir) {
        var app = new BearApp(true); Exception wrong = null; int frames = 0; double cost = 0, took = 0; Application.ThreadException += (s, e) => { wrong = e.Exception; app.Quit(); };
        new Thread(() => {
            try {
                Action<string> say = s => shoot(Path.Combine(dir, s + ".png")); Rectangle r = Screen.PrimaryScreen.Bounds; Thread.Sleep(2500); say("window"); app.Call(() => { using (var b = new Bitmap(app.Sheet.ClientSize.Width, app.Sheet.ClientSize.Height)) { app.Sheet.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(dir, "sheet.png")); } }); Thread.Sleep(600);
                app.Call(() => { app.Sheet.Pick(5); }); Thread.Sleep(1500); say("dizzy"); app.Call(() => { log.WriteLine("window paints: " + app.Sheet.Painted + ", " + (1000 * app.Sheet.Cost / Math.Max(1, app.Sheet.Painted)).ToString("0.0") + " ms each"); BearRig.Nappy = true; app.Sheet.Close(); }); Thread.Sleep(2500);
                int f0 = app.Frames; double c0 = app.Cost; var w = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 90; i++) { SetCursorPos(150 + i * 5, r.Height / 2 + (int)(60 * Math.Sin(i / 14.0))); Thread.Sleep(16); if (i == 60) say("walk"); }
                mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(40); mouse_event(4, 0, 0, 0, IntPtr.Zero); Thread.Sleep(110); say("click"); check(app.Bear.Clip == Clip.PawRight, "a real click makes it click: " + app.Bear.Clip); Thread.Sleep(700);
                for (int i = 0; i < 24; i++) { mouse_event(0x800, 0, 0, -120, IntPtr.Zero); Thread.Sleep(40); } say("scroll"); check(app.Bear.Clip == Clip.Hang, "a real wheel makes it hang: " + app.Bear.Clip); Thread.Sleep(1500);
                took = w.Elapsed.TotalSeconds; frames = app.Frames - f0; cost = app.Cost - c0; Thread.Sleep(1500); say("rest"); check(Arrow.Hidden, "the arrow is hidden"); app.Call(app.Quit);
            } catch (Exception e) { wrong = e; app.Call(app.Quit); }
        }) { IsBackground = true }.Start();
        Application.Run(app); check(wrong == null, "nothing went wrong " + wrong); check(frames / Math.Max(took, 1) > 30, "moves " + (frames / Math.Max(took, 1)).ToString("0") + " times a second, " + (1000 * cost / Math.Max(1, frames)).ToString("0.0") + " ms each");
    }
}
