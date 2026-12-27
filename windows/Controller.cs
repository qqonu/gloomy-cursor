// Where the bear is and what it is doing. A port of Sources/Controller.swift. Knows nothing about windows.
using System;
using System.Collections.Generic;
using System.Linq;

/// Notices when the pointer is shaken hard.
sealed class ShakeReader {
    struct Stroke { public double Len, Dur, Start, End; }
    readonly List<Stroke> strokes = new List<Stroke>(); bool begun; V2 pivot, far; double pivotT, farT;
    public void Reset() { strokes.Clear(); begun = false; }
    public bool Add(V2 p, double t) {
        if (!begun) { begun = true; pivot = far = p; pivotT = farT = t; return false; }
        V2 run = far - pivot; double len = run.Len;
        if (len < 4) { far = p; farT = t; if ((p - pivot).Len < 4) pivotT = t; return false; }
        double along = (p - far).Dot(run / len); if (along >= 0) { far = p; farT = t; return false; }
        if (-along < Math.Max(5, len * 0.1)) return false;
        strokes.Add(new Stroke { Len = len, Dur = Math.Max(farT - pivotT, 0.004), Start = pivotT, End = farT }); if (strokes.Count > 12) strokes.RemoveAt(0);
        pivot = far; pivotT = farT; far = p; farT = t;
        // the unbroken run of strokes that ends now
        var r = new List<Stroke>();
        for (int i = strokes.Count - 1; i >= 0 && r.Count < 5; i--) { Stroke s = strokes[i]; if (r.Count > 0 && r[r.Count - 1].Start - s.End > 0.12 || s.Dur > 0.6) break; r.Add(s); }
        if (r.Count < 5) return false;
        double L = r.Sum(s => s.Len), D = r.Sum(s => s.Dur); return D <= 1.2 && L / 5 >= 80 && L / D >= 1300 && r.Min(s => s.Len) / r.Max(s => s.Len) >= 0.45;
    }
}

public enum Tap { Left, Right, Both }

/// Positions are on the floor: x to the right, y towards the viewer. On screen y goes up.
public sealed class BearController : Sums {
    double scale = 0.6; public double Scale { get { return scale; } set { scale = value; if (started) target = floorPoint(lastTarget); } }
    const double elev = 22 * DEG;
    V2 pos; double yaw = -45 * DEG; public Pose Pose = new Pose(); public Clip Clip = Clip.Idle;
    double time, now; double[] rest, push = new double[Pose.COUNT], shownRate = new double[Pose.COUNT]; double blendT, stiff = 30; bool fresh; Pose shown = new Pose();
    V2 target, lastTarget, aim, aimVel, anchor; bool started; double yawRate, speed, quiet; double? restYaw; double nextPastime = 6, gait;
    double scrollSum, scrollAt = -9; bool hanging; V2 hangFrom; double up, upVel, sway, beat, dip, dipVel;
    readonly ShakeReader shake = new ShakeReader(); double shakeReady, held, loadingUntil, demoUntil; Clip? demo; List<Tap> queue = new List<Tap>(); bool dragging, demoDrag;
    readonly Flow flow = new Flow(); V2 sail, gaze, mass, massVel; double along, backed, spin, stroll, sniff, hangTurn = 1; bool about;
    readonly Random dice = new Random();
    /// A paw on the floor stays where it is while the body goes on, and then takes a step.
    sealed class Foot { public V2 at, off; public double lift, step = -1, lng = 0.13; public bool down; }
    readonly Foot[] feet = { new Foot(), new Foot(), new Foot(), new Foot() };
    static readonly int[] paws = { Pose.FL, Pose.FR, Pose.BL, Pose.BR };

    /// With nothing drawn at the pointer it keeps closer, right by its paws.
    public bool Close;
    double reach { get { return (Close ? 42 : Moves.Reach) * scale; } }
    /// With a dot at the pointer it leaves room for it: whichever way it looks, the dot stays just outside its outline.
    public bool Apart; V2 room; double lunge;
    static readonly double[] clear = { 13, 17, 19, 19, 18, 18, 22, 48, 64, 88, 110, 115, 108 };      // every 15 degrees, from facing us to its back
    void makeRoom(double dt) {
        double a = Math.Abs(Wrap(yaw)) / (15 * DEG); int i = Math.Min((int)a, 11); double s = Mix(clear[i], clear[i + 1], a - i) * scale + 4.5 - 8.2 * scale;
        room = Mix(room, new V2(Sin(yaw), -Cos(yaw)) * (Apart ? Math.Max(s, 0) : 0), 1 - Exp(-dt / 0.06));
        // a click is a quick pounce on it, unless that would put its head over it
        double hit = clicking ? Smooth(0.12, Moves.HitAt - 0.04, time) * (1 - Smooth(0.6, 0.9, time)) * Smooth(-0.15, 0.15, Cos(yaw)) : 0;
        lunge += (0.7 * hit - lunge) * (1 - Exp(-dt / 0.02));
    }
    static V2 dir(double y) { return new V2(Sin(y), Cos(y)); }
    V2 floorPoint(V2 s) { return new V2(s.X, -s.Y / Sin(elev) + 9 * scale / Math.Tan(elev)); }
    V2 screenPoint(V2 f) { return new V2(f.X, -f.Y * Sin(elev)); }

    // MARK: input
    public void Pointer(V2 s) {
        if (started && (s - lastTarget).Len < 0.5) return;
        if (!started) { started = true; pos = floorPoint(s) - dir(yaw) * reach; aim = floorPoint(s); }
        // a hand resting on the mouse shakes a little: only a real move counts
        if (quiet < 0.2) { anchor = s; quiet = 0; restYaw = null; }
        else if ((s - anchor).Len > 4) { anchor = s; rouse(); quiet = 0; restYaw = null; demo = null; }
        target = floorPoint(quiet < 0.2 ? s : anchor); lastTarget = s;
        if (shake.Add(s, now) && !dragging && now > shakeReady && Clip != Clip.Tumble) { play(Clip.Tumble, 0.18); shakeReady = now + 5; shake.Reset(); }
    }
    public void Press(Tap b) {
        quiet = 0; demo = null; letGo(); target = floorPoint(lastTarget); anchor = lastTarget; if (Clip == Clip.Tumble) return;
        if (clicking) { if (queue.Count < 3) queue.Add(b); return; }
        play(clipOf(b), 0.08);
    }
    /// Its right paw is the one that clicks.
    static Clip clipOf(Tap b) { return b == Tap.Left ? Clip.PawRight : b == Tap.Right ? Clip.PawLeft : Clip.PawBoth; }
    double heave = 0.55;
    public bool Carrying { get { return dragging && !demoDrag; } }
    /// Scrolling either way: it hangs from the pointer until the scrolling stops.
    public void Scroll(double d) {
        if (Math.Abs(d) <= 0.2 || dragging || Clip == Clip.Tumble) return;
        if (now - scrollAt > 0.25) scrollSum = 0;
        scrollAt = now; scrollSum += Math.Abs(d); dipVel = Clamp(dipVel + Clamp(d, -40, 40) * 1.5, -110, 110); if (!hanging && scrollSum > 45) startHanging();
    }
    void startHanging() { hanging = true; hangFrom = lastTarget; quiet = 0; demo = null; beat = 0; if (up < 0.05) hangTurn = Wrap(yaw) > 0 ? 1 : -1; play(Clip.Hang, 0.42); }
    void letGo() { if (hanging) { hanging = false; play(Clip.Idle, 0.42); } }
    /// Where its feet are on screen and how far the picture is turned around them.
    public V2 Place(out double angle) {
        V2 floor = screenPoint(pos) - room * (1 - lunge); angle = 0; if (up <= 0) return floor;
        double a = sway * Sin(beat) * up, h = Moves.HoldY * Cos(elev) * scale + dip * up * scale; angle = a; return Mix(floor, lastTarget + new V2(Sin(a), -Cos(a)) * h, up);
    }
    void updateHang(double dt) {
        if (hanging && (now - scrollAt > 0.6 || (lastTarget - hangFrom).Len > 60 || dragging)) letGo();
        double w = hanging ? 10 : 9; int n = Math.Max(1, (int)Math.Ceiling(dt / 0.004)); double h = dt / n;
        for (int i = 0; i < n; i++) { upVel += (w * w * ((hanging ? 1 : 0) - up) - 2 * w * upVel) * h; up += upVel * h; dipVel += (-150 * dip - 9 * dipVel) * h; dip = Clamp(dip + dipVel * h, -7, 7); }
        sway += ((now - scrollAt < 0.15 ? 0.08 : 0.055) - sway) * (1 - Exp(-dt / 0.25)); beat += 4.2 * dt; if (!hanging && up < 0.002) { up = 0; upVel = 0; dip = 0; dipVel = 0; }
    }
    public void Grab() { if (dragging) return; dragging = true; demo = null; play(Clip.Carry, 0.24); }
    public void Drop() { if (!dragging) return; dragging = false; demoDrag = false; if (Clip == Clip.Carry) play(Clip.Idle, 0.26); quiet = 0; }
    public void SetLoading(bool on, double atLeast) { loadingUntil = on ? now + 12 : Math.Min(loadingUntil, now + atLeast); }
    double seenFrom { get { return Clamp(Wrap(yaw), -15 * DEG, 15 * DEG); } }
    /// Runs one move on request.
    public void Perform(Clip c) {
        if (dragging) Drop(); quiet = 0.3; restYaw = null;
        switch (c) {
            case Clip.Loading: loadingUntil = now + 10; break;
            case Clip.Carry: Grab(); demoDrag = true; demoUntil = now + 2.6; break;
            case Clip.Walk: case Clip.Run: play(c, 0.18); demo = c; demoUntil = now + 2.2; break;
            case Clip.Hang: startHanging(); scrollAt = now + 1.8; break;
            case Clip.Sit: play(c, 0.18); demo = c; demoUntil = now + 2; break;
            case Clip.Draw: restYaw = seenFrom; quiet = 3; play(c, 0.3); break;
            default: play(c, 0.18); break;
        }
    }

    // MARK: playing
    void play(Clip c, double blend) {
        if (c == Clip.Loading && Clip != Clip.Loading) BearRig.Pair++;
        if (!Clips.Paws(c)) queue.Clear(); if (c != Clip.Hang) hanging = false;
        held = 0; fresh = true; stiff = 5.2 / blend; Clip = c; time = 0;
    }
    void rouse() { if (Clip == Clip.Sit || Clips.Pastime(Clip)) play(Clip.Idle, 0.18); }
    bool clicking { get { return Clips.Paws(Clip); } }
    bool busy { get { return clicking || Clip == Clip.Tumble || Clip == Clip.Carry; } }
    /// While it only breathes, half the pictures are enough.
    public int DrawEvery { get { return fresh || rest != null || Math.Abs(yawRate) > 0.3 || speed > 4 || busy || up > 0 || quiet < 0.3 || feet.Any(f => f.step >= 0) ? 1 : 2; } }

    public void Update(double dt) {
        now += dt; quiet += dt; held += dt; V2 old = pos; dt = Math.Max(dt, 1e-4);
        aimVel = Mix(aimVel, (target - aim) / dt, 1 - Exp(-dt / 0.045)); V2 before = aim; aim = target;
        if (demoDrag && now > demoUntil) Drop();
        int n = Math.Max(1, (int)Math.Ceiling(dt / 0.005)); for (int i = 1; i <= n; i++) move(dt / n, Mix(before, target, (double)i / n));
        V2 step = pos - old; double v = new V2(step.X, step.Y * 0.62).Len / dt / scale; speed += (v - speed) * (1 - Exp(-dt / 0.05));
        along += (step.Dot(dir(yaw)) / dt / scale - along) * (1 - Exp(-dt / 0.05)); weigh(step / dt / scale, dt); updateHang(dt); choose(dt); advance(dt); makeRoom(dt);
    }
    void weigh(V2 v, double dt) { int n = Math.Max(1, (int)Math.Ceiling(dt / 0.004)); double h = dt / n; for (int i = 0; i < n; i++) { massVel += ((v - mass) * 300 - massVel * 19) * h; mass += massVel * h; } }
    static double soft(double x, double most) { return most * Math.Tanh(x / most); }

    void move(double dt, V2 goal) {
        V2 d = goal - pos; double L = Math.Max(d.Len, 1e-6), v = aimVel.Len;
        if (dragging) {
            // what it carries stays in its paws
            double w0 = v > 60 * scale ? Math.Atan2(aimVel.X, aimVel.Y) : yaw; yawRate = Clamp(yawRate + (121 * Wrap(w0 - yaw) - 22 * yawRate) * dt, -9, 9); yaw = Wrap(yaw + yawRate * dt);
            sniff += (1 - sniff) * (1 - Exp(-dt / 0.09)); V2 to = goal - dir(yaw) * Mix(reach, Moves.Push * scale, sniff); pos += (to - pos) * (1 - Exp(-dt / 0.03)); return;
        }
        sniff = 0; double want = yaw, ahead = dir(yaw).Dot(aimVel); double? face = Clips.Face(Clip);
        // a step or two back is fine; for more than that it turns round and goes that way head first
        backed = v > 25 && ahead < -0.3 * v && L < reach * 1.05 ? backed + v * dt : Math.Max(0, backed - 60 * dt);
        if (!about && backed > reach * 0.9 && v > 90) about = true; if (about && (v < 40 || ahead > 0.6 * v)) { about = false; backed = 0; }
        if (face != null) want = face.Value; else if (restYaw != null) want = restYaw.Value; else if (about) want = Math.Atan2(aimVel.X, aimVel.Y);
        else {
            double lead = Math.Min(Mix(0.03, 0.11, Smooth(150, 450, v)), reach * 1.5 / Math.Max(v, 1)); V2 to = d + aimVel * lead;
            if (to.Len > reach * Mix(0.5, 0.25, Smooth(150, 450, v))) want = Math.Atan2(to.X, to.Y);
        }
        double turn = Wrap(want - yaw);
        // half way round it does not change its mind about which way to go
        if (Math.Abs(turn) > 2.3) { if (spin == 0) spin = turn < 0 ? -1 : 1; else if (turn * spin < 0) turn += 2 * Math.PI * spin; } else spin = 0;
        double w = face != null ? 8 : restYaw == null ? 19 : 6; yawRate = Clamp(yawRate + (w * w * turn - 2 * w * yawRate) * dt, -15, 15); yaw = Wrap(yaw + yawRate * dt);
        if (L > reach) { double gap = L - reach, lag = Mix(0.028, 0.07, Smooth(2, 12, gap / reach)); pos += d * (gap * (1 - Exp(-dt / lag)) / L); }
        if (face == null) {
            V2 miss = goal - dir(yaw) * reach - pos; double m = miss.Len; if (m <= 0.01) return;
            double facing = dir(yaw).Dot(goal - pos) / Math.Max((goal - pos).Len, 1e-6), free = L < reach * 0.45 ? 1 : Smooth(-0.1, 0.7, facing), most = Mix(330, 60, Smooth(300, 750, v)) * free * dt;
            pos += miss * (Math.Min(m * (1 - Exp(-dt / 0.06)), most) / m);
        }
    }

    void choose(double dt) {
        if (dragging) { if (Clip != Clip.Carry) play(Clip.Carry, 0.24); quiet = 0; return; }
        if (hanging || busy || Clips.Pastime(Clip) && speed < 18) return;
        // walking and running each last a moment, so it never flickers between them
        if (speed > (Clip == Clip.Run ? 210 : 340)) { if (Clip != Clip.Run && (held > 0.12 || Clip != Clip.Walk)) play(Clip.Run, 0.14); return; }
        stroll = speed > 18 && (restYaw == null || quiet < 0.5) ? stroll + dt * (speed > 60 ? 3 : 1) : 0;
        if (Clip == Clip.Walk || Clip == Clip.Run ? speed > 9 : stroll > 0.14) { if (Clip != Clip.Walk && (held > 0.2 || Clip != Clip.Run)) play(Clip.Walk, Clip == Clip.Run ? 0.16 : 0.13); return; }
        if (demo != null && now < demoUntil) { if (Clip != demo.Value) play(demo.Value, 0.18); return; }
        if (Clip == Clip.Walk || Clip == Clip.Run) { if (held > 0.1) play(Clip.Idle, 0.22); return; }
        if (loadingUntil > now) { if (restYaw == null) restYaw = seenFrom; if (Clip != Clip.Loading) play(Clip.Loading, 0.3); return; }
        if (Clip == Clip.Loading) { if (time > 0.95) play(Clip.Idle, 0.4); return; }
        // after a pause it turns to the viewer, on the spot, by the shortest way
        if (quiet > 0.7 && restYaw == null) restYaw = seenFrom;
        if (Clip == Clip.Idle && restYaw != null && Math.Abs(Wrap(restYaw.Value - yaw)) < 0.1 && quiet > 1.5) { play(Clip.Sit, 0.36); nextPastime = quiet + 3 + 4 * dice.NextDouble(); }
        if (Clip == Clip.Sit && demo != Clip.Sit && quiet > nextPastime) play(Clip.Draw, 0.3);
    }

    void advance(double dt) {
        Clip c = Clip; double rate = 1 / Clips.Duration(c);
        if (c == Clip.Walk || c == Clip.Run) { rate = Clamp(Math.Max(speed, 30) / Clips.Stride(c), 0.6 * rate, (c == Clip.Walk ? 2.4 : 1.85) * rate); gait += rate * dt * (along < -0.4 * speed ? -1 : 1); time = gait - Math.Floor(gait); }
        else if (c == Clip.Carry) {
            // pulling something along is heavy work: slow steps, no two of them alike
            double steps = Clamp(speed / 190, 0.55, 1.45) * (1 + 0.17 * Math.Sin(now * 2.3) + 0.10 * Math.Sin(now * 5.1 + 1));
            heave += (steps - heave) * (1 - Math.Exp(-dt / 0.18)); gait += heave * dt; time = gait - Math.Floor(gait);
        }
        else {
            // straight to the spot, then no hurry to come back
            time += rate * dt * (clicking && time < Moves.HitAt ? 2.2 : 1) * (queue.Count == 0 ? 1 : 1.6);
            if (clicking && queue.Count > 0 && time > Moves.HitAt + 0.12) { Tap b = queue[0]; var after = queue.Skip(1).ToList(); play(clipOf(b), 0.06); queue = after; time = 0.1; }
            if (Clips.Loops(c)) { if (time >= 1) time -= Math.Floor(time); }
            else if (time >= 1) { time = 1; if (Clips.Pastime(c)) { play(Clip.Sit, 0.3); quiet = Math.Max(quiet, 3); nextPastime = quiet + 10 + 10 * dice.NextDouble(); } else play(Clip.Idle, 0.22); }
        }
        Pose p = Clip == Clip.Carry ? Moves.Carry(time, Smooth(8, 90, speed)) : Clips.At(Clip, time);
        // it swipes without breaking its stride
        if (clicking) {
            double go = Smooth(15, 60, speed), quick = Smooth(240, 330, speed); gait += Clamp(Math.Max(speed, 30) / Mix(46, 61, quick), 0, Mix(3.3, 4.2, quick)) * dt * (along < -0.4 * speed ? -1 : 1) * go;
            if (go > 0) {
                double g0 = gait - Math.Floor(gait); Pose stride = Pose.Lerp(Moves.Walk(g0), Moves.Run(g0), quick), still = new Pose(); V3 f = p.V(Pose.FL), r = p.V(Pose.FR);
                for (int i = 0; i < Pose.COUNT; i++) p[i] += (stride[i] - still[i]) * go;
                if (Clip != Clip.PawRight) p.Set(Pose.FL, f); if (Clip != Clip.PawLeft) p.Set(Pose.FR, r);
            }
        }
        if (Clip == Clip.Hang) { p[Pose.YAW] = 0; p[Pose.FL + 1] += dip * 0.4; p[Pose.FR + 1] += dip * 0.4; }
        // it looks into the turn and leans with it
        p[Pose.HYAW] += Clamp(yawRate * 0.03, -0.32, 0.32); p[Pose.ROLL] -= Clamp(yawRate * 0.011, -0.11, 0.11) * Smooth(20, 200, speed);

        // Changing move never cuts: whatever the body was doing dies away on its own, momentum included.
        Pose want = p.Copy();
        if (fresh) {
            fresh = false; blendT = 0; Pose last = shown.Copy(); foreach (int k in Pose.Angular) last[k] = p[k] + Wrap(last[k] - p[k]);
            rest = new double[Pose.COUNT]; push = (double[])shownRate.Clone(); for (int i = 0; i < Pose.COUNT; i++) { rest[i] = last[i] - p[i]; if (i >= Pose.OPEN) push[i] = 0; }
        }
        if (rest != null) { blendT += dt; double e = Exp(-stiff * blendT); for (int i = 0; i < Pose.COUNT; i++) p[i] += (rest[i] + (push[i] + stiff * rest[i]) * blendT) * e; if (stiff * blendT > 9) rest = null; }
        double keep = 1 - Exp(-dt / 0.02); for (int i = 0; i < Pose.COUNT; i++) shownRate[i] += (Clamp((p[i] - shown[i]) / dt, -900, 900) - shownRate[i]) * keep;
        // things stay where they are while they come and go, whatever the move
        Pose b0 = want[Pose.BLOCKS] > 0.001 ? want : shown, c0 = want[Pose.CRAYON] > 0.001 ? want : shown; p.Set(Pose.BLOCK0, b0.V(Pose.BLOCK0)); p[Pose.TUMBLE0] = b0[Pose.TUMBLE0]; p[Pose.SCRIBBLE] = c0[Pose.SCRIBBLE];
        if (clicking) land(p, dt);
        shown = p.Copy(); gather(p, dt);
        // the soft parts go last, so they follow everything else
        sail = Mix(sail, dir(yaw) * speed, 1 - Exp(-dt / 0.03)); double ahead = sail.X * Sin(yaw) + sail.Y * Cos(yaw), aside = sail.X * Cos(yaw) - sail.Y * Sin(yaw);
        flow.Step(p, new V3(aside + 260 * sway * Cos(beat) * up, dipVel * 0.5 * up, ahead), yawRate, dt);
        // hanging, it turns its back to us, by the shortest way
        double back = Wrap(Math.PI - yaw), way = back * hangTurn < -0.5 ? back + 2 * Math.PI * hangTurn : back; p[Pose.YAW] += yaw + way * Clamp(up, 0, 1); Pose = p;
    }

    static M3 trunk(Pose p) { return RotY(p[Pose.BYAW]) * RotX(p[Pose.BPITCH]) * RotZ(p[Pose.BROLL]); }
    static V3 shoulder(Pose p, double s) { return p.V(Pose.BODY) + trunk(p) * new V3(15 * s, -3, p[Pose.BODYR + 2] * 0.6); }
    V3 spot() { V2 d = (target - pos) / scale; return new V3(d.X * Cos(yaw) - d.Y * Sin(yaw), 9, d.X * Sin(yaw) + d.Y * Cos(yaw)); }
    double[] sides { get { return Clip == Clip.PawBoth ? new double[] { 1, -1 } : Clip == Clip.PawLeft ? new double[] { 1 } : new double[] { -1 }; } }
    V3 apart(double s) { return new V3(Clip == Clip.PawBoth ? 9 * s : 0, 0, 0); }
    /// How far beyond a comfortable arm the spot is, for the arm that has it worst.
    V3 missing(Pose p) {
        V3 worst = new V3(0, 0, 0);
        foreach (double s in sides) { V3 v = spot() + apart(s) - shoulder(p, s), flat = new V3(v.X, 0, v.Z); double l = flat.Len, can = Math.Sqrt(Math.Max(32 * 32 - v.Y * v.Y, 25)); if (l > can && l - can > worst.Len) worst = flat * ((l - can) / l); }
        return worst;
    }
    /// At the moment a swipe lands the paw is exactly on the pointer: first the body leans over, and what is still missing it walks.
    void land(Pose p, double dt) {
        double on = Smooth(0.12, Moves.HitAt - 0.04, time) * (1 - Smooth(0.6, 0.9, time)); V3 gap = missing(p); double l = gap.Len;
        if (l > 0.01 && on > 0) {
            V3 lean = gap * (Math.Min(l, 9) / l) * on; p.Add(Pose.BODY, lean); p.Add(Pose.HEAD, lean); V3 left = missing(p); double go = time < Moves.HitAt - 0.05 ? 1 - Exp(-dt / 0.02) : 1 - Exp(-dt / 0.008);
            pos += new V2(left.X * Cos(yaw) + left.Z * Sin(yaw), -left.X * Sin(yaw) + left.Z * Cos(yaw)) * (scale * go * on);
        }
        foreach (double s in sides) { int k = s > 0 ? Pose.FL : Pose.FR; p.Set(k, Mix(p.V(k), spot() + apart(s), on)); }
    }

    /// What it does with its weight, its head and its feet, on top of whatever move it is making.
    void gather(Pose p, double dt) {
        bool loose = up > 0 || Clip == Clip.Tumble || Clip == Clip.Hang; double calm = loose ? 0 : 1, c = Cos(yaw), s = Sin(yaw); V2 late = mass - dir(yaw) * along;
        double z = soft((mass.X * s + mass.Y * c - along) * 0.02, 4) * calm, x = soft((late.X * c - late.Y * s) * 0.012, 2.5) * calm;
        p[Pose.BODY + 2] += z * 0.5; p[Pose.HEAD + 2] += z; p[Pose.HEAD + 1] -= Math.Abs(z) * 0.25; p[Pose.HPITCH] += z * 0.014; p[Pose.BODY] += x * 0.4; p[Pose.HEAD] += x; p[Pose.HROLL] -= x * 0.014;
        // it watches the pointer, with its whole head
        V2 to = (target + aimVel * 0.1 - pos) / scale; double looks = Clip == Clip.Idle || Clip == Clip.Walk || Clip == Clip.Run ? 1 : Clip == Clip.Sit ? 0.6 : clicking ? 0.4 : 0; V2 want = new V2(0, 0);
        if (looks > 0 && to.Len > 16) { double a = Wrap(Math.Atan2(to.X, to.Y) - yaw); want = new V2(Clamp(a - Clamp(a, -0.12, 0.12), -0.6, 0.6) * (Math.Abs(a) > 2.5 ? 0.3 : 1), 0) * looks; }
        gaze = Mix(gaze, want, 1 - Exp(-dt / 0.1)); p[Pose.HYAW] += gaze.X * 0.6; p[Pose.HROLL] -= gaze.X * 0.06;

        bool ownL = Clip == Clip.PawLeft || Clip == Clip.PawBoth || Clip == Clip.Carry || Clip == Clip.Draw || Clip == Clip.Loading, ownR = ownL && Clip != Clip.PawLeft || Clip == Clip.PawRight;
        bool walking = Clip == Clip.Walk || Clip == Clip.Run || clicking && speed > 30; double skim = Smooth(230, 420, speed);
        for (int k = 0; k < 4; k++) {
            V3 g = p.V(paws[k]); V2 place = pos + new V2(g.X * c + g.Z * s, -g.X * s + g.Z * c) * scale; Foot f = feet[k];
            if (loose || k == 0 && ownL || k == 1 && ownR || g.Y > (k < 2 ? 9.0 : 9.5) + 1.2) { f.down = false; f.step = -1; double e = Exp(-dt / 0.045); f.off *= e; f.lift *= e; }
            else if (f.step >= 0) { f.step = Math.Min(1, f.step + dt / f.lng); double u = Smooth(0, 1, f.step); f.off = (f.at - place) * (1 - u); f.lift = 5 * Sin(Math.PI * f.step); if (f.step >= 1) { f.step = -1; f.down = false; f.lift = 0; } }
            else {
                if (!f.down) { f.down = true; f.at = place + f.off; }
                V2 o = f.at - place; f.lift *= Exp(-dt / 0.03);
                if (walking) { o *= Exp(-dt / 0.05 * skim); double l = o.Len, most = 9 * scale; if (l > most) o *= most / l; f.at = place + o; }
                f.off = o;
            }
        }
        if (!walking && !loose) {
            bool still = speed < 14 && Math.Abs(yawRate) < 0.6;
            foreach (int k in new[] { 0, 1, 2, 3 }.OrderByDescending(i => feet[i].off.Len)) {
                Foot f = feet[k]; if (!f.down || f.step >= 0) continue; double l = f.off.Len / scale;
                if (l > (still ? 2 : 6) && (l > 13 || feet[k ^ 1].step < 0 && feet.Count(o => o.step >= 0) < 2)) { f.step = 0; f.lng = still ? 0.17 : 0.11; }
            }
        }
        for (int k = 0; k < 4; k++) {
            V2 o = feet[k].off / scale; V3 g = p.V(paws[k]) + new V3(o.X * c - o.Y * s, feet[k].lift, o.X * s + o.Y * c);
            if (k < 2 && !(k == 0 ? ownL : ownR) && !loose) {
                // an arm is as long as it is
                V3 sh = shoulder(p, k == 0 ? 1 : -1), v = new V3(g.X - sh.X, 0, g.Z - sh.Z); double l = v.Len, can = Math.Sqrt(Math.Max(34 * 34 - (g.Y - sh.Y) * (g.Y - sh.Y), 100)); if (l > can) g = new V3(sh.X + v.X * can / l, g.Y, sh.Z + v.Z * can / l);
            }
            p.Set(paws[k], g);
        }
    }
}
