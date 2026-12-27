import Foundation
import simd


/// Reads back-and-forth strokes out of the pointer's path.
struct ShakeReader {
    enum Kind { case soft, hard }
    private struct Stroke { var len: Double, dur: Double, start: Double, end: Double }
    private var strokes = [Stroke](), pivot: (V2, Double)?, far: (V2, Double)?

    mutating func reset() { strokes = []; pivot = nil; far = nil }

    mutating func add(_ p: V2, _ t: Double) -> Kind? {
        guard let a = pivot, let b = far else { pivot = (p, t); far = (p, t); return nil }
        let run = b.0 - a.0, len = simd_length(run)
        if len < 4 { far = (p, t); if simd_length(p - a.0) < 4 { pivot!.1 = t }; return nil }
        let along = simd_dot(p - b.0, run / len)
        if along >= 0 { far = (p, t); return nil }
        if -along < max(5, len * 0.1) { return nil }
        strokes.append(Stroke(len: len, dur: max(b.1 - a.1, 0.004), start: a.1, end: b.1))
        if strokes.count > 12 { strokes.removeFirst() }
        pivot = b; far = (p, t)
        return judge(t)
    }

    private func judge(_ now: Double) -> Kind? {
        // the unbroken run of strokes that ends now
        var run = [Stroke]()
        for s in strokes.reversed() {
            if let last = run.last, last.start - s.end > 0.12 { break }
            if s.dur > 0.6 { break }
            run.append(s)
        }
        func even(_ s: [Stroke]) -> Double { s.map(\.len).min()! / s.map(\.len).max()! }
        if run.count >= 5 {
            let s = Array(run.prefix(5)), L = s.map(\.len).reduce(0, +), D = s.map(\.dur).reduce(0, +)
            if D <= 1.2, L / 5 >= 80, L / D >= 1300, even(s) >= 0.45 { return .hard }
        }
        if run.count >= 6 {
            let s = Array(run.prefix(6)), L = s.map(\.len).reduce(0, +), D = s.map(\.dur).reduce(0, +)
            if now - s.last!.start >= 0.7, now - s.last!.start < 3, s.allSatisfy({ $0.len >= 18 && $0.len <= 200 }), L / D >= 80, L / D < 1300, even(s) >= 0.5 { return .soft }
        }
        return nil
    }
}

/// Turns what the pointer does into where the bear is and which clip it plays. Knows nothing about windows.
/// Positions are on the floor: x to the right, z towards the viewer, both in points.
final class BearController {
    enum Button { case left, right, both }

    var scale = 0.6 { didSet { if started { target = floorPoint(lastTarget) } } }
    var elev = 22 * DEG
    private(set) var pos = V2(0, 0), yaw = -45 * DEG
    private(set) var pose = Pose()
    private(set) var clip = Clip.idle

    private var time = 0.0, now = 0.0
    // what is left of the previous move: how far off the pose still is, and with what momentum
    private var rest = [Double](), push = [Double](), blendT = 0.0, stiff = 30.0, fresh = false
    private var shown = Pose(), shownRate = [Double](repeating: 0, count: Pose.count)
    private var blending: Bool { fresh || !rest.isEmpty }
    private var target = V2(0, 0), lastTarget = V2(0, 0), aim = V2(0, 0), aimVel = V2(0, 0), started = false
    private var anchor = V2(0, 0)
    private var yawRate = 0.0, speed = 0.0, quiet = 0.0
    private var restYaw: Double?
    private var nextPastime = 6.0, lastPastime: Clip?
    private var gait = 0.0, heave = 0.55
    // hanging from the pointer by its hands
    private var scrollSum = 0.0, scrollAt = -9.0, hanging = false, hangFrom = V2(0, 0)
    private var up = 0.0, upVel = 0.0, sway = 0.0, beat = 0.0, dip = 0.0, dipVel = 0.0
    private var shake = ShakeReader(), shakeReady = 0.0, lastStroke = 0.0
    private var held = 0.0
    private var loadingUntil = 0.0
    private var queue = [Button]()
    private var demoUntil = 0.0, demo: Clip?
    private var dragging = false, demoDrag = false
    private var flow = Flow(), sail = V2(0, 0)
    private var feet = [Foot](repeating: Foot(), count: 4)
    private var gaze = V2(0, 0), along = 0.0, backed = 0.0, about = false, spin = 0.0, stroll = 0.0
    // the weight of the body, a moment late for every start, stop and turn
    private var mass = V2(0, 0), massVel = V2(0, 0)

    /// A paw on the floor stays where it is while the body goes on, and then takes a step.
    private struct Foot {
        var at = V2(0, 0), off = V2(0, 0), lift = 0.0, down = false
        var step = -1.0, long = 0.13
    }

    /// How far ahead of the bear the pointer stays. With nothing drawn at the pointer it keeps closer, right by its paws.
    var close = false
    private var reach: Double { (close ? 42 : Moves.reach) * scale }
    /// With a dot at the pointer it leaves room for it: whichever way it looks, the dot stays just outside its outline.
    var apart = false
    private var room = V2(0, 0), lunge = 0.0
    private static let clear: [Double] = [13, 17, 19, 19, 18, 18, 22, 48, 64, 88, 110, 115, 108]      // every 15 degrees, from facing us to its back
    private func makeRoom(_ dt: Double) {
        let a = abs(wrapAngle(yaw)) / (15 * DEG), i = min(Int(a), 11), s = mix(Self.clear[i], Self.clear[i + 1], a - Double(i)) * scale + 4.5 - 8.2 * scale
        room = mix2(room, V2(sin(yaw), -cos(yaw)) * (apart ? max(s, 0) : 0), 1 - exp(-dt / 0.06))
        // a click is a quick pounce on it, unless that would put its head over it
        let hit = clicking ? smooth(0.12, Moves.hitAt - 0.04, time) * (1 - smooth(0.6, 0.9, time)) * smooth(-0.15, 0.15, cos(yaw)) : 0
        lunge += (0.7 * hit - lunge) * (1 - exp(-dt / 0.02))
    }
    /// A paw rests this high, so what is under it on screen is a little nearer to us on the floor.
    private func under(_ h: Double) -> V2 { V2(0, h * scale / tan(elev)) }
    private var sniff = 0.0, hangTurn = 1.0
    private func dir(_ y: Double) -> V2 { V2(sin(y), cos(y)) }

    // MARK: input

    func floorPoint(_ screen: V2) -> V2 { V2(screen.x, -screen.y / sin(elev)) + under(9) }
    func screenPoint(_ floor: V2) -> V2 { V2(floor.x, -floor.y * sin(elev)) }

    func pointer(_ screen: V2) {
        if started && simd_length(screen - lastTarget) < 0.5 { return }
        if !started { started = true; pos = floorPoint(screen) - dir(yaw) * reach; aim = floorPoint(screen) }
        // a hand resting on the mouse shakes a little: only a real move counts
        if quiet < 0.2 { anchor = screen; quiet = 0; restYaw = nil }
        else if simd_length(screen - anchor) > 4 { anchor = screen; rouse(); quiet = 0; restYaw = nil; demo = nil }
        // at rest, a trembling hand does not make the bear tremble
        target = floorPoint(quiet < 0.2 ? screen : anchor); lastTarget = screen
        if let k = shake.add(screen, now), !dragging, now > shakeReady {
            if k == .hard, clip != .tumble { play(.tumble); shakeReady = now + 5; shake.reset() }
        }
    }

    func press(_ b: Button) {
        quiet = 0; demo = nil; letGo(); target = floorPoint(lastTarget); anchor = lastTarget
        guard clip != .tumble else { return }
        if clicking { if queue.count < 3 { queue.append(b) }; return }
        tap(b)
    }
    /// Its right paw is the one that clicks.
    private func tap(_ b: Button) { play(b == .left ? .pawRight : b == .right ? .pawLeft : .pawBoth, blend: 0.08) }

    /// The real mouse is dragging something, as opposed to the demo from the window.
    var carrying: Bool { dragging && !demoDrag }
    /// Scrolling either way: it throws its hands up and hangs from the pointer until the scrolling stops.
    func scroll(_ d: Double) {
        guard abs(d) > 0.2, !dragging, clip != .tumble else { return }
        if now - scrollAt > 0.25 { scrollSum = 0 }
        scrollAt = now; scrollSum += abs(d)
        dipVel = clamp(dipVel + clamp(d, -40, 40) * 1.5, -110, 110)
        // a nudge of the wheel is not enough
        guard !hanging, scrollSum > 45 else { return }
        startHanging()
    }
    private func startHanging() { hanging = true; hangFrom = lastTarget; quiet = 0; demo = nil; beat = 0; if up < 0.05 { hangTurn = wrapAngle(yaw) > 0 ? 1 : -1 }; play(.hang, blend: 0.42) }
    private func letGo() { if hanging { hanging = false; play(.idle, blend: 0.42) } }

    /// Where its feet are on screen and how far the picture is turned around them.
    var place: (at: V2, angle: Double) {
        let floor = screenPoint(pos) - room * (1 - lunge)
        guard up > 0 else { return (floor, 0) }
        let a = sway * sin(beat) * up, h = Moves.holdY * cos(elev) * scale + dip * up * scale
        // the hands stay exactly on the pointer and everything else swings below
        return (mix2(floor, lastTarget + V2(sin(a), -cos(a)) * h, up), a)
    }

    private func updateHang(_ dt: Double) {
        if hanging, now - scrollAt > 0.6 || simd_length(lastTarget - hangFrom) > 60 || dragging { letGo() }
        let w = hanging ? 10.0 : 9.0, n = max(1, Int((dt / 0.004).rounded(.up))), h = dt / Double(n)
        for _ in 0..<n {
            upVel += (w * w * ((hanging ? 1 : 0) - up) - 2 * w * upVel) * h; up += upVel * h
            dipVel += (-150 * dip - 9 * dipVel) * h; dip = clamp(dip + dipVel * h, -7, 7)
        }
        sway += ((now - scrollAt < 0.15 ? 0.08 : 0.055) - sway) * (1 - exp(-dt / 0.25)); beat += 4.2 * dt
        if !hanging, up < 0.002 { up = 0; upVel = 0; dip = 0; dipVel = 0 }
    }

    func grab() { guard !dragging else { return }; dragging = true; demo = nil; play(.carry, blend: 0.24) }
    func drop() {
        guard dragging else { return }
        dragging = false; demoDrag = false
        if clip == .carry { play(.idle, blend: 0.26) }
        quiet = 0
    }
    func setLoading(_ on: Bool, atLeast: Double = 0) { loadingUntil = on ? now + 12 : min(loadingUntil, now + atLeast) }

    /// Runs one move on request.
    func perform(_ c: Clip) {
        if dragging { drop() }
        quiet = 0.3; restYaw = nil
        switch c {
        case .loading: loadingUntil = now + 10
        case .carry: grab(); demoDrag = true; demoUntil = now + 2.6
        case .walk, .run: play(c); demo = c; demoUntil = now + 2.2
        case .hang: startHanging(); scrollAt = now + 1.8
        case .sit: play(.sit); demo = .sit; demoUntil = now + 2
        case .draw: restYaw = clamp(wrapAngle(yaw), -15 * DEG, 15 * DEG); quiet = 3; play(c, blend: 0.3)
        default: play(c)
        }
    }

    // MARK: playing

    private func play(_ c: Clip, blend: Double = 0.18) {
        if c == .loading, clip != .loading { BearRig.pair += 1 }
        if ![.pawLeft, .pawRight, .pawBoth].contains(c) { queue = [] }
        if c != .hang { hanging = false }
        held = 0; fresh = true; stiff = 5.2 / blend
        clip = c; time = 0
    }

    private func rouse() { if clip == .sit || Clip.pastimes.contains(clip) { play(.idle, blend: 0.18) } }

    /// How many screen refreshes one drawing can last: every one while it moves, fewer while it only breathes.
    var drawEvery: Int { blending || abs(yawRate) > 0.3 || speed > 4 || busy || up > 0 || quiet < 0.3 || feet.contains { $0.step >= 0 } ? 1 : 2 }

    private var clicking: Bool { [.pawLeft, .pawRight, .pawBoth].contains(clip) }
    private var oneShot: Bool { [.pawLeft, .pawRight, .pawBoth, .tumble, .hang].contains(clip) }
    private var busy: Bool { [.pawLeft, .pawRight, .pawBoth, .tumble, .carry].contains(clip) }

    func update(_ dt: Double) {
        now += dt; quiet += dt; held += dt
        let old = pos
        aimVel = mix2(aimVel, (target - aim) / max(dt, 1e-4), 1 - exp(-dt / 0.045)); let before = aim; aim = target
        if demoDrag, now > demoUntil { drop() }
        // small steps between one refresh and the next, so quick curves stay round
        let n = max(1, Int((dt / 0.005).rounded(.up)))
        for i in 1...n { move(dt / Double(n), mix2(before, target, Double(i) / Double(n))) }

        let step = pos - old, v = simd_length(V2(step.x, step.y * 0.62)) / max(dt, 1e-4) / scale
        speed += (v - speed) * (1 - exp(-dt / 0.05))
        let forth = simd_dot(step, dir(yaw)) / max(dt, 1e-4) / scale
        along += (forth - along) * (1 - exp(-dt / 0.05))
        weigh(step / max(dt, 1e-4) / scale, dt)
        updateHang(dt)
        choose(dt)
        advance(dt)
        makeRoom(dt)
    }

    /// Starts, stops and turns are felt a moment later in the body and the head.
    private func weigh(_ v: V2, _ dt: Double) {
        let n = max(1, Int((dt / 0.004).rounded(.up))), h = dt / Double(n)
        for _ in 0..<n { massVel += ((v - mass) * 300 - massVel * 19) * h; mass += massVel * h }
    }
    /// Never beyond `most`, and getting there gently.
    private func soft(_ x: Double, _ most: Double) -> Double { most * tanh(x / most) }

    private func mix2(_ a: V2, _ b: V2, _ t: Double) -> V2 { a + (b - a) * t }

    private func move(_ dt: Double, _ goal: V2) {
        let d = goal - pos, L = max(simd_length(d), 1e-6)

        if dragging {
            // what it carries stays in its paws: it turns towards where it is going and keeps up
            let v = simd_length(aimVel), want = v > 60 * scale ? atan2(aimVel.x, aimVel.y) : yaw
            yawRate = clamp(yawRate + (121 * wrapAngle(want - yaw) - 22 * yawRate) * dt, -9, 9); yaw = wrapAngle(yaw + yawRate * dt)
            // both front paws come forward, right to the pointer
            sniff += (1 - sniff) * (1 - exp(-dt / 0.09))
            let ahead = mix(reach, Moves.push * scale, sniff)
            let to: V2 = goal - dir(yaw) * ahead, k: Double = 1 - exp(-dt / 0.03)
            pos += (to - pos) * k; return
        }

        sniff = 0
        // The pointer belongs right at its paws. Pulled away, it follows; pushed towards it, it makes room.
        var want = yaw
        let v = simd_length(aimVel), ahead: Double = simd_dot(dir(yaw), aimVel)
        // a step or two back is fine; for more than that it turns round and goes that way head first
        backed = v > 25 && ahead < -0.3 * v && L < reach * 1.05 ? backed + v * dt : max(0, backed - 60 * dt)
        if !about, backed > reach * 0.9, v > 90 { about = true }
        if about, v < 40 || ahead > 0.6 * v { about = false; backed = 0 }
        if let f = clip.face { want = f }     // so it looks just like the drawing
        else if let r = restYaw { want = r }
        else if about { want = atan2(aimVel.x, aimVel.y) }
        else {
            let lead: Double = min(mix(0.03, 0.11, smooth(150, 450, v)), reach * 1.5 / max(v, 1)), to: V2 = d + aimVel * lead
            if simd_length(to) > reach * mix(0.5, 0.25, smooth(150, 450, v)) { want = atan2(to.x, to.y) }
        }
        var turn = wrapAngle(want - yaw)
        // half way round it does not change its mind about which way to go
        if abs(turn) > 2.3 { if spin == 0 { spin = turn < 0 ? -1 : 1 } else if turn * spin < 0 { turn += 2 * .pi * spin } } else { spin = 0 }
        let w = clip.face != nil ? 8.0 : restYaw == nil ? 19.0 : 6.0
        yawRate = clamp(yawRate + (w * w * turn - 2 * w * yawRate) * dt, -15, 15)
        yaw = wrapAngle(yaw + yawRate * dt)

        if L > reach {
            // tight close by; a long way off it dashes instead of jumping
            let gap = L - reach, lag: Double = mix(0.028, 0.07, smooth(2, 12, gap / reach))
            pos += d * (gap * (1 - exp(-dt / lag)) / L)
        }
        if clip.face == nil {
            let miss: V2 = goal - dir(yaw) * reach - pos, m = simd_length(miss)
            guard m > 0.01 else { return }
            // not while the pointer is behind its back, except right under it: there it turns first
            let facing = simd_dot(dir(yaw), goal - pos) / max(simd_length(goal - pos), 1e-6)
            let free: Double = L < reach * 0.45 ? 1 : smooth(-0.1, 0.7, facing)
            let most: Double = mix(330, 60, smooth(300, 750, v)) * free * dt
            pos += miss * (min(m * (1 - exp(-dt / 0.06)), most) / m)
        }
    }

    private func choose(_ dt: Double) {
        if dragging { if clip != .carry { play(.carry, blend: 0.24) }; quiet = 0; return }
        if hanging || busy || (Clip.pastimes.contains(clip) && speed < 18) { return }

        // walking and running each last a moment, so it never flickers between them
        if speed > (clip == .run ? 210 : 340) { if clip != .run, held > 0.12 || clip != .walk { play(.run, blend: 0.14) }; return }
        // a nudge, or turning round where it stands, takes a step or two and not a walk
        stroll = speed > 18 && (restYaw == nil || quiet < 0.5) ? stroll + dt * (speed > 60 ? 3 : 1) : 0
        if clip == .walk || clip == .run ? speed > 9 : stroll > 0.14 {
            if clip != .walk, held > 0.2 || clip != .run { play(.walk, blend: clip == .run ? 0.16 : 0.13) }; return
        }
        if let d = demo, now < demoUntil { if clip != d { play(d) }; return }
        if clip == .walk || clip == .run { if held > 0.1 { play(.idle, blend: 0.22) }; return }

        if loadingUntil > now { if restYaw == nil { restYaw = clamp(wrapAngle(yaw), -15 * DEG, 15 * DEG) }; if clip != .loading { play(.loading, blend: 0.3) }; return }
        // always plays to the end, so the blocks are never taken away halfway
        if clip == .loading { if time > 0.95 { play(.idle, blend: 0.4) }; return }

        // after a pause it turns to the viewer, on the spot, by the shortest way
        if quiet > 0.7, restYaw == nil { restYaw = clamp(wrapAngle(yaw), -15 * DEG, 15 * DEG) }
        let settled = restYaw.map { abs(wrapAngle($0 - yaw)) < 0.1 } ?? false
        if clip == .idle, settled, quiet > 1.5 { play(.sit, blend: 0.36); nextPastime = quiet + .random(in: 3...7) }
        if clip == .sit, demo != .sit, quiet > nextPastime {
            // never the same thing twice in a row
            let c = (Clip.pastimes.filter { $0 != lastPastime }.randomElement() ?? Clip.pastimes[0])
            lastPastime = c; play(c, blend: 0.3)
        }
    }

    private func advance(_ dt: Double) {
        let c = clip
        var rate = 1 / c.duration
        switch c {
        case .walk, .run:
            rate = clamp(max(speed, 30) / c.stride, 0.6 / c.duration, (c == .walk ? 2.4 : 1.85) / c.duration)
            gait += rate * dt * (along < -0.4 * speed ? -1 : 1); time = gait - floor(gait)
        case .carry:
            // pulling something along is heavy work: slow steps, no two of them alike
            let want = clamp(speed / 190, 0.55, 1.45) * (1 + 0.17 * sin(now * 2.3) + 0.10 * sin(now * 5.1 + 1))
            heave += (want - heave) * (1 - exp(-dt / 0.18)); gait += heave * dt; time = gait - floor(gait)
        default:
            // straight to the spot, then no hurry to come back
            time += rate * dt * (clicking && time < Moves.hitAt ? 2.2 : 1) * (queue.isEmpty ? 1 : 1.6)
            // one click straight after another: the paw goes up again from where it is
            if clicking, let b = queue.first, time > Moves.hitAt + 0.12 { let rest = Array(queue.dropFirst()); play(b == .left ? .pawRight : b == .right ? .pawLeft : .pawBoth, blend: 0.06); queue = rest; time = 0.1 }
            if c.loops { if time >= 1 { time -= floor(time) } }
            else if time >= 1 {
                time = 1
                if Clip.pastimes.contains(c) { play(.sit, blend: 0.3); quiet = max(quiet, 3); nextPastime = quiet + .random(in: 10...20) }
                else { play(.idle, blend: 0.22) }
            }
        }
        var p = clip.pose(time)
        if clip == .carry { p = Moves.carry(time, going: smooth(8, 90, speed)) }
        // it swipes without breaking its stride
        if clicking {
            let go = smooth(15, 60, speed), quick = smooth(240, 330, speed)
            gait += clamp(max(speed, 30) / mix(46, 61, quick), 0, mix(3.3, 4.2, quick)) * dt * (along < -0.4 * speed ? -1 : 1) * go
            if go > 0 {
                let base = Pose.lerp(Moves.walk(gait - floor(gait)), Moves.run(gait - floor(gait)), quick), still = Pose()
                let f = p.fl, r = p.fr
                p.numbers = zip(zip(p.numbers, base.numbers), still.numbers).map { $0.0 + ($0.1 - $1) * go }
                if clip != .pawRight { p.fl = f }; if clip != .pawLeft { p.fr = r }
            }
        }
        if clip == .hang { p.yaw = 0; p.fl.y += dip * 0.4; p.fr.y += dip * 0.4 }
        // It looks into the turn and leans with it.
        let going = smooth(20, 200, speed)
        p.headYaw += clamp(yawRate * 0.03, -0.32, 0.32); p.roll -= clamp(yawRate * 0.011, -0.11, 0.11) * going

        // Changing move never cuts: whatever the body was doing dies away on its own, momentum included.
        var q = p.numbers
        if fresh {
            fresh = false; blendT = 0
            var last = shown
            for k in Pose.angular { last[keyPath: k] = p[keyPath: k] + wrapAngle(last[keyPath: k] - p[keyPath: k]) }
            let l = last.numbers
            rest = zip(l, q).map { $0 - $1 }; push = shownRate
            for i in Pose.firstSwitch..<Pose.count { push[i] = 0 }
        }
        if !rest.isEmpty {
            blendT += dt; let e = exp(-stiff * blendT)
            for i in 0..<q.count { q[i] += (rest[i] + (push[i] + stiff * rest[i]) * blendT) * e }
            if stiff * blendT > 9 { rest = [] }
        }
        let o = shown.numbers, keep = 1 - exp(-dt / 0.02)
        for i in 0..<q.count { shownRate[i] += (clamp((q[i] - o[i]) / max(dt, 1e-4), -900, 900) - shownRate[i]) * keep }
        let want = p; p.numbers = q
        // things stay where they are while they come and go, whatever the move
        func stay(_ on: WritableKeyPath<Pose, Double>, _ at: [WritableKeyPath<Pose, V3>], _ also: [WritableKeyPath<Pose, Double>] = []) {
            let from = want[keyPath: on] > 0.001 ? want : shown
            for k in at { p[keyPath: k] = from[keyPath: k] }; for k in also { p[keyPath: k] = from[keyPath: k] }
        }
        stay(\.blocks, [\.block0], [\.tumble0]); stay(\.crayon, [], [\.scribble])
        if clicking {
            // whatever the swipe looks like, at the moment it lands the paw is exactly on the pointer. The arm does not
            // stretch for it: first the body leans over, and what is still missing it walks.
            let on = smooth(0.12, Moves.hitAt - 0.04, time) * (1 - smooth(0.6, 0.9, time))
            func spot() -> V3 { let d: V2 = (target - pos) / scale; return V3(d.x * cos(yaw) - d.y * sin(yaw), 9, d.x * sin(yaw) + d.y * cos(yaw)) }
            let sides: [(Double, Double)] = clip == .pawBoth ? [(1, 9), (-1, -9)] : clip == .pawLeft ? [(1, 0)] : [(-1, 0)]
            /// How far beyond a comfortable arm the spot is, for the arm that has it worst.
            func missing() -> V3 {
                var worst = V3(0, 0, 0)
                for (s, off) in sides {
                    let m = rotY(p.bodyYaw) * rotX(p.bodyPitch) * rotZ(p.bodyRoll), sh = p.body + m * V3(15 * s, -3, p.bodyR.z * 0.6)
                    let v = spot() + V3(off, 0, 0) - sh, flat = V3(v.x, 0, v.z), l = simd_length(flat), can = max((32 * 32 - v.y * v.y), 25).squareRoot()
                    if l > can, l - can > simd_length(worst) { worst = flat * ((l - can) / l) }
                }
                return worst
            }
            let gap = missing(), l = simd_length(gap)
            if l > 0.01, on > 0 {
                let lean = gap * (min(l, 9) / l) * on; p.body += lean; p.head += lean
                let left = missing()
                // walking there is part of the gesture: it is done by the time the paw comes down
                let go = time < Moves.hitAt - 0.05 ? 1 - exp(-dt / 0.02) : 1 - exp(-dt / 0.008), step = V2(left.x * cos(yaw) + left.z * sin(yaw), -left.x * sin(yaw) + left.z * cos(yaw)) * (scale * go * on)
                pos += step
            }
            for (s, off) in sides { if s > 0 { p.fl = mix3(p.fl, spot() + V3(off, 0, 0), on) } else { p.fr = mix3(p.fr, spot() + V3(off, 0, 0), on) } }
        }
        shown = p
        gather(&p, dt)
        // the soft parts go last, so they follow everything else
        sail = mix2(sail, V2(sin(yaw), cos(yaw)) * speed, 1 - exp(-dt / 0.03))
        let ahead = sail.x * sin(yaw) + sail.y * cos(yaw), aside = sail.x * cos(yaw) - sail.y * sin(yaw)
        flow.step(&p, going: V3(aside + 260 * sway * cos(beat) * up, dipVel * 0.5 * up, ahead), turning: yawRate, dt)
        // hanging, it turns its back to us, by the shortest way
        let back = wrapAngle(.pi - yaw), way = back * hangTurn < -0.5 ? back + 2 * .pi * hangTurn : back
        p.yaw += yaw + way * clamp(up, 0, 1)
        pose = p
    }

    /// What it does with its weight, its eyes and its feet, on top of whatever move it is making.
    private func gather(_ p: inout Pose, _ dt: Double) {
        let calm = up > 0 || [.tumble, .hang].contains(clip) ? 0.0 : 1.0, c = cos(yaw), s = sin(yaw)
        // weight
        let late = mass - V2(sin(yaw), cos(yaw)) * along
        let z = soft((mass.x * s + mass.y * c - along) * 0.02, 4) * calm, x = soft((late.x * c - late.y * s) * 0.012, 2.5) * calm
        p.body.z += z * 0.5; p.head.z += z; p.head.y -= abs(z) * 0.25; p.headPitch += z * 0.014
        p.body.x += x * 0.4; p.head.x += x; p.headRoll -= x * 0.014

        // it watches the pointer, with its whole head: the eyes are part of the face and never move by themselves
        let to = (target + aimVel * 0.1 - pos) / scale, far = simd_length(to), looks: Double = [.idle, .walk, .run].contains(clip) ? 1 : clip == .sit ? 0.6 : clicking ? 0.4 : 0
        var want = V2(0, 0)
        if looks > 0, far > 16 { let a = wrapAngle(atan2(to.x, to.y) - yaw); want = V2(clamp(a - clamp(a, -0.12, 0.12), -0.6, 0.6) * (abs(a) > 2.5 ? 0.3 : 1), 0) * looks }
        gaze = mix2(gaze, want, 1 - exp(-dt / 0.1))
        p.headYaw += gaze.x * 0.6; p.headRoll -= gaze.x * 0.06

        // feet
        let own: Set<Int> = clip == .pawRight ? [1] : clip == .pawLeft ? [0] : [.pawBoth, .carry, .draw, .loading].contains(clip) ? [0, 1] : []
        let loose = up > 0 || [.tumble, .hang].contains(clip), walking = [.walk, .run].contains(clip) || (clicking && speed > 30)
        let paws: [WritableKeyPath<Pose, V3>] = [\.fl, \.fr, \.bl, \.br]
        // faster than its legs can go, they skim the floor instead of holding on to it
        let skim = smooth(230, 420, speed)
        var place = [V2](repeating: V2(0, 0), count: 4)
        for k in 0..<4 {
            let g = p[keyPath: paws[k]]; place[k] = pos + V2(g.x * c + g.z * s, -g.x * s + g.z * c) * scale
            let floor = k < 2 ? 9.0 : 9.5
            if loose || own.contains(k) || g.y > floor + 1.2 {
                feet[k].down = false; feet[k].step = -1
                let e = exp(-dt / 0.045); feet[k].off *= e; feet[k].lift *= e
            } else if feet[k].step >= 0 {
                feet[k].step = min(1, feet[k].step + dt / feet[k].long)
                let u = smooth(0, 1, feet[k].step)
                feet[k].off = (feet[k].at - place[k]) * (1 - u); feet[k].lift = 5 * sin(.pi * feet[k].step)
                if feet[k].step >= 1 { feet[k].step = -1; feet[k].down = false; feet[k].lift = 0 }
            } else {
                if !feet[k].down { feet[k].down = true; feet[k].at = place[k] + feet[k].off }
                var o = feet[k].at - place[k]; feet[k].lift *= exp(-dt / 0.03)
                if walking {
                    o *= exp(-dt / 0.05 * skim); let l = simd_length(o), most = 9 * scale
                    if l > most { o *= most / l }
                    feet[k].at = place[k] + o
                }
                feet[k].off = o
            }
        }
        if !walking, !loose {
            let still = speed < 14 && abs(yawRate) < 0.6
            for k in (0..<4).sorted(by: { simd_length(feet[$0].off) > simd_length(feet[$1].off) }) where feet[k].down && feet[k].step < 0 {
                let l = simd_length(feet[k].off) / scale, other = k ^ 1
                guard l > (still ? 2 : 6), l > 13 || (feet[other].step < 0 && feet.filter { $0.step >= 0 }.count < 2) else { continue }
                feet[k].step = 0; feet[k].long = still ? 0.17 : 0.11
            }
        }
        for k in 0..<4 {
            let o = feet[k].off / scale; var g = p[keyPath: paws[k]]
            g += V3(o.x * c - o.y * s, feet[k].lift, o.x * s + o.y * c)
            if k < 2, !own.contains(k), !loose {
                // an arm is as long as it is
                let sh = p.body + rotY(p.bodyYaw) * rotX(p.bodyPitch) * rotZ(p.bodyRoll) * V3(k == 0 ? 15 : -15, -3, p.bodyR.z * 0.6), v = V3(g.x - sh.x, 0, g.z - sh.z)
                let l = simd_length(v), can = max(34 * 34 - (g.y - sh.y) * (g.y - sh.y), 100).squareRoot()
                if l > can { g.x = sh.x + v.x * can / l; g.z = sh.z + v.z * can / l }
            }
            p[keyPath: paws[k]] = g
        }
    }
}
