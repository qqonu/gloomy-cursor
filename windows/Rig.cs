// The bear, drawn from any angle. A port of Sources/Rig.swift: same numbers, same drawing.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;

public struct V2 {
    public double X, Y;
    public V2(double x, double y) { X = x; Y = y; }
    public static V2 operator +(V2 a, V2 b) { return new V2(a.X + b.X, a.Y + b.Y); }
    public static V2 operator -(V2 a, V2 b) { return new V2(a.X - b.X, a.Y - b.Y); }
    public static V2 operator *(V2 a, double k) { return new V2(a.X * k, a.Y * k); }
    public static V2 operator /(V2 a, double k) { return new V2(a.X / k, a.Y / k); }
    public double Len { get { return Math.Sqrt(X * X + Y * Y); } }
    public double Dot(V2 b) { return X * b.X + Y * b.Y; }
}

public struct V3 {
    public double X, Y, Z;
    public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
    public double this[int i] { get { return i == 0 ? X : i == 1 ? Y : Z; } }
    public static V3 operator +(V3 a, V3 b) { return new V3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
    public static V3 operator -(V3 a, V3 b) { return new V3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
    public static V3 operator *(V3 a, double k) { return new V3(a.X * k, a.Y * k, a.Z * k); }
    public static V3 operator *(V3 a, V3 b) { return new V3(a.X * b.X, a.Y * b.Y, a.Z * b.Z); }
    public static V3 operator /(V3 a, V3 b) { return new V3(a.X / b.X, a.Y / b.Y, a.Z / b.Z); }
    public static V3 operator /(V3 a, double k) { return new V3(a.X / k, a.Y / k, a.Z / k); }
    public double Dot(V3 b) { return X * b.X + Y * b.Y + Z * b.Z; }
    public double Len { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
    public V3 Unit { get { return this / Len; } }
    public V3 Cross(V3 b) { return new V3(Y * b.Z - Z * b.Y, Z * b.X - X * b.Z, X * b.Y - Y * b.X); }
}

/// Three rows.
public struct M3 {
    public V3 A, B, C;
    public M3(V3 a, V3 b, V3 c) { A = a; B = b; C = c; }
    public static V3 operator *(M3 m, V3 v) { return new V3(m.A.Dot(v), m.B.Dot(v), m.C.Dot(v)); }
    public M3 T { get { return new M3(new V3(A.X, B.X, C.X), new V3(A.Y, B.Y, C.Y), new V3(A.Z, B.Z, C.Z)); } }
    public static M3 operator *(M3 m, M3 n) { M3 t = n.T; return new M3(t * m.A, t * m.B, t * m.C); }
}

/// The little sums everything here is made of.
public class Sums {
    public const double DEG = Math.PI / 180;
    public static double Clamp(double x, double a, double b) { return Math.Min(Math.Max(x, a), b); }
    public static double Mix(double a, double b, double t) { return a + (b - a) * t; }
    public static V2 Mix(V2 a, V2 b, double t) { return a + (b - a) * t; }
    public static V3 Mix(V3 a, V3 b, double t) { return a + (b - a) * t; }
    public static double Smooth(double a, double b, double x) { double t = Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
    public static double Wrap(double a) { return Math.Atan2(Math.Sin(a), Math.Cos(a)); }
    public static M3 RotX(double a) { return new M3(new V3(1, 0, 0), new V3(0, Math.Cos(a), -Math.Sin(a)), new V3(0, Math.Sin(a), Math.Cos(a))); }
    public static M3 RotY(double a) { return new M3(new V3(Math.Cos(a), 0, Math.Sin(a)), new V3(0, 1, 0), new V3(-Math.Sin(a), 0, Math.Cos(a))); }
    public static M3 RotZ(double a) { return new M3(new V3(Math.Cos(a), -Math.Sin(a), 0), new V3(Math.Sin(a), Math.Cos(a), 0), new V3(0, 0, 1)); }
    public static M3 Diag(double x, double y, double z) { return new M3(new V3(x, 0, 0), new V3(0, y, 0), new V3(0, 0, z)); }
    public static readonly M3 One = Diag(1, 1, 1);
    public static double Pow(double x, double p) { return Math.Pow(x, p); }
    public static double Exp(double x) { return Math.Exp(x); }
    public static double Sin(double x) { return Math.Sin(x); }
    public static double Cos(double x) { return Math.Cos(x); }
}

/// Every number that describes one instant of the bear. +x is the bear's left, +y up, +z forward.
/// A plain row of numbers, so two poses can be blended one by one. The names say where each one is.
public sealed class Pose : Sums {
    public const int YAW = 0, PITCH = 1, ROLL = 2, LIFT = 3, PIVOT = 4, SQUASH = 5, SHOULDER = 6, PAWR = 7, BODY = 8, BODYR = 11, BPITCH = 14, BROLL = 15, BYAW = 16,
        HEAD = 17, HYAW = 20, HPITCH = 21, HROLL = 22, EARL = 23, EARR = 24, FL = 25, FR = 28, BL = 31, BR = 34, TOEL = 37, TOER = 40, FOOTR = 43, TAILAT = 44, TAIL = 47,
        SWAYL = 48, SWAYR = 51, SWAYT = 54, OPEN = 57, CRAYON = 58, SCRIBBLE = 59, BLOCKS = 60, BLOCK0 = 61, TUMBLE0 = 64, COUNT = 65;
    public static readonly int[] Angular = { YAW, PITCH, ROLL, HYAW };
    static readonly double[] rest = {
        0, 0, 0, 0, 30, 1, 0.6, 8.4, 0, 33, -9, 25.5, 20, 25, 0, 0, 0,
        0, 64, 27, 0, 10 * DEG, 0, 0, 0, 19.5, 9, 28, -19.5, 9, 18, 15.5, 9.5, -18, -15.5, 9.5, -25, 3, 3, -11, -3, 3, -11, 8.6, 0, 0.84, -1.08, 0,
        0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0 };
    public double[] n;
    public Pose() { n = (double[])rest.Clone(); }
    public Pose(double[] from) { n = (double[])from.Clone(); }
    public Pose Copy() { return new Pose(n); }
    public double this[int i] { get { return n[i]; } set { n[i] = value; } }
    public V3 V(int i) { return new V3(n[i], n[i + 1], n[i + 2]); }
    public void Set(int i, V3 v) { n[i] = v.X; n[i + 1] = v.Y; n[i + 2] = v.Z; }
    public void Set(int i, double x, double y, double z) { n[i] = x; n[i + 1] = y; n[i + 2] = z; }
    public void Add(int i, V3 v) { n[i] += v.X; n[i + 1] += v.Y; n[i + 2] += v.Z; }
    public static Pose Lerp(Pose a, Pose b, double t) {
        if (t >= 1) return b.Copy();
        Pose o = a.Copy(), q = b.Copy();
        foreach (int k in Angular) q[k] = a[k] + Wrap(b[k] - a[k]);
        for (int i = 0; i < COUNT; i++) o.n[i] += (q.n[i] - o.n[i]) * t;
        return o;
    }
}

/// A convex solid. Only its support function matters: that is enough to get an exact silhouette.
sealed class Solid {
    public enum K { Blob, Limb, Cut }
    public K Kind; public V3 C, S, B; public M3 R; public double P, Ra, Rb, At, Way;
    public static Solid Blob(V3 c, M3 r, V3 s, double p) { return new Solid { Kind = K.Blob, C = c, R = r, S = s, P = p }; }
    public static Solid Cut(V3 c, M3 r, V3 s, double p, double at, double way) { return new Solid { Kind = K.Cut, C = c, R = r, S = s, P = p, At = at, Way = way }; }
    public static Solid Limb(V3 a, double ra, V3 b, double rb) { return new Solid { Kind = K.Limb, C = a, Ra = ra, B = b, Rb = rb }; }
    V3 blob(V3 d) {
        V3 l = R.T * d; double q = P / (P - 1);
        V3 m = new V3(Math.Abs(l.X * S.X), Math.Abs(l.Y * S.Y), Math.Abs(l.Z * S.Z));
        double n = Math.Max(Math.Pow(Math.Pow(m.X, q) + Math.Pow(m.Y, q) + Math.Pow(m.Z, q), 1 / q), 1e-9);
        return C + R * new V3(S.X * (l.X < 0 ? -1 : 1) * Math.Pow(m.X / n, q - 1), S.Y * (l.Y < 0 ? -1 : 1) * Math.Pow(m.Y / n, q - 1), S.Z * (l.Z < 0 ? -1 : 1) * Math.Pow(m.Z / n, q - 1));
    }
    /// The farthest surface point along `d`.
    public V3 Support(V3 d) {
        if (Kind == K.Blob) return blob(d);
        if (Kind == K.Limb) return B.Dot(d) + Rb >= C.Dot(d) + Ra ? B + d * Rb : C + d * Ra;
        // the part of a blob on one side of z = at: past the cut, the farthest point is on its edge
        V3 f = blob(d), l = R.T * (f - C); if ((l.Z - At) * Way >= 0) return f;
        V3 e = R.T * d; double k = Math.Pow(Math.Max(1 - Math.Pow(Math.Abs(At / S.Z), P), 0), 1 / P), mx = Math.Abs(e.X * S.X), my = Math.Abs(e.Y * S.Y), h = P / (P - 1);
        double n = Math.Max(Math.Pow(Math.Pow(mx, h) + Math.Pow(my, h), 1 / h), 1e-9);
        return C + R * new V3((e.X < 0 ? -1 : 1) * S.X * k * Math.Pow(mx / n, h - 1), (e.Y < 0 ? -1 : 1) * S.Y * k * Math.Pow(my / n, h - 1), At);
    }
}

/// An outline seen on the picture.
sealed class Shape {
    public Solid Solid; public V2[] Pts; public PointF[] F; public double X0 = 1e9, Y0 = 1e9, X1 = -1e9, Y1 = -1e9;
    public Shape(Solid s, V2[] p) {
        Solid = s; Pts = p; F = new PointF[p.Length];
        for (int i = 0; i < p.Length; i++) { V2 q = p[i]; F[i] = new PointF((float)q.X, (float)q.Y); X0 = Math.Min(X0, q.X); X1 = Math.Max(X1, q.X); Y0 = Math.Min(Y0, q.Y); Y1 = Math.Max(Y1, q.Y); }
    }
    public double MidX { get { return (X0 + X1) / 2; } }
    public double MidY { get { return (Y0 + Y1) / 2; } }
    public bool Box(V2 q, double more) { return q.X >= X0 - more && q.X < X1 + more && q.Y >= Y0 - more && q.Y < Y1 + more; }
    public bool Meets(Shape o) { return X0 < o.X1 && o.X0 < X1 && Y0 < o.Y1 && o.Y0 < Y1; }
    public bool Has(V2 q) {
        if (!Box(q, 0)) return false;
        int turns = 0;
        for (int i = 0; i < Pts.Length; i++) {
            V2 a = Pts[i], b = Pts[i + 1 == Pts.Length ? 0 : i + 1]; if ((a.Y <= q.Y) == (b.Y <= q.Y)) continue;
            double side = (b.X - a.X) * (q.Y - a.Y) - (q.X - a.X) * (b.Y - a.Y);
            if (b.Y > a.Y) { if (side > 0) turns++; } else if (side < 0) turns--;
        }
        return turns != 0;
    }
    /// Whether a point is this near to the outline.
    public bool Near(V2 q, double d) {
        if (!Box(q, d)) return false;
        for (int i = 0; i < Pts.Length; i++) {
            V2 a = Pts[i], e = Pts[i + 1 == Pts.Length ? 0 : i + 1] - a, v = q - a; double l = e.Dot(e), u = l < 1e-12 ? 0 : Sums.Clamp(v.Dot(e) / l, 0, 1);
            if ((v - e * u).Len <= d) return true;
        }
        return false;
    }
}

public sealed class BearRig : Sums {
    public const int PINK = 0xF5B0C4, CLOTH = 0xFFFDFD, LINE = 0x773133, CREAM = 0xFFFAEE, RED = 0xE2474B;
    public static readonly int[] Pastels = { 0xF4E4CB, 0xC3E2F3, 0xFCE0E9 };
    public static int Pair = 0;
    public const double Big = 1.15, EarOut = 1.0, Slim = 4.0;
    /// What it wears, unless a drawing asks for something else.
    public static bool Nappy = false;
    public bool? Wears;
    public double Elev = 22 * DEG; public bool HeadOnly = false; public int Detail = 60;

    double lineW = 2.7, S, C, fade = 1; V3 view; V2[] ring; Graphics g;

    V2 pt(V3 p) { return new V2(p.X, p.Y * C - p.Z * S); }
    double depth(V3 p) { return p.Z * C + p.Y * S; }
    Shape form(Solid s) { var p = new V2[ring.Length]; for (int i = 0; i < p.Length; i++) { V2 k = ring[i]; p[i] = pt(s.Support(new V3(k.X, k.Y * C, -k.Y * S))); } return new Shape(s, p); }

    /// How near the surface of a form is at a point of the picture, if it is there at all.
    double? top(Shape f, V2 q) {
        if (!f.Box(q, 0)) return null;
        Solid s = f.Solid;
        if (s.Kind == Solid.K.Blob) return front(s.C, s.R, s.S, s.P, q);
        if (s.Kind == Solid.K.Cut) {
            double? z = front(s.C, s.R, s.S, s.P, q); if (z == null) return null;
            V2 c0 = pt(s.C); double X = q.X - c0.X, Y = q.Y - c0.Y; M3 back = s.R.T; V3 o = back * new V3(X, Y * C, -Y * S), d = back * view; double t = z.Value - depth(s.C);
            if ((o.Z + d.Z * t - s.At) * s.Way >= 0) return z;
            if (Math.Abs(d.Z) <= 1e-6) return null;
            double u = (s.At - o.Z) / d.Z; V3 v = (o + d * u) / s.S;
            return u < t && Pow(Math.Abs(v.X), s.P) + Pow(Math.Abs(v.Y), s.P) + Pow(Math.Abs(v.Z), s.P) <= 1 ? depth(s.C) + u : (double?)null;
        }
        V2 A = pt(s.C), B = pt(s.B); double za = depth(s.C), zb = depth(s.B), lx = B.X - A.X, ly = B.Y - A.Y, l = Math.Sqrt(lx * lx + ly * ly), r = (s.Ra + s.Rb) / 2, dx = q.X - A.X, dy = q.Y - A.Y;
        if (l < 0.5) {
            double h1 = s.Ra * s.Ra - dx * dx - dy * dy, ex = q.X - B.X, ey = q.Y - B.Y, h3 = s.Rb * s.Rb - ex * ex - ey * ey; double? best = null;
            if (h1 >= 0) best = za + Math.Sqrt(h1);
            if (h3 >= 0) best = Math.Max(best ?? -1e18, zb + Math.Sqrt(h3));
            return best;
        }
        double along = (dx * lx + dy * ly) / l, off = (dx * ly - dy * lx) / l, h2 = r * r - off * off, m = (zb - za) / l;
        if (h2 < 0) return null;
        double at = Clamp(along + Math.Sqrt(h2) * m / Math.Sqrt(1 + m * m), 0, l), left = h2 - (at - along) * (at - along);
        return left < 0 ? (double?)null : za + m * at + Math.Sqrt(left);
    }

    double? front(V3 c, M3 R, V3 r, double p, V2 q) {
        V2 c0 = pt(c); double X = q.X - c0.X, Y = q.Y - c0.Y; M3 back = R.T;
        V3 o = back * new V3(X, Y * C, -Y * S) / r, d = back * view / r; double far = Math.Max(r.X, Math.Max(r.Y, r.Z)) * 1.25;
        if (p == 2) { double a = d.Dot(d), b = o.Dot(d), k = o.Dot(o) - 1, h = b * b - a * k; return h < 0 ? (double?)null : depth(c) + (Math.Sqrt(h) - b) / a; }
        // walks in from our side; the sum is convex, so each step lands short of the surface or on it
        double t = far;
        for (int n = 0; n < 9; n++) {
            V3 v = o + d * t; double f = -1, e = 0;
            for (int i = 0; i < 3; i++) { double x = Math.Abs(v[i]); if (x > 1e-9) { double w = p == 2.25 ? x * Math.Sqrt(Math.Sqrt(x)) : Pow(x, p - 1); f += w * x; e += p * w * (v[i] < 0 ? -1 : 1) * d[i]; } }
            if (f < 0.002) return depth(c) + t;
            if (e <= 1e-9) return null;
            t -= f / e; if (t < -far) return null;
        }
        return depth(c) + t;
    }

    // MARK: ink
    Color col(int h, double a) { return Color.FromArgb((int)Math.Round(255 * Clamp(a * fade, 0, 1)), h >> 16 & 255, h >> 8 & 255, h & 255); }
    void stroke(Shape f, double w, int c) { using (var p = new Pen(col(c, 1), (float)w) { LineJoin = LineJoin.Round }) g.DrawPolygon(p, f.F); }
    void fill(Shape f, int c) { using (var b = new SolidBrush(col(c, 1))) g.FillPolygon(b, f.F); }
    void line(IList<V2> p, double w, int c, double a) {
        if (p.Count < 2) return;
        using (var n = new Pen(col(c, a), (float)w) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLines(n, p.Select(q => new PointF((float)q.X, (float)q.Y)).ToArray());
    }
    void whole(Shape f, int c) { stroke(f, lineW * 2, LINE); fill(f, c); }
    void whole(List<Shape> f, int c) { foreach (var q in f) stroke(q, lineW * 2, LINE); foreach (var q in f) fill(q, c); }

    /// A part whose outline opens somewhere: `width` tells how much of the line there is at each point of the rim.
    void open(List<Shape> fs, int c, Func<V2, double> width) {
        if (fs.Count == 1) { if (!rimOf(fs[0], width, c)) whole(fs[0], c); return; }
        // two shapes that are one: neither has a line inside the other
        foreach (var f in fs) { var me = f; if (!rimOf(f, q => fs.Any(o => o != me && o.Has(q)) ? 0 : width(q), -1)) stroke(f, lineW * 2, LINE); }
        foreach (var f in fs) fill(f, c);
    }
    bool rimOf(Shape f, Func<V2, double> width, int c) {
        // evenly spaced points, so that the line thins out evenly too
        var p = new List<V2>(); const double step = 1.5;
        for (int i = 0; i < f.Pts.Length; i++) {
            V2 a = f.Pts[i], b = f.Pts[(i + 1) % f.Pts.Length]; double l = (b - a).Len; if (l < 0.05) continue;
            int m = Math.Max(1, (int)Math.Round(l / step)); for (int j = 0; j < m; j++) p.Add(Mix(a, b, (double)j / m));
        }
        int n = p.Count; if (n <= 8) return true;
        double area = 0; for (int i = 0; i < n; i++) { V2 a = p[i], b = p[(i + 1) % n]; area += a.X * b.Y - b.X * a.Y; }
        double way = area > 0 ? 1 : -1; var kind = p.Select(width).ToArray(); var shown = kind.Select(k => k > 0.5).ToArray();
        // where it opens, a stub too short to say anything is left out
        int gap = Array.IndexOf(shown, false);
        if (gap >= 0) {
            var run = new List<int>();
            for (int j = 1; j <= n; j++) {
                int i = (gap + j) % n; if (kind[i] == 0.75) { run.Add(i); continue; }
                if (run.Count > 0 && run.Count * step < 8 && (!shown[i] || !shown[(run[0] + n - 1) % n])) { int before = (run[0] + n - 1) % n; foreach (int k in run) shown[k] = false; shown[before] = false; shown[i] = false; }
                run.Clear();
            }
        }
        gap = Array.IndexOf(shown, false); if (gap < 0) return false;
        if (c >= 0) fill(f, c);
        // a line as wide as all the others, with round ends
        var path = new List<V2>();
        for (int j = 0; j <= n; j++) {
            int i = (gap + j) % n;
            if (j < n && shown[i]) { V2 a = p[(i + n - 2) % n], b = p[(i + 2) % n]; double l = Math.Max((b - a).Len, 1e-6); path.Add(p[i] + new V2((b.Y - a.Y) / l * way, (a.X - b.X) / l * way) * (lineW / 2)); }
            else { if (path.Count > 3) line(path, lineW, LINE, 1); path.Clear(); }
        }
        return true;
    }

    // MARK: what goes over what
    sealed class Order {
        public bool chestOver = true, bagOver = false, muzzleOver = true, tailOver = false, propsOver = true;
        public bool[] limbOver = { true, true, true, true }, raised = { false, false }, reach = { false, false }, earBehind = { false, false }, eye = { true, true };
        public int[] limbs = { 0, 1, 2, 3 };
        public string Key { get { return string.Concat(new[] { chestOver, bagOver, muzzleOver, tailOver, propsOver }.Concat(limbOver).Concat(raised).Concat(reach).Concat(earBehind).Concat(eye).Select(b => b ? '1' : '0')) + string.Join("", limbs); } }
    }
    sealed class Layer { public Order O; public double There; public string Key; }
    readonly List<Layer> layers = new List<Layer>(); double seenYaw = 0;
    sealed class LimbForm { public V3 root, end, tip; public double r0, r1; public List<Shape> forms; }
    sealed class Thing { public Shape form; public V3 at; public int color; public Action extra; }
    static bool over(double v, double slack, bool? was) { return was == null ? v > 0 : v > (was.Value ? -slack : slack); }

    /// One drawing and how much of it goes into the picture.
    public struct Sheet { public Action<Graphics> Draw; public double Weight; }

    /// Just draws it, for the things that do not move from one picture to the next.
    public void Draw(Graphics ctx, Pose pose) { layers.Clear(); foreach (var s in Build(pose)) s.Draw(ctx); }

    /// Around the current origin, which is the point on the floor under the bear. y goes up.
    public List<Sheet> Build(Pose pose) {
        Pose p = pose.Copy(); S = Sin(Elev); C = Cos(Elev); view = new V3(0, S, C); fade = 1;
        if (ring == null || ring.Length != Detail) ring = Enumerable.Range(0, Detail).Select(i => new V2(Cos(i * 2 * Math.PI / Detail), Sin(i * 2 * Math.PI / Detail))).ToArray();
        double K = HeadOnly ? 1 : Big; lineW = 2.7 * K;

        M3 R = RotY(p[Pose.YAW]) * RotX(p[Pose.PITCH]) * RotZ(p[Pose.ROLL]); double sq = p[Pose.SQUASH], lift = p[Pose.LIFT];
        M3 squash = Diag(1 / Math.Sqrt(sq), sq, 1 / Math.Sqrt(sq)); V3 piv = new V3(0, p[Pose.PIVOT], 0);
        Func<V3, V3> W = v => { V3 o0 = squash * (R * (v - piv) + piv); return new V3(o0.X, o0.Y + lift, o0.Z); };

        // trunk
        M3 bodyM = RotY(p[Pose.BYAW]) * RotX(p[Pose.BPITCH]) * RotZ(p[Pose.BROLL]), bM = R * bodyM;
        double slim = HeadOnly ? 0 : Slim * Smooth(0.48, 0.6, p[Pose.SHOULDER]);
        p.Add(Pose.BODY, bodyM * new V3(0, slim, 0) * -1); p[Pose.BODYR + 1] -= slim;
        V3 bodyAt = p.V(Pose.BODY), bodyR = p.V(Pose.BODYR), bc = W(bodyAt), swayT = p.V(Pose.SWAYT), tailAt = p.V(Pose.TAILAT);
        Func<V3, V3> B = v => W(bodyAt + bodyM * v);
        Shape body = form(Solid.Blob(bc, bM, bodyR, 2.25)), tail = form(Solid.Blob(B(new V3(p[Pose.TAIL] * 5, 0, 0) + tailAt * bodyR) + R * swayT, One, new V3(5.6, 5.6, 5.6), 2));

        // the nappy: a soft bag round the back of the trunk, low on the hips
        bool clothed = !HeadOnly && (Wears ?? Nappy); double facingBody = (R * new V3(0, 0, 1)).Dot(view), hang = Smooth(0.6, 0.48, p[Pose.SHOULDER]);
        V3 bag = new V3(bodyR.X * Mix(1.17, 1.24, hang), bodyR.Y * Mix(1.12, 1.24, hang), bodyR.Z * 1.13); double waist = bodyR.Z * Mix(-0.16, -0.1, hang);
        V3 bagC = B(new V3(0, 0, -bodyR.Z * 0.05)) + R * swayT * 0.45;
        Shape cloth = clothed ? form(Solid.Cut(bagC, bM, bag, 2.25, waist, -1)) : null, chest = clothed ? form(Solid.Cut(bc, bM, bodyR, 2.25, waist, 1)) : body;
        var white = new List<Shape>();
        if (clothed) {
            double z0 = waist - 3.4, k = Pow(Math.Max(1 - Pow(Math.Abs(z0 / bag.Z), 2.25), 0), 1 / 2.25); white.Add(cloth);
            white.Add(form(Solid.Blob(bagC + bM * new V3(0, 0, z0), bM, new V3(bag.X * k + 1.8, bag.Y * k + 1.8, 5.4), 2.4)));
            for (int i = 0; i < 2; i++) {
                double s = i == 0 ? 1 : -1; V3 hip = bagC + bM * new V3(Mix(12, 13, hang) * s, -bodyR.Y * Mix(0.42, 0.1, hang), -bodyR.Z * Mix(0.5, 0.66, hang));
                white.Add(form(Solid.Blob(Mix(hip, W(p.V(i == 0 ? Pose.BL : Pose.BR)), 0.22), bM, new V3(14.5, 13.5, 13), 2)));
            }
        }

        // head
        V3 hc = W(p.V(Pose.HEAD) + new V3(0, 29 * (K - 1), 0)); double yaw = p[Pose.YAW], turned = -0.45 * Sin(2 * yaw) * Math.Max(0, Cos(p[Pose.PITCH]));
        M3 hM = RotX(-Elev * 0.62) * R * RotY(p[Pose.HYAW] * (1 - 0.7 * Math.Abs(Sin(2 * yaw))) + turned) * RotX(p[Pose.HPITCH]) * RotZ(p[Pose.HROLL]);
        V3 hr = new V3(41.2, 31.6, 34) * K; const double hp = 2.25;
        Func<V3, V3> H = v => hc + hM * (v * K);
        Shape head = form(Solid.Blob(hc, hM, hr, hp)); V3 fwd = hM * new V3(0, 0, 1); double facing = fwd.Dot(view);
        // from behind at three quarters the head would swallow the near ear: it always shows as much of it as from straight behind
        Func<V3, double, V3> show = (c, side) => {
            double w = Smooth(0.05, -0.3, facing) * (1 - Smooth(0.74, 0.95, (hM * new V3(side, 0, 0)).Dot(view))); if (w <= 0) return c;
            V2 o1 = new V2(head.MidX, head.MidY), q = pt(c); double dx = q.X - o1.X, dy = q.Y - o1.Y, l = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1e-6), edge = 0;
            for (int i = 0; i < head.Pts.Length; i++) {
                V2 a = head.Pts[i], b = head.Pts[(i + 1) % head.Pts.Length]; double ax = a.X - o1.X, ay = a.Y - o1.Y, ex = b.X - a.X, ey = b.Y - a.Y, d = dx * ey - dy * ex;
                if (Math.Abs(d) > 1e-9) { double u = (ax * ey - ay * ex) / d, v = (ax * dy - ay * dx) / d; if (u > 0 && v >= 0 && v <= 1) edge = Math.Max(edge, u * l); }
            }
            double more = Math.Max(0, edge + EarOut * K - l) * w; return c + new V3(dx / l * more, dy / l * more * C, -dy / l * more * S);
        };
        var ears = new Shape[2]; var earAt = new V3[2];
        for (int i = 0; i < 2; i++) {
            double side = i == 0 ? 1 : -1, e = p[i == 0 ? Pose.EARL : Pose.EARR], toUs = (hM * new V3(side, 0, 0)).Dot(view), apart = 10 * Smooth(0.6, 0.95, -toUs), upw = Smooth(0.6, 0.95, toUs);
            V3 c = show(H(new V3((30.5 + e * 3) * side, 27 + 4 * upw - Math.Abs(e) * 5, -13 - 3 * upw + apart)) + R * p.V(i == 0 ? Pose.SWAYL : Pose.SWAYR), side);
            earAt[i] = c; ears[i] = form(Solid.Blob(c, hM, new V3(11.2, 11.2 * (1 - Math.Abs(e) * 0.12), 11) * K, 2));
        }
        double snub = -7.5 * Sin(2 * Math.Atan2(fwd.X, Math.Max(facing, 0)));
        Shape muzzle = form(Solid.Blob(H(new V3(snub, -11, 35.5)), hM, new V3(16.2, 10.6, 10.8) * K, 2.25)), nose = form(Solid.Blob(H(new V3(snub, -5.2, 44.8)), hM, new V3(3.7, 2.1, 2.2) * K, 2));

        // limbs. A cub's arms are short: whatever a gesture asks for, they never stretch.
        var limbs = new LimbForm[4]; double pawR = p[Pose.PAWR], footR = p[Pose.FOOTR];
        for (int i = 0; i < 2; i++) {
            V3 sh = B(new V3(i == 0 ? 15 : -15, slim - 3, bodyR.Z * p[Pose.SHOULDER])), far = W(p.V(i == 0 ? Pose.FL : Pose.FR)) - sh; double l = far.Len;
            V3 f = sh + far * (l > Moves.Arm - 3 ? (Moves.Arm - 3 * Exp(-(l - Moves.Arm + 3) / 3)) / l : 1);
            limbs[i] = new LimbForm { root = sh, end = f, tip = f, r0 = Math.Min(8.6, pawR), r1 = pawR, forms = new List<Shape> { form(Solid.Limb(sh, Math.Min(8.6, pawR), f, pawR)) } };
        }
        for (int i = 2; i < 4; i++) {
            V3 foot = p.V(i == 2 ? Pose.BL : Pose.BR), hip = B(new V3(i == 2 ? 11.5 : -11.5, slim - 4, -bodyR.Z * 0.34)), f = W(foot), t = W(foot + p.V(i == 2 ? Pose.TOEL : Pose.TOER)), start = clothed ? Mix(hip, f, 0.45) : hip; double r = clothed ? footR - 0.15 : 9.8;
            limbs[i] = new LimbForm { root = start, end = f, tip = t, r0 = r, r1 = footR, forms = new List<Shape> { form(Solid.Limb(start, r, f, footR - 0.15)), form(Solid.Limb(f, footR, t, footR * 0.94)) } };
        }
        Func<int, V2, double?> near = (i, q) => { double? best = null; foreach (var f in limbs[i].forms) { double? z = top(f, q); if (z != null && (best == null || z > best)) best = z; } return best; };
        Func<V2, double?> trunkAt = q => { double? a = top(body, q), b = cloth == null ? null : top(cloth, q); return a == null ? b : b == null ? a : Math.Max(a.Value, b.Value); };

        // things
        var things = new List<Thing>();
        if (!HeadOnly && p[Pose.BLOCKS] > 0.02) {
            Action<V3, double, double, int> box = (c, turn, by, color) => {
                M3 m = R * RotY(by) * RotX(turn); V3 w = W(c), size = Moves.Cube;
                things.Add(new Thing { form = form(Solid.Blob(w, m, size, 9)), at = w, color = color, extra = () => {
                    // the three edges that meet at the corner nearest to us
                    Func<V3, double> sg = a => (m * a).Dot(view) < 0 ? -1 : 1; V3 n = new V3(sg(new V3(1, 0, 0)), sg(new V3(0, 1, 0)), sg(new V3(0, 0, 1)));
                    Func<V3, V2> v = q => pt(w + m * (q * size * 0.93));
                    foreach (V3 q in new[] { new V3(-n.X, n.Y, n.Z), new V3(n.X, -n.Y, n.Z), new V3(n.X, n.Y, -n.Z) }) line(new[] { v(n), v(q) }, 1.5, LINE, 1);
                } });
            };
            box(Moves.Base, 0, 0.12, Pastels[(Pair + 1) % 3]); box(p.V(Pose.BLOCK0), p[Pose.TUMBLE0], -0.1, Pastels[Pair % 3]);
            things = things.OrderBy(t => depth(t.at)).ToList();
        }

        // What is over what. Each choice has to change clearly before it is taken back, so nothing flickers.
        Order last = layers.Count > 0 ? layers[layers.Count - 1].O : null, o = new Order(); double room = 0;
        Func<Func<Order, bool>, bool?> was = f => last == null ? (bool?)null : f(last);
        // the head is always over the body, or it looks hunchbacked; but from behind the nappy, nearer to us, is over the head
        o.bagOver = clothed && over(depth(bc) - depth(hc) - 16 * Smooth(-0.5, -0.1, facing) - 2, 4, was(x => x.bagOver));
        o.chestOver = over((bM * new V3(0, 0, 1)).Dot(view) + 0.2, 0.06, was(x => x.chestOver));
        o.muzzleOver = over(facing - 0.3, 0.04, was(x => x.muzzleOver));
        double tailV = (bM * tailAt.Unit).Dot(view) + 0.1; o.tailOver = over(tailV, 0.05, was(x => x.tailOver));
        for (int i = 0; i < 2; i++) { int j = i; o.earBehind[i] = over(0.72 - (hM * new V3(i == 0 ? 1 : -1, 0, 0)).Dot(view), 0.04, was(x => x.earBehind[j])); }
        {
            // both eyes are always there until it is seen right from the side
            double to = fwd.X < 0 ? -1 : 1, y = pt(H(new V3(0, -6.3, 30))).Y; int i = to < 0 ? 1 : 0;
            o.eye[i] = over(0.7 - Math.Abs(fwd.X), 0.03, was(x => x.eye[i])); room = rim(head, y, to) - (muzzle.MidX * to + (muzzle.X1 - muzzle.X0) / 2) - lineW;
        }
        bool tucked = p[Pose.SHOULDER] < 0.585 || facingBody < -0.12;
        for (int i = 0; i < 4 && !HeadOnly; i++) {
            LimbForm l = limbs[i]; double sum = 0, n = 0; int j = i;
            foreach (double u in new[] { 0.4, 0.6, 0.8, 1 }) { V2 q = pt(Mix(l.root, l.end, u)); double? a = near(i, q), b = trunkAt(q); if (a == null || b == null) continue; sum += Clamp(a.Value - b.Value, -14, 14); n++; }
            if (clothed && i > 1) {
                // dressed, only the foot may come before the cloth
                sum = 0; n = 0;
                foreach (double u in new[] { 0, 0.5, 1.0 }) { V2 q = pt(Mix(l.end, l.tip, u)); double? a = near(i, q), b = trunkAt(q); if (a == null || b == null) continue; sum += a.Value - b.Value - 9 - 1.5 * slim; n++; }
                if (n == 0) { n = 1; sum = -5; }
                if (facingBody < 0 && p[(i == 2 ? Pose.TOEL : Pose.TOER) + 2] < 0) { n = 1; sum = -14; }
            }
            double v = (n > 0 ? sum / n : Clamp(depth(Mix(l.root, l.end, 0.5)) - depth(bc), -14, 14)) + (i < 2 ? 8 * facingBody : 0);
            o.limbOver[i] = over(v, 2.5, was(x => x.limbOver[j])) && !(i < 2 && tucked);
        }
        Func<int, double> reach = i => depth(i < 2 ? limbs[i].end : Mix(limbs[i].end, limbs[i].tip, 0.5));
        o.limbs = last != null ? (int[])last.limbs.Clone() : new[] { 0, 1, 2, 3 }.OrderBy(reach).ToArray();
        for (int n = 0; n < 3; n++) for (int k = 0; k < 3; k++) {
            int a = o.limbs[k], b = o.limbs[k + 1];
            if (reach(a) > reach(b) + 4 && limbs[a].forms.Any(x => limbs[b].forms.Any(x.Meets))) { o.limbs[k] = b; o.limbs[k + 1] = a; }
        }
        for (int i = 0; i < 2; i++) {
            int j = i; V3 f = limbs[i].end; V2 q = pt(f);
            o.raised[i] = over(depth(f) - Math.Max(top(head, q) ?? depth(hc) + 26, top(muzzle, q) ?? -1e9) - 3.5, 1.5, was(x => x.raised[j])) && !tucked;
            var hit = things.Where(t => t.form.Box(q, 6)).Select(t => depth(t.at)).ToList(); o.reach[i] = hit.Count > 0 && over(depth(f) - hit.Max(), 1.5, was(x => x.reach[j]));
        }
        if (things.Count > 0) o.propsOver = over(depth(things[0].at) - depth(bc), 4, was(x => x.propsOver));

        // MARK: the parts
        var none = new List<Shape>();
        Action<Order, int, double, List<Shape>, List<Shape>> limb = (od, i, u, skin, laid) => {
            LimbForm l = limbs[i]; V2 a = pt(Mix(l.root, l.end, u)), e = pt(l.end), t = pt(l.tip); var path = u > 0 ? new List<Shape> { form(Solid.Limb(Mix(l.root, l.end, u), Mix(l.r0, l.r1, u), l.end, l.r1)) } : l.forms;
            V2 far = (t - a).Len > (e - a).Len ? t : e; double lng = (far - a).Len, k = Smooth(0.35 * l.r1, 1.2 * l.r1, lng), cr = p[Pose.CRAYON];
            if (i == 1 && cr > 0.01) { V3 q = l.end, c1 = q + R * Moves.Tip, c2 = q + (R * new V3(-9, 9, 4)) * cr; whole(form(Solid.Limb(c2, 4 * cr, c1, 0.6 + 2 * cr)), RED); }
            if (skin.Count == 0 || k == 0) { whole(path, PINK); return; }
            double dx = (far.X - a.X) / Math.Max(lng, 1e-6), dy = (far.Y - a.Y) / Math.Max(lng, 1e-6), r = l.r0;
            // the thigh leaves out its line where an arm draws one right beside it
            var arms = i > 1 ? od.limbs.Where(x => x < 2 && od.limbOver[x]).SelectMany(x => limbs[x].forms).ToList() : none;
            open(path, PINK, q => {
                if (!skin.Any(x => x.Has(q)) || laid.Any(x => x.Has(q))) return 1;
                double s = (q.X - a.X) * dx + (q.Y - a.Y) * dy;
                return s < Mix(-r - 1, i > 1 ? lng - 0.2 * l.r1 : 0.35 * r, k) || arms.Any(x => x.Near(q, lineW * 2)) ? 0 : 0.75;
            });
        };
        // from where along an arm it comes out before the head
        Func<int, double?> comesOut = i => {
            Func<double, bool> free = u => { V2 q = pt(Mix(limbs[i].root, limbs[i].end, u)); double? h = top(head, q); return h == null || (near(i, q) ?? -1e9) > h.Value; };
            if (!free(1)) return null;
            double a = 1; while (a > 0.01 && free(a - 0.1)) a -= 0.1;
            if (a <= 0.01) return 0;
            double b = a - 0.1; for (int n = 0; n < 4; n++) { double m = (a + b) / 2; if (free(m)) a = m; else b = m; }
            return a;
        };
        Action<Order> face = od => {
            bool muzzleOver = od.muzzleOver ? facing > 0.1 : facing > 0.55;
            Action snout = () => { whole(muzzle, CREAM); fill(nose, LINE); stroke(nose, 0.6, LINE); };
            if (!muzzleOver) { if (facing > -0.25) snout(); else { fill(nose, LINE); whole(muzzle, CREAM); } }
            for (int i = 0; i < 2; i++) if (od.earBehind[i]) { whole(ears[i], PINK); fold(earAt[i], hM, i == 0 ? 1 : -1, K); }
            whole(head, PINK);
            for (int i = 0; i < 2; i++) if (!od.earBehind[i]) {
                V2 m = pt(earAt[i]), z = pt(H(new V3(0, 8, 0))), up = (m - z) / Math.Max((m - z).Len, 1e-6);
                open(new List<Shape> { ears[i] }, PINK, q => { if (!head.Has(q)) return 1; double d = head.Pts.Min(x => (x - q).Len), r = Math.Max((q - m).Len, 1e-6), a = (q - m).Dot(up) / r; return d < 3 * K || a > -0.35 ? 1 : 0; });
            }
            eyes(p[Pose.OPEN], hc, hM, hr, hp, head, od.eye, room, K);
            if (muzzleOver) snout();
        };
        Func<Order, bool> tailUp = od => od.tailOver ? tailV > -0.25 : tailV > 0.25;
        Action<Order> trunk = od => {
            if (!tailUp(od)) whole(tail, PINK);
            foreach (int i in od.limbs) if (!od.limbOver[i] || clothed && i > 1 || i < 2 && tucked) limb(od, i, i < 2 ? 0.97 * Smooth(0.6, 0.48, p[Pose.SHOULDER]) : 0, none, none);   // hanging, only the paws peep out
        };
        Action<int, Order, List<Shape>> lay = (i, od, laid) => {
            if (clothed && i > 1) { whole(limbs[i].forms[1], PINK); laid.Add(limbs[i].forms[1]); }
            else { limb(od, i, clothed ? 0.12 : 0, clothed ? (od.chestOver ? new List<Shape> { chest } : none) : new List<Shape> { body }, laid); laid.AddRange(limbs[i].forms); }
        };
        Action<Order> clothes = od => {
            bool front = od.chestOver && !od.bagOver;
            if (clothed) { if (!front && !od.bagOver) whole(chest, PINK); whole(white, CLOTH); if (front) whole(chest, PINK); }
            if (tailUp(od)) whole(tail, PINK);
        };
        Action<Order> torso = od => {
            whole(body, PINK); if (!od.bagOver) clothes(od);
            var laid = new List<Shape>();
            foreach (int i in od.limbs) if (od.limbOver[i] && !(i < 2 && tucked) && !(od.bagOver && i > 1)) lay(i, od, laid);
        };
        Action props = () => { fade = Clamp(p[Pose.BLOCKS], 0, 1); if (fade > 0.99) fade = 1; foreach (var t in things) { whole(t.form, t.color); t.extra(); } fade = 1; };
        Action<Order> figure = od => {
            // what it draws lies on the floor, under everything
            if (p[Pose.CRAYON] > 0.01 && p[Pose.SCRIBBLE] > 0.004) line(Moves.Trail(p[Pose.SCRIBBLE]).Select(v => pt(W(v))).ToList(), 2, RED, p[Pose.CRAYON]);
            if (HeadOnly) { face(od); return; }
            if (things.Count > 0 && !od.propsOver) props();
            trunk(od); torso(od); face(od);
            if (od.bagOver) { clothes(od); var laid = new List<Shape>(); foreach (int i in od.limbs) if (i > 1 && od.limbOver[i]) lay(i, od, laid); }
            Action<int> arm = i => { double? u = comesOut(i); if (u != null) limb(od, i, u.Value, u > 0 ? new List<Shape> { body, head } : new List<Shape> { body }, none); };
            foreach (int i in od.limbs) if (i < 2 && od.raised[i] && !tucked) arm(i);
            if (things.Count > 0 && od.propsOver) {
                props();
                foreach (int i in od.limbs) if (i < 2 && od.reach[i]) {
                    if (od.raised[i]) { arm(i); continue; }
                    // over the things, but still under the chin
                    var state = g.Save();
                    foreach (var f in od.muzzleOver ? new[] { head, muzzle } : new[] { head }) using (var a = new GraphicsPath()) using (var b = new GraphicsPath()) using (var pen = new Pen(Color.Black, (float)(lineW * 2)) { LineJoin = LineJoin.Round }) { a.AddPolygon(f.F); b.AddPolygon(f.F); b.Widen(pen); b.FillMode = FillMode.Winding; g.SetClip(a, CombineMode.Exclude); g.SetClip(b, CombineMode.Exclude); }
                    limb(od, i, clothed ? 0.12 : 0, clothed ? (od.chestOver ? new List<Shape> { chest } : none) : new List<Shape> { body }, none); g.Restore(state);
                }
            }
        };

        // a change of order is spread over a few pictures; turning fast, the turn itself hides it
        double pace = Math.Abs(Wrap(yaw - seenYaw)) > 0.05 ? 1 : 1.0 / 3; seenYaw = yaw;
        foreach (var l in layers) l.There = Math.Min(1, l.There + pace);
        string key = o.Key; if (last == null || layers[layers.Count - 1].Key != key) layers.Add(new Layer { O = o, There = last == null ? 1 : pace, Key = key });
        int full = layers.FindLastIndex(l => l.There >= 0.999); if (full > 0) layers.RemoveRange(0, full);
        if (layers.Count > 4) layers.RemoveAt(1);
        var result = new List<Sheet>(); double left = 1;
        for (int i = layers.Count - 1; i >= 0; i--) { double w = i == 0 ? left : left * layers[i].There; left -= w; var od = layers[i].O; result.Add(new Sheet { Weight = w, Draw = ctx => { g = ctx; g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.Half; figure(od); } }); }
        return result;
    }

    /// The fold inside the ear, lying on the ear itself so that it turns with it.
    void fold(V3 c, M3 m, double side, double K) {
        V3 n = new V3(side * 0.34, 0.26, 0.9).Unit; double vis = Smooth(0.25, 0.55, (m * n).Dot(view)); if (vis <= 0.7) return;
        V3 u = new V3(-side * 0.75, -0.65, 0.35).Unit, v = u.Cross(n) * side; var p = new List<V2>();
        for (int i = 0; i <= 10; i++) { double t = 0.5 + (i / 10.0 - 0.5) * vis, a = -3.6 + 8.8 * t, b = 3.4 * (1 - Pow(2 * t - 1, 2)) - 0.6; p.Add(pt(c + m * ((n * 9 + u * a + v * b).Unit * 10.4 * K))); }
        line(p, lineW * 0.95, LINE, 1);
    }

    /// A point of a solid's front, seen from its own axis, and how much its normal looks at us.
    V3 surface(double x, double y, V3 c, M3 m, V3 r, double p, out double n) {
        double a = Pow(Math.Abs(x / r.X), p), b = Pow(Math.Abs(y / r.Y), p), z = Pow(Math.Max(1 - a - b, 0.0001), 1 / p);
        n = (m * new V3((x < 0 ? -1 : 1) * Pow(Math.Abs(x / r.X), p - 1) / r.X, (y < 0 ? -1 : 1) * Pow(Math.Abs(y / r.Y), p - 1) / r.Y, Pow(z, p - 1) / r.Z).Unit).Dot(view);
        return c + m * new V3(x, y, z * r.Z);
    }

    /// How far a form gets to one side at some height, its line left out.
    double rim(Shape f, double y, double to) {
        Func<double, double> at = h => {
            double best = -1e9;
            for (int i = 0; i < f.Pts.Length; i++) { V2 a = f.Pts[i], b = f.Pts[(i + 1) % f.Pts.Length]; if ((a.Y <= h) != (b.Y <= h)) best = Math.Max(best, (a.X + (b.X - a.X) * (h - a.Y) / (b.Y - a.Y)) * to); }
            return best > -1e8 ? best : f.MidX * to;
        };
        return Math.Min(at(y - 6), at(y + 6));
    }

    /// Flat ovals fixed to the head: they only move when it does.
    void eyes(double lid, V3 c, M3 m, V3 r, double pw, Shape head, bool[] shows, double room, double K) {
        V3 f = m * new V3(0, 0, 1); double facing = f.Dot(view), side2 = f.X * f.X, toRight = f.X;
        V2 up = pt(c + m * new V3(0, 1, 0)) - pt(c); double ul = up.Len; up = ul > 0.2 ? up / ul : new V2(0, 1); V2 right = new V2(up.Y, -up.X);
        for (int k = 0; k < 2; k++) {
            // seen from the side, the near eye sits farther back and the far one comes in
            double side = k == 0 ? 1 : -1; bool near = side * toRight < 0; double x0 = (28.8 + (near ? 4.2 + 4 * side2 : -4.5) * side2) * side * K, n, most = 4.5 * K; V3 q = surface(x0, -6.3 * K, c, m, r, pw, out n);
            if (!near) {
                // the far one is always whole: as wide as the gap between the muzzle and the edge lets it be
                if (!shows[k]) continue;
                double to = toRight < 0 ? -1 : 1, edge = rim(head, pt(q).Y, to), far = Smooth(0.02, 0.24, Math.Abs(toRight)); most = Mix(4.5 * K, Clamp((room - 2) / 2, 2.7 * K, 4.5 * K), far); double wide = most, skip;
                Func<double, bool> fits = x => edge - pt(surface(x, -6.3 * K, c, m, r, pw, out skip)).X * to > wide + 1.6;
                if (!fits(x0)) { double bad = x0, good = x0 - 20 * side * K; for (int i = 0; i < 12; i++) { double h = (bad + good) / 2; if (fits(h)) good = h; else bad = h; } x0 = Mix(x0, good, far); q = surface(x0, -6.3 * K, c, m, r, pw, out n); }
            }
            V2 e = pt(q);
            if (lid <= 0.22) {
                double seen = Smooth(0.16, 0.36, n) * Smooth(-0.4, -0.15, facing); if (seen <= 0.01) continue;
                double w = Math.Min(Clamp(n * 1.3 - 0.06, 0.3, 1), near ? 1 : most / 4.2 / K);
                line(new[] { e - right * (4.2 * K * w), e + right * (4.2 * K * w) }, 3.2 * K, LINE, seen);
            } else {
                double seen = Smooth(-0.02, 0.2, n) * Smooth(-0.4, -0.15, facing); if (seen <= 0.12) continue;
                double w = (0.6 + 0.4 * Clamp(n, 0, 1)) * seen, h = 8.6 * K * Clamp(lid, 0, 1.15) * Smooth(0.05, 0.55, seen); var pts = new PointF[48];
                for (int i = 0; i < 48; i++) { double a = i / 48.0 * 2 * Math.PI, u = Cos(a), v = Sin(a), x = (u < 0 ? -1 : 1) * Pow(Math.Abs(u), 0.72) * Math.Min(4.5 * K * w, most), y = (v < 0 ? -1 : 1) * Pow(Math.Abs(v), 0.72) * h; V2 t = e + right * x + up * y; pts[i] = new PointF((float)t.X, (float)t.Y); }
                using (var b = new SolidBrush(col(LINE, 1))) {
                    if (pts.All(t => head.Has(new V2(t.X, t.Y)))) g.FillPolygon(b, pts);
                    else using (var clip = new GraphicsPath()) { clip.AddPolygon(head.F); var state = g.Save(); g.SetClip(clip, CombineMode.Intersect); g.FillPolygon(b, pts); g.Restore(state); }
                }
            }
        }
    }

    /// The head alone, for the icon and the button that leaves only the bear.
    public static void Face(Graphics g, RectangleF r) {
        var rig = new BearRig { Elev = 0, HeadOnly = true }; var p = new Pose(); p[Pose.HPITCH] = 0; var state = g.Save(); float k = r.Width / 98f;
        g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2); g.ScaleTransform(k, -k); g.TranslateTransform(0, -67); rig.Draw(g, p); g.Restore(state);
    }
}

/// Ears and tail are soft: they trail behind whatever they hang from and settle with a small bounce.
public sealed class Flow : Sums {
    sealed class Spring { public V3 x, v; public void Step(V3 to, double w, double z, double dt) { V3 pull = (to - x) * (w * w), drag = v * (2 * z * w); v += (pull - drag) * dt; x += v * dt; } }
    readonly Spring l = new Spring(), r = new Spring(), t = new Spring(), own = new Spring(); bool begun = false, seen = false; V3 head, trunk, hv, tv;
    static V3 lag(V3 v, double most) { v = v * new V3(1, 3.2, 1); return v * (-most / (v.Len + 330)); }
    /// `going` is the bear's own speed over the floor seen from itself (z forward), `turning` its yaw rate.
    public void Step(Pose p, V3 going, double turning, double dt) {
        dt = Clamp(dt, 1e-4, 0.08); double k = 1 - Exp(-dt / 0.03);
        if (seen) { hv += ((p.V(Pose.HEAD) - head) / dt - hv) * k; tv += ((p.V(Pose.BODY) - trunk) / dt - tv) * k; }
        seen = true; head = p.V(Pose.HEAD); trunk = p.V(Pose.BODY);
        Func<V3, V3> at = o => going + new V3(turning * o.Z, 0, -turning * o.X);
        V3 a = lag(hv + at(new V3(30, 0, 14)), 7), b = lag(hv + at(new V3(-30, 0, 14)), 7), c = lag(tv + at(new V3(0, 0, -36)), 6), e = new V3(p[Pose.EARL], p[Pose.EARR], p[Pose.TAIL]);
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.006)); double h = dt / n; if (!begun) { begun = true; own.x = e; }
        for (int i = 0; i < n; i++) { l.Step(a, 15, 0.34, h); r.Step(b, 14.3, 0.34, h); t.Step(c, 17, 0.3, h); own.Step(e, 24, 0.42, h); }
        p.Add(Pose.SWAYL, l.x); p.Add(Pose.SWAYR, r.x); p.Add(Pose.SWAYT, t.x); p[Pose.EARL] = own.x.X; p[Pose.EARR] = own.x.Y; p[Pose.TAIL] = own.x.Z;
    }
}
