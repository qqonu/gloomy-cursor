import Foundation
import simd

enum Clip: String, CaseIterable, Identifiable {
    case idle, walk, run, sit, loading, pawLeft, pawRight, pawBoth, tumble, draw, hang, carry
    var id: String { rawValue }

    var duration: Double {
        switch self {
        case .idle, .sit: 4; case .walk: 0.72; case .run: 0.44; case .loading: 9
        case .pawLeft, .pawRight: 0.5; case .pawBoth: 0.62; case .tumble: 3
        case .draw: 7; case .hang: 2.4; case .carry: 0.76
        }
    }
    var loops: Bool { [.idle, .walk, .run, .sit, .loading, .hang, .carry].contains(self) }
    /// Things it does by itself while nobody moves the mouse.
    static let pastimes: [Clip] = [.draw]

    /// Which way it has to face for the picture to be the one in the reference, if it matters.
    var face: Double? { switch self { case .loading: 40 * DEG; case .tumble: 52 * DEG; case .draw: -54 * DEG; default: nil } }

    /// Floor distance covered by one cycle.
    var stride: Double { self == .run ? 61 : 46 }

    func pose(_ t: Double) -> Pose {
        switch self {
        case .idle: Moves.idle(t); case .walk: Moves.walk(t); case .run: Moves.run(t); case .sit: Moves.sit(t)
        case .loading: Moves.loading(t);  case .hang: Moves.hang(t)
        case .pawLeft: Moves.paw(t, 1); case .pawRight: Moves.paw(t, -1); case .pawBoth: Moves.pawBoth(t)
        case .tumble: Moves.tumble(t)
        case .draw: Moves.draw(t); case .carry: Moves.carry(t)
        }
    }
}

enum Moves {
    /// Distance from the middle of the bear to the spot its paws hit. That spot is the pointer.
    static let reach = 47.0
    /// The longest an arm gets, from the shoulder to the middle of the paw.
    static let arm = 36.0
    static let hitAt = 0.42

    private static func sn(_ x: Double) -> Double { sin(x * 2 * .pi) }
    private static func bump(_ t: Double, _ at: Double, _ w: Double) -> Double { let x = abs(t - at) / w; return x < 1 ? (1 + cos(x * .pi)) / 2 : 0 }
    private static func make(_ f: (inout Pose) -> Void) -> Pose { var p = Pose(); f(&p); return p }

    private static func keys(_ t: Double, _ k: [(Double, Pose)]) -> Pose {
        guard let i = k.lastIndex(where: { $0.0 <= t }) else { return k[0].1 }
        if i == k.count - 1 { return k[i].1 }
        return Pose.lerp(k[i].1, k[i + 1].1, smooth(k[i].0, k[i + 1].0, t))
    }

    static func idle(_ t: Double) -> Pose {
        var p = Pose()
        p.body.y += 0.6 * sn(t * 2); p.bodyR.y += 0.4 * sn(t * 2)
        p.head.y += 1.0 * sn(t * 2 - 0.12); p.headRoll = 2.2 * DEG * sn(t); p.headYaw = 3 * DEG * sn(t + 0.2)
        p.tail = 0.7 * sn(t * 4) * bump(t, 0.35, 0.3)
        p.earL = bump(t, 0.3, 0.035) + bump(t, 0.38, 0.035); p.earR = -bump(t, 0.8, 0.04)
        p.open = 1 - bump(t, 0.62, 0.03) - bump(t, 0.7, 0.03)
        return p
    }

    private static func step(_ ph: Double, _ mid: Double, _ amp: Double, _ lift: Double, _ stance: Double) -> (z: Double, y: Double) {
        let q = ph - floor(ph)
        if q < stance { return (mid + amp * (1 - 2 * q / stance), 0) }
        let s = (q - stance) / (1 - stance)
        return (mid - amp * cos(s * .pi), lift * sin(s * .pi))
    }

    static func walk(_ t: Double) -> Pose {
        var p = Pose()
        let a = step(t, 22, 13, 9, 0.58), b = step(t + 0.5, 22, 13, 9, 0.58), c = step(t + 0.55, -20, 12, 6, 0.58), d = step(t + 0.05, -20, 12, 6, 0.58)
        p.fl = V3(18, 9 + a.y, a.z); p.fr = V3(-18, 9 + b.y, b.z)
        p.bl = V3(14, 9.5 + c.y, c.z); p.br = V3(-14, 9.5 + d.y, d.z)
        p.toeL = V3(1, 3 + c.y * 0.5, -10); p.toeR = V3(-1, 3 + d.y * 0.5, -10)
        p.body.y += 1.5 * sn(t * 2 + 0.1); p.bodyRoll = 5 * DEG * sn(t + 0.05); p.bodyYaw = 5 * DEG * sn(t); p.body.x = 1.5 * sn(t + 0.3)
        p.head.y += 1.8 * sn(t * 2 - 0.05); p.headRoll = 5 * DEG * sn(t + 0.18); p.head.x = 2 * sn(t + 0.25)
        p.tail = sn(t); p.earL = 0.25 * sn(t * 2); p.earR = 0.25 * sn(t * 2)
        return p
    }

    /// The same steps as walking, longer and higher, leaning into it. What the eye should catch is each paw
    /// reaching forward through the air; the push along the floor stays slow and low.
    static func run(_ t: Double) -> Pose {
        var p = Pose()
        let a = step(t, 28, 17, 17, 0.56), b = step(t + 0.5, 28, 17, 17, 0.56), c = step(t + 0.55, -13, 15, 10, 0.56), d = step(t + 0.05, -13, 15, 10, 0.56)
        p.fl = V3(18, 9 + a.y, a.z); p.fr = V3(-18, 9 + b.y, b.z)
        p.bl = V3(14, 9.5 + c.y, c.z); p.br = V3(-14, 9.5 + d.y, d.z)
        p.toeL = V3(1, 3 + c.y * 0.4, -9); p.toeR = V3(-1, 3 + d.y * 0.4, -9)
        p.lift = 1.5 + 1.5 * sn(t * 2 + 0.1); p.body.z += 3; p.bodyPitch = 7 * DEG
        p.bodyRoll = 5 * DEG * sn(t + 0.05); p.bodyYaw = 6 * DEG * sn(t); p.body.x = 1.5 * sn(t + 0.3)
        p.head = V3(1.5 * sn(t + 0.25), 60 + 1.8 * sn(t * 2 - 0.05), 34); p.headPitch = 9 * DEG; p.headRoll = 4 * DEG * sn(t + 0.18)
        p.earL = 0.6 + 0.2 * sn(t * 2); p.earR = -0.6 - 0.2 * sn(t * 2); p.tail = sn(t)
        return p
    }

    /// Sits like a cub: bottom on the floor, front paws planted before it, the face just as when standing.
    static let seated = make { p in
        p.body = V3(0, 27, -12); p.bodyPitch = -34 * DEG; p.bodyR = V3(26, 20, 24); p.tailAt = V3(0, 0.7, -1.0)
        p.head = V3(0, 60, 17)
        p.fl = V3(14, 9, 27); p.fr = V3(-14, 9, 27)
        p.bl = V3(25, 9.5, 0); p.br = V3(-25, 9.5, 0); p.toeL = V3(4, 0, 9); p.toeR = V3(-4, 0, 9)
    }
    /// The same bear with the back straight and the arms free, to hold things.
    static let upright = with(seated) { p in
        p.body = V3(0, 29, -8); p.bodyPitch = -60 * DEG; p.bodyR = Pose().bodyR; p.tailAt = V3(0, 0.95, -0.72)
        p.head = V3(0, 67, 9)
        p.bl = V3(26, 9.5, 8); p.br = V3(-26, 9.5, 8)
    }
    static func sit(_ t: Double) -> Pose {
        var p = seated
        p.bodyR.y += 0.5 * sn(t * 2); p.head.y += 0.9 * sn(t * 2 - 0.1)
        p.headRoll = 3.5 * DEG * sn(t); p.headYaw = 7 * DEG * (bump(t, 0.35, 0.14) - bump(t, 0.75, 0.12))
        p.open = 1 - bump(t, 0.2, 0.03) - bump(t, 0.56, 0.03)
        p.earL = bump(t, 0.5, 0.03); return p
    }
    /// Starts and ends without any jolt at all.
    private static func ease(_ a: Double, _ b: Double, _ x: Double) -> Double { let t = clamp((x - a) / (b - a), 0, 1); return t * t * t * (t * (6 * t - 15) + 10) }

    /// Sitting sideways to us with two cubes: it puts one on top of the other, looks at it, and takes it down again.
    static let base = V3(3, 6.8, 37), cube = V3(6.8, 6.8, 6.8)
    static func loading(_ t: Double) -> Pose {
        var p = with(upright) { $0.head = V3(0, 66, 10); $0.fr = V3(-19, 10, 20); $0.fl = V3(22, 13, 11); $0.bl = V3(27, 9.5, 6); $0.br = V3(-27, 9.5, 6) }
        let floor = base + V3(-16, 0, -1), above = base + V3(0, 14, 0)
        let up = ease(0.1, 0.27, t) * (1 - ease(0.6, 0.77, t)), hold = ease(0.02, 0.1, t) * (1 - ease(0.28, 0.36, t)) + ease(0.52, 0.6, t) * (1 - ease(0.78, 0.86, t))
        // up, across and down onto it, never through it
        p.blocks = 1; p.block0 = mix3(floor, above, up) + V3(-3, 7, 0) * sin(up * .pi)
        p.fr = mix3(p.fr, p.block0 + V3(-10, 3, 2), hold)
        let low = hold * (1 - up); p.bodyPitch += 10 * DEG * hold; p.body.z += 3 * hold; p.head += V3(0, -3, 5) * low; p.headPitch += 5 * DEG * low
        p.head.y += 0.7 * sn(t * 4); p.headRoll = 2.5 * DEG * sn(t * 2); p.tail = 0.6 * sn(t * 9) * (1 - hold)
        p.open = 1 - bump(t, 0.42, 0.015) - bump(t, 0.92, 0.015); return p
    }

    /// A smooth curve through points in time, without stopping at any of them.
    private static func path(_ t: Double, _ k: [(Double, V3)]) -> V3 {
        if t <= k[0].0 { return k[0].1 }
        guard let i = k.firstIndex(where: { $0.0 > t }) else { return k[k.count - 1].1 }
        func slope(_ j: Int) -> V3 { j == 0 || j == k.count - 1 ? V3(0, 0, 0) : (k[j + 1].1 - k[j - 1].1) / (k[j + 1].0 - k[j - 1].0) }
        let a = k[i - 1], b = k[i], h = b.0 - a.0, u = (t - a.0) / h, u2 = u * u, u3 = u2 * u
        let p0: V3 = a.1 * (2 * u3 - 3 * u2 + 1), p1: V3 = b.1 * (3 * u2 - 2 * u3)
        let m0: V3 = slope(i - 1) * (h * (u3 - 2 * u2 + u)), m1: V3 = slope(i) * (h * (u3 - u2))
        return p0 + p1 + m0 + m1
    }

    /// A swipe, the way a bear does it: the paw goes up and out, sweeps down across the pointer with the shoulder
    /// behind it, and follows through to the other side.
    static func paw(_ t: Double, _ s: Double) -> Pose {
        let up = make { p in
            p.body = V3(-4 * s, 35, -12); p.bodyRoll = 9 * DEG * s; p.bodyPitch = -10 * DEG; p.bodyYaw = 12 * DEG * s
            p.head = V3(-7 * s, 67, 19); p.headPitch = 4 * DEG; p.headRoll = 8 * DEG * s; p.headYaw = 10 * DEG * s
        }
        let sweep = make { p in
            p.body = V3(4 * s, 30, -3); p.bodyPitch = 8 * DEG; p.bodyRoll = -7 * DEG * s; p.bodyYaw = -14 * DEG * s
            p.head = V3(3 * s, 59, 30); p.headPitch = 13 * DEG; p.headRoll = -7 * DEG * s; p.headYaw = -9 * DEG * s
        }
        var p = keys(t, [(0, Pose()), (0.25, up), (0.52, sweep), (0.62, sweep), (1, Pose())])
        let home = s > 0 ? Pose().fl : Pose().fr
        let w = path(t, [(0, home), (0.12, V3(33 * s, 25, 25)), (0.26, V3(41 * s, 47, 22)), (0.35, V3(35 * s, 34, 36)), (hitAt, V3(8 * s, 12, 46)), (0.56, V3(-5 * s, 10, 42)), (0.74, V3(8 * s, 13, 34)), (1, home)])
        if s > 0 { p.fl = w } else { p.fr = w }
        return p
    }

    /// Both paws at once, one just after the other, with its bottom staying low.
    static func pawBoth(_ t: Double) -> Pose {
        let back = make { p in p.body = V3(0, 33, -14); p.bodyPitch = -16 * DEG; p.head = V3(0, 66, 14); p.headPitch = 5 * DEG }
        let down = make { p in p.body = V3(0, 29, -3); p.bodyPitch = 12 * DEG; p.head = V3(0, 56, 31); p.headPitch = 15 * DEG }
        var p = keys(t, [(0, Pose()), (0.27, back), (0.5, down), (0.64, down), (1, Pose())])
        func sweep(_ s: Double, _ late: Double, _ home: V3) -> V3 {
            path(t, [(0, home), (0.12 + late, V3(33 * s, 25, 24)), (0.26 + late, V3(40 * s, 45, 21)), (0.35 + late, V3(34 * s, 32, 35)), (hitAt + late, V3(11 * s, 12, 45)), (0.56 + late, V3(8 * s, 9, 43)), (0.7 + late, V3(12 * s, 10, 35)), (1, home)])
        }
        p.fl = sweep(1, 0, Pose().fl); p.fr = sweep(-1, 0.07, Pose().fr); return p
    }

    /// Pushes along what you drag with both front paws together, bottom up, walking with the hind legs.
    static func carry(_ t: Double, going: Double = 1) -> Pose {
        var p = Pose(); let g = going, c = step(t + 0.5, -17, 11, 6, 0.58), d = step(t, -17, 11, 6, 0.58), b = 1.2 * g * sn(t * 2)
        p.body = V3(2.2 * g * sn(t + 0.2), 32 + b, -7); p.bodyPitch = 12 * DEG; p.bodyRoll = 5 * DEG * g * sn(t); p.bodyYaw = 5 * DEG * g * sn(t)
        p.fl = V3(11, 9, 36 + 0.8 * g * sn(t * 2)); p.fr = V3(-11, 9, 36 + 0.8 * g * sn(t * 2 + 0.15))
        p.bl = V3(15, 9.5 + c.y * g, mix(-20, c.z, g)); p.br = V3(-15, 9.5 + d.y * g, mix(-20, d.z, g)); p.toeL = V3(1, 3, -10); p.toeR = V3(-1, 3, -10)
        p.head = V3(2.2 * g * sn(t + 0.1), 57 + 1.2 * g * sn(t * 2 - 0.1), 24); p.headPitch = 13 * DEG; p.headRoll = 3 * DEG * g * sn(t + 0.1)
        p.earL = 0.2; p.earR = -0.2; p.tail = sn(t * 2); return p
    }
    static let push = 38.0

    /// Flat on its tummy, chin on the floor, arms and legs spread.
    static let flat = make { p in
        p.body = V3(0, 21, -15); p.head = V3(0, 36, 21); p.headPitch = 6 * DEG
        p.fl = V3(37, 8.5, 32); p.fr = V3(-37, 8.5, 32)
        p.bl = V3(23, 9, -26); p.br = V3(-23, 9, -26); p.toeL = V3(4, 0, -10); p.toeR = V3(-4, 0, -10)
    }

    /// Shaken about, it sways to one side, then to the other, its legs give way and it flops on its tummy. After a
    /// moment it shakes its head and gets up again.
    static func tumble(_ t: Double) -> Pose {
        func lean(_ s: Double) -> Pose { make { p in
            p.roll = 8 * DEG * s; p.pivotY = 6; p.head.x = 5 * s; p.headRoll = 9 * DEG * s; p.body.x = 2 * s; p.open = 0.55
            p.fl.x = 23; p.fr.x = -23; if s > 0 { p.fr.y = 14 } else { p.fl.y = 14 }; p.earL = 0.4; p.earR = -0.4
        } }
        let give = make { p in p.body.y = 28; p.head = V3(0, 55, 26); p.fl = V3(28, 9, 31); p.fr = V3(-28, 9, 31); p.bl.x = 20; p.br.x = -20; p.open = 0.4; p.earL = -0.5; p.earR = 0.5 }
        let land = with(flat) { $0.body.y -= 2; $0.head.y -= 3; $0.open = 0.1; $0.earL = 0.7; $0.earR = -0.7 }
        let rise = with(give) { $0.open = 1; $0.earL = 0; $0.earR = 0 }
        var p = keys(t, [(0, Pose()), (0.1, lean(1)), (0.22, lean(-1)), (0.31, give), (0.39, land), (0.47, flat), (0.8, flat), (0.9, rise), (1, Pose())])
        p.open = min(p.open, 1 - 0.9 * smooth(0.36, 0.39, t) * (1 - smooth(0.55, 0.6, t)))
        let no = smooth(0.62, 0.65, t) * (1 - smooth(0.75, 0.79, t))
        p.headYaw += 9 * DEG * sn((t - 0.62) * 15) * no; p.head.y += 3 * no; p.tail = 0.6 * sn(t * 8) * smooth(0.6, 0.7, t)
        return p
    }

    /// Hanging with its back to us, as in the picture turned round: stubby arms low on the body, close to it and pointing
    /// up in a Y, and the legs dangling a little.
    static func hang(_ t: Double) -> Pose {
        var p = Pose(); let s = sn(t)
        p.yaw = .pi
        p.body = V3(0, 36, 0); p.bodyPitch = -84 * DEG; p.bodyR = V3(22, 18.5, 24); p.tailAt = V3(0, 1.2, -0.5); p.bodyRoll = 2 * DEG * s
        p.head = V3(0, 73 + 0.7 * sn(t * 2), 4); p.headPitch = 8 * DEG; p.headRoll = -2 * DEG * s
        p.shoulder = 0.48; p.pawR = 8.6; p.fl = V3(35, 55, -1); p.fr = V3(-35, 55, -1)
        p.bl = V3(11.5, 5.5 + 1.5 * s, 7 - 2 * s); p.br = V3(-11.5, 5.5 - 1.5 * s, 7 + 2 * s)
        p.toeL = V3(1, -2, 6); p.toeR = V3(-1, -2, 6); p.footR = 9
        p.tail = 0.6 * sn(t * 2 + 0.2); return p
    }
    /// How high the point it hangs from is: just over its head.
    static let holdY = 127.0

    // MARK: pastimes

    /// Where the tip of the crayon is from the paw that holds it.
    static let tip = V3(-8, -9.5, 9)
    /// The tangle it draws on the floor before it, in figure space: zigzags and loops from one side to the other.
    private static func scrawl(_ k: Double) -> V3 {
        let a = k * 15 * .pi; return V3(-38 + 20 * k + 6 * cos(a) + 2 * sin(k * 23), 0, 39 + 5 * sin(a * 0.8) + 3 * sin(k * 17 + 1))
    }
    static func trail(_ k: Double) -> [V3] { let n = max(1, Int(k * 150)); return (0...n).map { scrawl(k * Double($0) / Double(n)) } }

    /// On all fours, front low, drawing on the floor with a crayon. The body goes along with the paw.
    static func draw(_ t: Double) -> Pose {
        let low = ease(0, 0.1, t) * (1 - ease(0.9, 1, t)), on = ease(0.1, 0.16, t) * (1 - ease(0.84, 0.9, t)), k = clamp((t - 0.17) / 0.66, 0, 1), pen = scrawl(k)
        let along = (pen.x - 6 * cos(k * 15 * .pi) + 28) * 0.5 * on
        let crouch = make { p in
            p.body = V3(0, 31, -7); p.bodyPitch = 12 * DEG; p.head = V3(0, 58, 24); p.headPitch = 13 * DEG
            p.fl = V3(21, 9, 25); p.fr = V3(-21, 10, 26); p.bl = V3(13, 9.5, -22); p.br = V3(-13, 9.5, -22)
        }
        var p = Pose.lerp(seated, crouch, low)
        p.body.x += along; p.head.x += along * 1.2; p.fl.x += max(0, along) * 0.6
        p.fr = mix3(p.fr, pen - tip, on); p.crayon = smooth(0.06, 0.12, t) * (1 - smooth(0.88, 0.94, t)); p.scribble = p.crayon > 0 ? k : 0
        p.headRoll = (4 * DEG + 2 * DEG * sn(t * 3.5)) * on; p.headYaw = -6 * DEG * on; p.tail = 0.8 * sn(t * 9) * on
        p.open = 1 - bump(t, 0.4, 0.02) - bump(t, 0.72, 0.02); return p
    }

    private static func with(_ p: Pose, _ f: (inout Pose) -> Void) -> Pose { var q = p; f(&q); return q }
}
