// The window: how the bear looks, and everything it does. All white, no boxes.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;

/// Keeps the ears and the tail swinging from one picture to the next.
sealed class Puppet {
    Flow flow = new Flow(); Clip? clip; public double T;
    public Pose Next(Clip c, double dt) {
        if (clip != c) { clip = c; T = 0; flow = new Flow(); }
        dt = Sums.Clamp(dt, 0.001, 0.08); T += dt / Clips.Duration(c); double rest = Clips.Loops(c) ? 0 : 0.7 / Clips.Duration(c); if (T >= 1 + rest) T -= 1 + rest;
        Pose p = Clips.At(c, Math.Min(T, 1)); flow.Step(p, new V3(0, 0, c == Clip.Run ? 220 : c == Clip.Walk ? 64 : c == Clip.Carry ? 50 : 0), 0, dt); return p;
    }
}

sealed class SheetForm : Form {
    static readonly Color ink = BearApp.Ink(0x773133), rose = BearApp.Ink(0xD43B73), dim = BearApp.Ink(0x8C4F59), candy = BearApp.Ink(0xFFDBE7);
    static readonly Clip[] order = { Clip.PawRight, Clip.PawLeft, Clip.PawBoth, Clip.Carry, Clip.Hang, Clip.Tumble, Clip.Run, Clip.Walk, Clip.Idle, Clip.Sit, Clip.Draw, Clip.Loading };
    static readonly string[] es = { "Pata derecha", "Pata izquierda", "Las dos patas", "Arrastrar", "Scroll", "Mareo", "Correr", "Gatear", "Mirar", "Sentarse", "Pintar", "Cubos" }, en = { "Right paw", "Left paw", "Both paws", "Dragging", "Scrolling", "Dizzy", "Running", "Crawling", "Looking", "Sitting", "Drawing", "Blocks" };
    readonly BearApp app; readonly Timer timer = new Timer { Interval = 33 }; readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly Puppet big = new Puppet(); readonly Puppet[] small = Enumerable.Range(0, 12).Select(i => new Puppet()).ToArray(); readonly Pose[] poses = new Pose[12]; readonly double[] seen = new double[12]; Pose portrait = Clips.At(Clip.Sit, 0.1);
    readonly BearRig bigRig = new BearRig { Detail = 72 }; readonly BearRig[] rigs = Enumerable.Range(0, 12).Select(i => new BearRig { Detail = 44 }).ToArray(); readonly double[] grow = Enumerable.Repeat(1.0, 12).ToArray();
    Clip shown = Clip.Sit; double yaw = -25, bigSeen; int turn, over = -1; bool sliding; Point? pulling; double pulledFrom; float k = 1; RectangleF slider, face;
    sealed class Spot { public RectangleF R; public Action Do; } readonly List<Spot> spots = new List<Spot>(); readonly RectangleF[] cards = new RectangleF[12];
    readonly string titleFont = new InstalledFontCollection().Families.Any(f => f.Name == "Arial Rounded MT Bold") ? "Arial Rounded MT Bold" : "Segoe UI Semibold";
    public double Cost; public int Painted;

    public SheetForm(BearApp a) {
        app = a; Text = "Gloomy Cursor"; BackColor = Color.White; DoubleBuffered = true; AutoScaleMode = AutoScaleMode.None; k = (float)BearApp.Dpi; StartPosition = FormStartPosition.CenterScreen; ShowIcon = true;
        using (Bitmap b = BearApp.FaceImage(32)) Icon = Icon.FromHandle(b.GetHicon());
        Rectangle area = Screen.PrimaryScreen.WorkingArea; ClientSize = new Size((int)Math.Min(1140 * k, area.Width * 0.94), (int)Math.Min(790 * k, area.Height * 0.9)); MinimumSize = new Size((int)Math.Min(640 * k, area.Width), (int)Math.Min(600 * k, area.Height));
        for (int i = 0; i < 12; i++) poses[i] = Clips.At(order[i], 0.3); timer.Tick += (s, e) => tick(); timer.Start(); layout();
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { timer.Dispose(); base.OnFormClosed(e); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); if (app != null) { layout(); Invalidate(); } }

    /// They only move while the window is the one in use. A third of the small ones at a time.
    void tick() {
        if (WindowState == FormWindowState.Minimized || ActiveForm != this) return; double now = clock.Elapsed.TotalSeconds;
        portrait = big.Next(shown, now - bigSeen); bigSeen = now; Invalidate(Rectangle.Round(face)); turn++;
        for (int i = 0; i < 12; i++) { grow[i] += ((i == over ? 1.12 : 1) - grow[i]) * 0.35; if (i % 2 != turn % 2 && i != over) continue; poses[i] = small[i].Next(order[i], now - seen[i]); seen[i] = now; Invalidate(Rectangle.Round(cards[i])); }
    }

    bool wide { get { return ClientSize.Width >= 900 * k; } }
    float X, Y, W;   // where the choices go
    void layout() {
        float w = ClientSize.Width, h = ClientSize.Height, m = 22 * k, left, top;
        if (wide) { X = 44 * k; W = 304 * k; Y = Math.Max(150 * k, h - 420 * k); face = new RectangleF(X, 30 * k, W, Y - 40 * k); left = 392 * k; top = m; }
        else { W = 300 * k; X = w - W - m; Y = m; face = new RectangleF(m, m, X - 2 * m, 270 * k); left = m; top = 350 * k; }
        float cw = (w - left - m) / 4, ch = (h - top - m / 2) / 3; for (int i = 0; i < 12; i++) cards[i] = new RectangleF(left + cw * (i % 4), top + ch * (i / 4), cw, ch);
    }

    void write(Graphics g, string s, RectangleF r, float size, Color c, bool title, StringAlignment a) { using (var f = new Font(title ? titleFont : "Segoe UI", size * k, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c)) using (var o = new StringFormat(StringFormatFlags.NoWrap) { Alignment = a, LineAlignment = StringAlignment.Center }) g.DrawString(s, f, b, r, o); }
    static GraphicsPath pill(RectangleF r) { var p = new GraphicsPath(); float d = Math.Max(1, r.Height); p.AddArc(r.X, r.Y, d, d, 90, 180); p.AddArc(r.Right - d, r.Y, d, d, 270, 180); p.CloseFigure(); return p; }
    static void pill(Graphics g, RectangleF r, Color c) { using (var p = pill(r)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
    /// The one in use is pink and underlined.
    void choice(Graphics g, string s, RectangleF r, bool on) { write(g, s, r, 12.5f, on ? rose : dim, false, StringAlignment.Center); if (on) { float w; using (var f = new Font("Segoe UI", 12.5f * k, GraphicsUnit.Pixel)) w = g.MeasureString(s, f).Width - 6 * k; pill(g, new RectangleF(r.X + (r.Width - w) / 2, r.Bottom, w, 2.5f * k), rose); } }
    static void bear(Graphics g, BearRig rig, Pose p, double x, double y, double s, double turn) { var t = g.Save(); g.TranslateTransform((float)x, (float)y); g.RotateTransform((float)(-turn / Sums.DEG)); g.ScaleTransform((float)(s / BearRig.Big), (float)(-s / BearRig.Big)); rig.Draw(g, p); g.Restore(t); }
    void add(RectangleF r, Action f) { spots.Add(new Spot { R = r, Do = f }); }

    protected override void OnPaint(PaintEventArgs e) {
        var t0 = clock.Elapsed.TotalSeconds; Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; g.Clear(Color.White);
        for (int i = 0; i < 12; i++) {
            RectangleF r = cards[i]; if (!e.ClipRectangle.IntersectsWith(Rectangle.Round(r))) continue; double th = 34 * k, h = r.Height - th, s = Math.Min(h / 135, r.Width / 150) * grow[i]; Pose p = poses[i].Copy(); if (order[i] != Clip.Hang) p[Pose.YAW] += Clips.Face(order[i]) ?? -28 * Sums.DEG;
            bear(g, rigs[i], p, r.X + r.Width / 2, r.Y + (order[i] == Clip.Hang ? h - 8 * k : h * 0.8), s, 0); write(g, (Prefs.Spanish ? es : en)[i], new RectangleF(r.X, r.Bottom - (float)th, r.Width, 24 * k), 15, order[i] == shown ? rose : ink, true, StringAlignment.Center);
        }
        if (e.ClipRectangle.IntersectsWith(Rectangle.Round(face))) {
            Pose p = portrait.Copy(); double? f = Clips.Face(shown); p[Pose.YAW] += (shown == Clip.Hang || f != null ? yaw + 25 : yaw) * Sums.DEG + (f ?? 0); double fit = Math.Min(1.25 * k, face.Height / 262.0), cx = face.X + face.Width / 2;
            if (shown == Clip.Hang) { double a = 0.07 * Math.Sin(big.T * 2 * Math.PI), h = Moves.HoldY * 0.927 * 1.55 / BearRig.Big * fit; bear(g, bigRig, p, cx + Math.Sin(a) * h, face.Y + face.Height / 2 - 100 * fit + Math.Cos(a) * h, 1.55 * fit, a); } else bear(g, bigRig, p, cx, face.Y + face.Height * 0.8, 1.75 * fit, 0);
        }
        var rest = Rectangle.Round(new RectangleF(X - 10 * k, wide ? Y : 0, W + 20 * k, wide ? ClientSize.Height : 345 * k)); if (e.ClipRectangle.IntersectsWith(rest) || !wide) choices(g); Cost += clock.Elapsed.TotalSeconds - t0; Painted++;
    }

    void choices(Graphics g) {
        spots.Clear(); float y = Y, third = W / 3, half = W / 2; bool dotted = Prefs.Marker == "dot"; string[] ids = { "arrow", "dot", "none" }, names = { Prefs.Say("Flecha", "Arrow"), Prefs.Say("Punto", "Dot"), Prefs.Say("Solo osito", "Only bear") };
        write(g, Prefs.Say("Puntero", "Pointer"), new RectangleF(X - 3 * k, y, W, 22 * k), 16, ink, true, StringAlignment.Near); y += 26 * k;
        for (int i = 0; i < 3; i++) {
            float cx = X + third * (i + 0.5f), cy = y + 20 * k; string id = ids[i];
            if (i == 0) { var t = g.Save(); g.TranslateTransform(cx - 6 * k, cy - 11 * k); g.ScaleTransform(1.15f * k, 1.15f * k); using (var b = new SolidBrush(ink)) g.FillPolygon(b, new[] { new PointF(0, 0), new PointF(0, 16.5f), new PointF(3.9f, 12.9f), new PointF(6.5f, 19), new PointF(9.2f, 17.8f), new PointF(6.7f, 11.9f), new PointF(11.8f, 11.9f) }); g.Restore(t); }
            else if (i == 1) using (var b = new SolidBrush(BearApp.DotColor)) g.FillEllipse(b, cx - 6.5f * k, cy - 6.5f * k, 13 * k, 13 * k); else BearRig.Face(g, new RectangleF(cx - 17 * k, cy - 17 * k, 34 * k, 34 * k));
            choice(g, names[i], new RectangleF(X + third * i, y + 41 * k, third, 18 * k), Prefs.Marker == id); add(new RectangleF(X + third * i, y, third, 66 * k), () => { Prefs.Marker = id; app.ApplyMarker(); Invalidate(); });
        }
        y += 70 * k;
        if (dotted) {
            write(g, Prefs.Say("Color del punto", "Dot colour"), new RectangleF(X - 3 * k, y, W, 26 * k), 13, ink, false, StringAlignment.Near);
            for (int i = 0; i < 2; i++) { string id = i == 0 ? "pink" : "brown"; var r = new RectangleF(X + W - (66 - 36 * i) * k, y, 26 * k, 26 * k); using (var b = new SolidBrush(BearApp.Ink(i == 0 ? BearRig.PINK : BearRig.LINE))) g.FillEllipse(b, r.X + 4 * k, r.Y + 4 * k, 18 * k, 18 * k); using (var p = new Pen(Prefs.Dot == id ? ink : Color.FromArgb(70, dim), 2.5f * k)) g.DrawEllipse(p, r.X + 1.3f * k, r.Y + 1.3f * k, 23.4f * k, 23.4f * k); add(r, () => { Prefs.Dot = id; app.ApplyMarker(); Invalidate(); }); }
        }
        y += 34 * k; write(g, Prefs.Say("Ropita", "Clothes"), new RectangleF(X - 3 * k, y, W, 22 * k), 16, ink, true, StringAlignment.Near); y += 24 * k;
        for (int i = 0; i < 2; i++) {
            bool n = i == 1; Pose p = Moves.Seated.Copy(); p[Pose.YAW] = 145 * Sums.DEG; bear(g, new BearRig { Wears = n }, p, X + half * (i + 0.5f), y + 50 * k, 0.44 * k, 0);
            choice(g, n ? Prefs.Say("Con pañal", "Diaper") : Prefs.Say("Sin nada", "Nothing"), new RectangleF(X + half * i, y + 56 * k, half, 18 * k), Prefs.Nappy == n); add(new RectangleF(X + half * i, y, half, 82 * k), () => { Prefs.Nappy = n; BearRig.Nappy = n; Invalidate(); });
        }
        y += 90 * k; write(g, Prefs.Say("Tamaño", "Size"), new RectangleF(X - 3 * k, y, W, 22 * k), 16, ink, true, StringAlignment.Near); write(g, Math.Round(Prefs.Scale * 100) + " %", new RectangleF(X, y, W, 22 * k), 13, dim, false, StringAlignment.Far); y += 26 * k;
        slider = new RectangleF(X, y, W, 22 * k); float u = (float)((Prefs.Scale - 0.3) / 0.9), sx = X + 10 * k + u * (W - 20 * k), sy = y + 11 * k; pill(g, new RectangleF(X, sy - 2.5f * k, W, 5 * k), BearApp.Ink(0xE8E4E6)); pill(g, new RectangleF(X, sy - 2.5f * k, sx - X, 5 * k), rose); knob(g, sx, sy, 10);
        y += 32 * k; write(g, Prefs.Say("Osito en pantalla", "Bear on screen"), new RectangleF(X - 3 * k, y, W, 24 * k), 16, ink, true, StringAlignment.Near); var sw = new RectangleF(X + W - 48 * k, y, 48 * k, 24 * k); pill(g, sw, Prefs.Visible ? rose : BearApp.Ink(0xD8D2D5)); knob(g, Prefs.Visible ? sw.Right - 12 * k : sw.X + 12 * k, sw.Y + 12 * k, 10); add(new RectangleF(X, y, W, 24 * k), () => { Prefs.Visible = !Prefs.Visible; app.Rebuild(); Invalidate(); });
        y += 40 * k; var q = new RectangleF(X, y, 72 * k, 32 * k); pill(g, q, candy); write(g, Prefs.Say("Salir", "Quit"), q, 14, ink, true, StringAlignment.Center); add(q, app.Quit);
        for (int i = 0; i < 2; i++) { bool sp = i == 0; var r = new RectangleF(X + W - (150 - 76 * i) * k, y + 5 * k, 72 * k, 18 * k); choice(g, sp ? "Spanish" : "English", r, Prefs.Spanish == sp); add(RectangleF.Inflate(r, 0, 6 * k), () => { Prefs.Spanish = sp; Invalidate(); }); }
    }
    void knob(Graphics g, float x, float y, float r) { r *= k; using (var b = new SolidBrush(Color.FromArgb(40, 60, 20, 30))) g.FillEllipse(b, x - r - k, y - r, 2 * r + 2 * k, 2 * r + 2 * k); g.FillEllipse(Brushes.White, x - r, y - r, 2 * r, 2 * r); }

    void slide(int x) { app.SetScale(0.3 + 0.9 * Sums.Clamp((x - slider.X - 10 * k) / (slider.Width - 20 * k), 0, 1)); Invalidate(Rectangle.Round(new RectangleF(X - 12 * k, slider.Y - 30 * k, W + 24 * k, 60 * k))); }
    public void Pick(int i) { shown = order[i]; yaw = -25; Clip c = shown; if (c == Clip.PawLeft) app.Bear.Press(Tap.Right); else if (c == Clip.PawRight) app.Bear.Press(Tap.Left); else if (c == Clip.PawBoth) app.Bear.Press(Tap.Both); else app.Bear.Perform(c); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) {
        base.OnMouseDown(e); if (e.Button != MouseButtons.Left) return; if (RectangleF.Inflate(slider, 0, 5 * k).Contains(e.Location)) { sliding = true; slide(e.X); return; }
        Spot hit = spots.FirstOrDefault(s => s.R.Contains(e.Location)); if (hit != null) { hit.Do(); return; }
        for (int i = 0; i < 12; i++) if (cards[i].Contains(e.Location)) { Pick(i); return; }
        if (face.Contains(e.Location)) { pulling = e.Location; pulledFrom = yaw; }
    }
    protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); if (sliding) slide(e.X); else if (pulling != null) yaw = pulledFrom + (e.X - pulling.Value.X) * 0.9 / k; over = Array.FindIndex(cards, r => r.Contains(e.Location)); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); sliding = false; pulling = null; }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over = -1; }
}
