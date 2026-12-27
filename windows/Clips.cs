// The twelve animations. A port of Sources/Clips.swift.
using System;
using System.Collections.Generic;
using System.Linq;

public enum Clip { Idle, Walk, Run, Sit, Loading, PawLeft, PawRight, PawBoth, Tumble, Draw, Hang, Carry }

public static class Clips {
    static readonly double[] lasts = { 4, 0.72, 0.44, 4, 9, 0.5, 0.5, 0.62, 3, 7, 2.4, 0.76 };
    public static double Duration(Clip c) { return lasts[(int)c]; }
    public static bool Loops(Clip c) { return c == Clip.Idle || c == Clip.Walk || c == Clip.Run || c == Clip.Sit || c == Clip.Loading || c == Clip.Hang || c == Clip.Carry; }
    /// Things it does by itself while nobody moves the mouse.
    public static bool Pastime(Clip c) { return c == Clip.Draw; }
    public static bool Paws(Clip c) { return c == Clip.PawLeft || c == Clip.PawRight || c == Clip.PawBoth; }
    /// Which way it has to face, if it matters.
    public static double? Face(Clip c) { return c == Clip.Loading ? 40 * Sums.DEG : c == Clip.Tumble ? 52 * Sums.DEG : c == Clip.Draw ? -54 * Sums.DEG : (double?)null; }
    /// Floor distance covered by one cycle.
    public static double Stride(Clip c) { return c == Clip.Run ? 61 : 46; }
    public static Pose At(Clip c, double t) {
        switch (c) {
            case Clip.Idle: return Moves.Idle(t);
            case Clip.Walk: return Moves.Walk(t);
            case Clip.Run: return Moves.Run(t);
            case Clip.Sit: return Moves.Sit(t);
            case Clip.Loading: return Moves.Loading(t);
            case Clip.PawLeft: return Moves.Paw(t, 1);
            case Clip.PawRight: return Moves.Paw(t, -1);
            case Clip.PawBoth: return Moves.PawBoth(t);
            case Clip.Tumble: return Moves.Tumble(t);
            case Clip.Draw: return Moves.Draw(t);
            case Clip.Hang: return Moves.Hang(t);
            default: return Moves.Carry(t, 1);
        }
    }
}

public sealed class Moves : Sums {
    /// Distance from the middle of the bear to the spot its paws hit; the longest an arm gets; when a swipe lands.
    public const double Reach = 47, Arm = 36, HitAt = 0.42, Push = 38, HoldY = 127;
    public static readonly V3 Base = new V3(3, 6.8, 37), Cube = new V3(6.8, 6.8, 6.8), Tip = new V3(-8, -9.5, 9);

    static double sn(double x) { return Math.Sin(x * 2 * Math.PI); }
    static double bump(double t, double at, double w) { double x = Math.Abs(t - at) / w; return x < 1 ? (1 + Math.Cos(x * Math.PI)) / 2 : 0; }
    static double ease(double a, double b, double x) { double t = Clamp((x - a) / (b - a), 0, 1); return t * t * t * (t * (6 * t - 15) + 10); }
    static Pose with(Pose p, Action<Pose> f) { Pose q = p.Copy(); f(q); return q; }
    static Pose make(Action<Pose> f) { return with(new Pose(), f); }
    struct Key { public double T; public Pose P; }
    static Key key(double t, Pose p) { return new Key { T = t, P = p }; }
    static Pose keys(double t, params Key[] k) {
        int i = Array.FindLastIndex(k, x => x.T <= t); if (i < 0) return k[0].P; if (i == k.Length - 1) return k[i].P.Copy();
        return Pose.Lerp(k[i].P, k[i + 1].P, Smooth(k[i].T, k[i + 1].T, t));
    }

    public static Pose Idle(double t) {
        var p = new Pose();
        p[Pose.BODY + 1] += 0.6 * sn(t * 2); p[Pose.BODYR + 1] += 0.4 * sn(t * 2);
        p[Pose.HEAD + 1] += 1.0 * sn(t * 2 - 0.12); p[Pose.HROLL] = 2.2 * DEG * sn(t); p[Pose.HYAW] = 3 * DEG * sn(t + 0.2);
        p[Pose.TAIL] = 0.7 * sn(t * 4) * bump(t, 0.35, 0.3); p[Pose.EARL] = bump(t, 0.3, 0.035) + bump(t, 0.38, 0.035); p[Pose.EARR] = -bump(t, 0.8, 0.04);
        p[Pose.OPEN] = 1 - bump(t, 0.62, 0.03) - bump(t, 0.7, 0.03); return p;
    }

    /// X is how far forward the paw is, Y how high.
    static V2 step(double ph, double mid, double amp, double lift, double stance) {
        double q = ph - Math.Floor(ph); if (q < stance) return new V2(mid + amp * (1 - 2 * q / stance), 0);
        double s = (q - stance) / (1 - stance); return new V2(mid - amp * Math.Cos(s * Math.PI), lift * Math.Sin(s * Math.PI));
    }

    public static Pose Walk(double t) {
        var p = new Pose(); V2 a = step(t, 22, 13, 9, 0.58), b = step(t + 0.5, 22, 13, 9, 0.58), c = step(t + 0.55, -20, 12, 6, 0.58), d = step(t + 0.05, -20, 12, 6, 0.58);
        p.Set(Pose.FL, 18, 9 + a.Y, a.X); p.Set(Pose.FR, -18, 9 + b.Y, b.X); p.Set(Pose.BL, 14, 9.5 + c.Y, c.X); p.Set(Pose.BR, -14, 9.5 + d.Y, d.X);
        p.Set(Pose.TOEL, 1, 3 + c.Y * 0.5, -10); p.Set(Pose.TOER, -1, 3 + d.Y * 0.5, -10);
        p[Pose.BODY + 1] += 1.5 * sn(t * 2 + 0.1); p[Pose.BROLL] = 5 * DEG * sn(t + 0.05); p[Pose.BYAW] = 5 * DEG * sn(t); p[Pose.BODY] = 1.5 * sn(t + 0.3);
        p[Pose.HEAD + 1] += 1.8 * sn(t * 2 - 0.05); p[Pose.HROLL] = 5 * DEG * sn(t + 0.18); p[Pose.HEAD] = 2 * sn(t + 0.25);
        p[Pose.TAIL] = sn(t); p[Pose.EARL] = 0.25 * sn(t * 2); p[Pose.EARR] = 0.25 * sn(t * 2); return p;
    }

    public static Pose Run(double t) {
        var p = new Pose(); V2 a = step(t, 28, 17, 17, 0.56), b = step(t + 0.5, 28, 17, 17, 0.56), c = step(t + 0.55, -13, 15, 10, 0.56), d = step(t + 0.05, -13, 15, 10, 0.56);
        p.Set(Pose.FL, 18, 9 + a.Y, a.X); p.Set(Pose.FR, -18, 9 + b.Y, b.X); p.Set(Pose.BL, 14, 9.5 + c.Y, c.X); p.Set(Pose.BR, -14, 9.5 + d.Y, d.X);
        p.Set(Pose.TOEL, 1, 3 + c.Y * 0.4, -9); p.Set(Pose.TOER, -1, 3 + d.Y * 0.4, -9);
        p[Pose.LIFT] = 1.5 + 1.5 * sn(t * 2 + 0.1); p[Pose.BODY + 2] += 3; p[Pose.BPITCH] = 7 * DEG; p[Pose.BROLL] = 5 * DEG * sn(t + 0.05); p[Pose.BYAW] = 6 * DEG * sn(t); p[Pose.BODY] = 1.5 * sn(t + 0.3);
        p.Set(Pose.HEAD, 1.5 * sn(t + 0.25), 60 + 1.8 * sn(t * 2 - 0.05), 34); p[Pose.HPITCH] = 9 * DEG; p[Pose.HROLL] = 4 * DEG * sn(t + 0.18);
        p[Pose.EARL] = 0.6 + 0.2 * sn(t * 2); p[Pose.EARR] = -0.6 - 0.2 * sn(t * 2); p[Pose.TAIL] = sn(t); return p;
    }

    /// Sits like a cub: bottom on the floor, front paws planted before it.
    public static readonly Pose Seated = make(p => {
        p.Set(Pose.BODY, 0, 27, -12); p[Pose.BPITCH] = -34 * DEG; p.Set(Pose.BODYR, 26, 20, 24); p.Set(Pose.TAILAT, 0, 0.7, -1.0); p.Set(Pose.HEAD, 0, 60, 17);
        p.Set(Pose.FL, 14, 9, 27); p.Set(Pose.FR, -14, 9, 27); p.Set(Pose.BL, 25, 9.5, 0); p.Set(Pose.BR, -25, 9.5, 0); p.Set(Pose.TOEL, 4, 0, 9); p.Set(Pose.TOER, -4, 0, 9);
    });
    /// The same with the back straight and the arms free, to hold things.
    static readonly Pose upright = with(Seated, p => {
        p.Set(Pose.BODY, 0, 29, -8); p[Pose.BPITCH] = -60 * DEG; p.Set(Pose.BODYR, 25.5, 20, 25); p.Set(Pose.TAILAT, 0, 0.95, -0.72); p.Set(Pose.HEAD, 0, 67, 9);
        p.Set(Pose.BL, 26, 9.5, 8); p.Set(Pose.BR, -26, 9.5, 8);
    });
    public static Pose Sit(double t) {
        Pose p = Seated.Copy(); p[Pose.BODYR + 1] += 0.5 * sn(t * 2); p[Pose.HEAD + 1] += 0.9 * sn(t * 2 - 0.1);
        p[Pose.HROLL] = 3.5 * DEG * sn(t); p[Pose.HYAW] = 7 * DEG * (bump(t, 0.35, 0.14) - bump(t, 0.75, 0.12)); p[Pose.OPEN] = 1 - bump(t, 0.2, 0.03) - bump(t, 0.56, 0.03);
        p[Pose.EARL] = bump(t, 0.5, 0.03); return p;
    }

    /// Two cubes: it puts one on top of the other, looks at it, and takes it down again.
    public static Pose Loading(double t) {
        Pose p = with(upright, q => { q.Set(Pose.HEAD, 0, 66, 10); q.Set(Pose.FR, -19, 10, 20); q.Set(Pose.FL, 22, 13, 11); q.Set(Pose.BL, 27, 9.5, 6); q.Set(Pose.BR, -27, 9.5, 6); });
        V3 floor = Base + new V3(-16, 0, -1), above = Base + new V3(0, 14, 0);
        double up = ease(0.1, 0.27, t) * (1 - ease(0.6, 0.77, t)), hold = ease(0.02, 0.1, t) * (1 - ease(0.28, 0.36, t)) + ease(0.52, 0.6, t) * (1 - ease(0.78, 0.86, t));
        V3 cube = Mix(floor, above, up) + new V3(-3, 7, 0) * Math.Sin(up * Math.PI); p[Pose.BLOCKS] = 1; p.Set(Pose.BLOCK0, cube); p.Set(Pose.FR, Mix(p.V(Pose.FR), cube + new V3(-10, 3, 2), hold));
        double low = hold * (1 - up); p[Pose.BPITCH] += 10 * DEG * hold; p[Pose.BODY + 2] += 3 * hold; p.Add(Pose.HEAD, new V3(0, -3, 5) * low); p[Pose.HPITCH] += 5 * DEG * low;
        p[Pose.HEAD + 1] += 0.7 * sn(t * 4); p[Pose.HROLL] = 2.5 * DEG * sn(t * 2); p[Pose.TAIL] = 0.6 * sn(t * 9) * (1 - hold); p[Pose.OPEN] = 1 - bump(t, 0.42, 0.015) - bump(t, 0.92, 0.015); return p;
    }

    struct Stop { public double T; public V3 P; }
    static Stop at(double t, double x, double y, double z) { return new Stop { T = t, P = new V3(x, y, z) }; }
    static Stop at(double t, V3 p) { return new Stop { T = t, P = p }; }
    static V3 slope(Stop[] k, int j) { return j == 0 || j == k.Length - 1 ? new V3(0, 0, 0) : (k[j + 1].P - k[j - 1].P) / (k[j + 1].T - k[j - 1].T); }
    /// A smooth curve through points in time, without stopping at any of them.
    static V3 path(double t, params Stop[] k) {
        if (t <= k[0].T) return k[0].P; int i = Array.FindIndex(k, x => x.T > t); if (i < 0) return k[k.Length - 1].P;
        double h = k[i].T - k[i - 1].T, u = (t - k[i - 1].T) / h, u2 = u * u, u3 = u2 * u;
        return k[i - 1].P * (2 * u3 - 3 * u2 + 1) + k[i].P * (3 * u2 - 2 * u3) + slope(k, i - 1) * (h * (u3 - 2 * u2 + u)) + slope(k, i) * (h * (u3 - u2));
    }

    static readonly V3 homeL = new Pose().V(Pose.FL), homeR = new Pose().V(Pose.FR);
    /// A swipe: the paw goes up and out, sweeps down across the pointer and follows through.
    public static Pose Paw(double t, double s) {
        Pose up = make(q => { q.Set(Pose.BODY, -4 * s, 35, -12); q[Pose.BROLL] = 9 * DEG * s; q[Pose.BPITCH] = -10 * DEG; q[Pose.BYAW] = 12 * DEG * s; q.Set(Pose.HEAD, -7 * s, 67, 19); q[Pose.HPITCH] = 4 * DEG; q[Pose.HROLL] = 8 * DEG * s; q[Pose.HYAW] = 10 * DEG * s; });
        Pose sweep = make(q => { q.Set(Pose.BODY, 4 * s, 30, -3); q[Pose.BPITCH] = 8 * DEG; q[Pose.BROLL] = -7 * DEG * s; q[Pose.BYAW] = -14 * DEG * s; q.Set(Pose.HEAD, 3 * s, 59, 30); q[Pose.HPITCH] = 13 * DEG; q[Pose.HROLL] = -7 * DEG * s; q[Pose.HYAW] = -9 * DEG * s; });
        Pose p = keys(t, key(0, new Pose()), key(0.25, up), key(0.52, sweep), key(0.62, sweep), key(1, new Pose())); V3 home = s > 0 ? homeL : homeR;
        p.Set(s > 0 ? Pose.FL : Pose.FR, path(t, at(0, home), at(0.12, 33 * s, 25, 25), at(0.26, 41 * s, 47, 22), at(0.35, 35 * s, 34, 36), at(HitAt, 8 * s, 12, 46), at(0.56, -5 * s, 10, 42), at(0.74, 8 * s, 13, 34), at(1, home))); return p;
    }
    static V3 both(double t, double s, double late, V3 home) { return path(t, at(0, home), at(0.12 + late, 33 * s, 25, 24), at(0.26 + late, 40 * s, 45, 21), at(0.35 + late, 34 * s, 32, 35), at(HitAt + late, 11 * s, 12, 45), at(0.56 + late, 8 * s, 9, 43), at(0.7 + late, 12 * s, 10, 35), at(1, home)); }
    public static Pose PawBoth(double t) {
        Pose back = make(q => { q.Set(Pose.BODY, 0, 33, -14); q[Pose.BPITCH] = -16 * DEG; q.Set(Pose.HEAD, 0, 66, 14); q[Pose.HPITCH] = 5 * DEG; });
        Pose down = make(q => { q.Set(Pose.BODY, 0, 29, -3); q[Pose.BPITCH] = 12 * DEG; q.Set(Pose.HEAD, 0, 56, 31); q[Pose.HPITCH] = 15 * DEG; });
        Pose p = keys(t, key(0, new Pose()), key(0.27, back), key(0.5, down), key(0.64, down), key(1, new Pose())); p.Set(Pose.FL, both(t, 1, 0, homeL)); p.Set(Pose.FR, both(t, -1, 0.07, homeR)); return p;
    }

    /// Pushes along what you drag with both front paws together, bottom up, walking with the hind legs.
    public static Pose Carry(double t, double g) {
        var p = new Pose(); V2 c = step(t + 0.5, -17, 11, 6, 0.58), d = step(t, -17, 11, 6, 0.58); double b = 1.2 * g * sn(t * 2);
        p.Set(Pose.BODY, 2.2 * g * sn(t + 0.2), 32 + b, -7); p[Pose.BPITCH] = 12 * DEG; p[Pose.BROLL] = 5 * DEG * g * sn(t); p[Pose.BYAW] = 5 * DEG * g * sn(t);
        p.Set(Pose.FL, 11, 9, 36 + 0.8 * g * sn(t * 2)); p.Set(Pose.FR, -11, 9, 36 + 0.8 * g * sn(t * 2 + 0.15));
        p.Set(Pose.BL, 15, 9.5 + c.Y * g, Mix(-20, c.X, g)); p.Set(Pose.BR, -15, 9.5 + d.Y * g, Mix(-20, d.X, g)); p.Set(Pose.TOEL, 1, 3, -10); p.Set(Pose.TOER, -1, 3, -10);
        p.Set(Pose.HEAD, 2.2 * g * sn(t + 0.1), 57 + 1.2 * g * sn(t * 2 - 0.1), 24); p[Pose.HPITCH] = 13 * DEG; p[Pose.HROLL] = 3 * DEG * g * sn(t + 0.1); p[Pose.EARL] = 0.2; p[Pose.EARR] = -0.2; p[Pose.TAIL] = sn(t * 2); return p;
    }

    /// Flat on its tummy, chin on the floor, arms and legs spread.
    static readonly Pose flat = make(p => {
        p.Set(Pose.BODY, 0, 21, -15); p.Set(Pose.HEAD, 0, 36, 21); p[Pose.HPITCH] = 6 * DEG; p.Set(Pose.FL, 37, 8.5, 32); p.Set(Pose.FR, -37, 8.5, 32);
        p.Set(Pose.BL, 23, 9, -26); p.Set(Pose.BR, -23, 9, -26); p.Set(Pose.TOEL, 4, 0, -10); p.Set(Pose.TOER, -4, 0, -10);
    });
    static Pose lean(double s) {
        return make(p => {
            p[Pose.ROLL] = 8 * DEG * s; p[Pose.PIVOT] = 6; p[Pose.HEAD] = 5 * s; p[Pose.HROLL] = 9 * DEG * s; p[Pose.BODY] = 2 * s; p[Pose.OPEN] = 0.55;
            p[Pose.FL] = 23; p[Pose.FR] = -23; if (s > 0) p[Pose.FR + 1] = 14; else p[Pose.FL + 1] = 14; p[Pose.EARL] = 0.4; p[Pose.EARR] = -0.4;
        });
    }
    static readonly Pose leanL = lean(1), leanR = lean(-1);
    static readonly Pose give = make(p => { p[Pose.BODY + 1] = 28; p.Set(Pose.HEAD, 0, 55, 26); p.Set(Pose.FL, 28, 9, 31); p.Set(Pose.FR, -28, 9, 31); p[Pose.BL] = 20; p[Pose.BR] = -20; p[Pose.OPEN] = 0.4; p[Pose.EARL] = -0.5; p[Pose.EARR] = 0.5; });
    static readonly Pose land = with(flat, p => { p[Pose.BODY + 1] -= 2; p[Pose.HEAD + 1] -= 3; p[Pose.OPEN] = 0.1; p[Pose.EARL] = 0.7; p[Pose.EARR] = -0.7; });
    static readonly Pose rise = with(give, p => { p[Pose.OPEN] = 1; p[Pose.EARL] = 0; p[Pose.EARR] = 0; });
    /// Shaken about, it sways, its legs give way and it flops on its tummy. Then it shakes its head and gets up again.
    public static Pose Tumble(double t) {
        Pose p = keys(t, key(0, new Pose()), key(0.1, leanL), key(0.22, leanR), key(0.31, give), key(0.39, land), key(0.47, flat), key(0.8, flat), key(0.9, rise), key(1, new Pose()));
        p[Pose.OPEN] = Math.Min(p[Pose.OPEN], 1 - 0.9 * Smooth(0.36, 0.39, t) * (1 - Smooth(0.55, 0.6, t))); double no = Smooth(0.62, 0.65, t) * (1 - Smooth(0.75, 0.79, t));
        p[Pose.HYAW] += 9 * DEG * sn((t - 0.62) * 15) * no; p[Pose.HEAD + 1] += 3 * no; p[Pose.TAIL] = 0.6 * sn(t * 8) * Smooth(0.6, 0.7, t); return p;
    }

    /// Hanging with its back to us: stubby arms in a Y, and the legs dangling a little.
    public static Pose Hang(double t) {
        var p = new Pose(); double s = sn(t); p[Pose.YAW] = Math.PI;
        p.Set(Pose.BODY, 0, 36, 0); p[Pose.BPITCH] = -84 * DEG; p.Set(Pose.BODYR, 22, 18.5, 24); p.Set(Pose.TAILAT, 0, 1.2, -0.5); p[Pose.BROLL] = 2 * DEG * s;
        p.Set(Pose.HEAD, 0, 73 + 0.7 * sn(t * 2), 4); p[Pose.HPITCH] = 8 * DEG; p[Pose.HROLL] = -2 * DEG * s; p[Pose.SHOULDER] = 0.48; p[Pose.PAWR] = 8.6; p.Set(Pose.FL, 35, 55, -1); p.Set(Pose.FR, -35, 55, -1);
        p.Set(Pose.BL, 11.5, 5.5 + 1.5 * s, 7 - 2 * s); p.Set(Pose.BR, -11.5, 5.5 - 1.5 * s, 7 + 2 * s); p.Set(Pose.TOEL, 1, -2, 6); p.Set(Pose.TOER, -1, -2, 6); p[Pose.FOOTR] = 9; p[Pose.TAIL] = 0.6 * sn(t * 2 + 0.2); return p;
    }

    /// The tangle it draws on the floor before it.
    static V3 scrawl(double k) { double a = k * 15 * Math.PI; return new V3(-38 + 20 * k + 6 * Math.Cos(a) + 2 * Math.Sin(k * 23), 0, 39 + 5 * Math.Sin(a * 0.8) + 3 * Math.Sin(k * 17 + 1)); }
    public static List<V3> Trail(double k) { int n = Math.Max(1, (int)(k * 150)); var l = new List<V3>(); for (int i = 0; i <= n; i++) l.Add(scrawl(k * i / n)); return l; }
    static readonly Pose crouch = make(p => {
        p.Set(Pose.BODY, 0, 31, -7); p[Pose.BPITCH] = 12 * DEG; p.Set(Pose.HEAD, 0, 58, 24); p[Pose.HPITCH] = 13 * DEG;
        p.Set(Pose.FL, 21, 9, 25); p.Set(Pose.FR, -21, 10, 26); p.Set(Pose.BL, 13, 9.5, -22); p.Set(Pose.BR, -13, 9.5, -22);
    });
    /// On all fours, front low, drawing on the floor with a crayon.
    public static Pose Draw(double t) {
        double low = ease(0, 0.1, t) * (1 - ease(0.9, 1, t)), on = ease(0.1, 0.16, t) * (1 - ease(0.84, 0.9, t)), k = Clamp((t - 0.17) / 0.66, 0, 1); V3 pen = scrawl(k);
        double along = (pen.X - 6 * Math.Cos(k * 15 * Math.PI) + 28) * 0.5 * on; Pose p = Pose.Lerp(Seated, crouch, low);
        p[Pose.BODY] += along; p[Pose.HEAD] += along * 1.2; p[Pose.FL] += Math.Max(0, along) * 0.6; p.Set(Pose.FR, Mix(p.V(Pose.FR), pen - Tip, on));
        p[Pose.CRAYON] = Smooth(0.06, 0.12, t) * (1 - Smooth(0.88, 0.94, t)); p[Pose.SCRIBBLE] = p[Pose.CRAYON] > 0 ? k : 0;
        p[Pose.HROLL] = (4 * DEG + 2 * DEG * sn(t * 3.5)) * on; p[Pose.HYAW] = -6 * DEG * on; p[Pose.TAIL] = 0.8 * sn(t * 9) * on; p[Pose.OPEN] = 1 - bump(t, 0.4, 0.02) - bump(t, 0.72, 0.02); return p;
    }
}
