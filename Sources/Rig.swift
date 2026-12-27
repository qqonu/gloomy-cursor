import Foundation
import CoreGraphics
import simd

typealias V2 = SIMD2<Double>
typealias V3 = SIMD3<Double>
typealias M3 = simd_double3x3
let DEG = Double.pi / 180

func clamp(_ x: Double, _ a: Double, _ b: Double) -> Double { min(max(x, a), b) }
func mix(_ a: Double, _ b: Double, _ t: Double) -> Double { a + (b - a) * t }
func smooth(_ a: Double, _ b: Double, _ x: Double) -> Double { let t = clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t) }
func mix3(_ a: V3, _ b: V3, _ t: Double) -> V3 { a + (b - a) * t }
func wrapAngle(_ a: Double) -> Double { atan2(sin(a), cos(a)) }
func rotX(_ a: Double) -> M3 { M3(rows: [V3(1,0,0), V3(0,cos(a),-sin(a)), V3(0,sin(a),cos(a))]) }
func rotY(_ a: Double) -> M3 { M3(rows: [V3(cos(a),0,sin(a)), V3(0,1,0), V3(-sin(a),0,cos(a))]) }
func rotZ(_ a: Double) -> M3 { M3(rows: [V3(cos(a),-sin(a),0), V3(sin(a),cos(a),0), V3(0,0,1)]) }

/// Every number that describes one instant of the bear. +x is the bear's left, +y up, +z forward.
/// Plain doubles only, so two poses can be blended field by field.
struct Pose {
    // whole figure
    var yaw = 0.0, pitch = 0.0, roll = 0.0, lift = 0.0, pivotY = 30.0, squash = 1.0
    // trunk
    var shoulder = 0.6, pawR = 8.4
    var body = V3(0, 33, -9), bodyR = V3(25.5, 20, 25), bodyPitch = 0.0, bodyRoll = 0.0, bodyYaw = 0.0
    // head
    var head = V3(0, 64, 27), headYaw = 0.0, headPitch = 10 * DEG, headRoll = 0.0
    var earL = 0.0, earR = 0.0
    // paws, in figure space
    var fl = V3(19.5, 9, 28), fr = V3(-19.5, 9, 18), bl = V3(15.5, 9.5, -18), br = V3(-15.5, 9.5, -25)
    var toeL = V3(3, 3, -11), toeR = V3(-3, 3, -11), footR = 8.6
    var tailAt = V3(0, 0.84, -1.08)         // on the trunk, in trunk radii
    var tail = 0.0
    // how far the soft parts trail behind, in figure space
    var swayL = V3(0, 0, 0), swayR = V3(0, 0, 0), swayTail = V3(0, 0, 0)
    // face
    var open = 1.0
    // things it plays with, 0 = not there, 1 = there
    var crayon = 0.0, scribble = 0.0, blocks = 0.0, block0 = V3(0, 0, 0), tumble0 = 0.0

    static let angular: [WritableKeyPath<Pose, Double>] = [\.yaw, \.pitch, \.roll, \.headYaw]

    static let count = MemoryLayout<Pose>.size / 8
    /// Fields from here on are switches and effects: they fade, but never carry momentum.
    static let firstSwitch = MemoryLayout<Pose>.offset(of: \Pose.open)! / 8
    var numbers: [Double] {
        get { withUnsafeBytes(of: self) { Array($0.bindMemory(to: Double.self)) } }
        set { withUnsafeMutableBytes(of: &self) { let q = $0.bindMemory(to: Double.self); for i in 0..<q.count { q[i] = newValue[i] } } }
    }

    static func lerp(_ a: Pose, _ b: Pose, _ t: Double) -> Pose {
        if t >= 1 { return b }
        var out = a, bb = b
        for k in angular { bb[keyPath: k] = a[keyPath: k] + wrapAngle(b[keyPath: k] - a[keyPath: k]) }
        withUnsafeMutableBytes(of: &out) { o in
            withUnsafeBytes(of: &bb) { q in
                let O = o.bindMemory(to: Double.self), Q = q.bindMemory(to: Double.self)
                for i in 0..<O.count { O[i] += (Q[i] - O[i]) * t }
            }
        }
        return out
    }
}

func rgb(_ h: Int, _ a: Double = 1) -> CGColor {
    CGColor(srgbRed: Double(h >> 16 & 255) / 255, green: Double(h >> 8 & 255) / 255, blue: Double(h & 255) / 255, alpha: a)
}

enum Ink {
    static let pink = rgb(0xF5B0C4), cloth = rgb(0xFFFCF6), line = rgb(0x773133), cream = rgb(0xFFFCF6)
}

/// A convex solid. Only its support function matters: that is enough to get an exact silhouette.
struct Solid {
    enum Kind { case blob(V3, M3, V3, Double), limb(V3, Double, V3, Double), cut(V3, M3, V3, Double, Double, Double) }
    var kind: Kind
    /// The farthest surface point along `d`, and whether it belongs to the far end.
    func support(_ d: V3) -> (V3, Bool) {
        switch kind {
        case let .blob(c, r, s, p):
            let l = r.transpose * d, q = p / (p - 1)
            let m = V3(abs(l.x * s.x), abs(l.y * s.y), abs(l.z * s.z))
            let n = pow(pow(m.x, q) + pow(m.y, q) + pow(m.z, q), 1 / q)
            func f(_ i: Int) -> Double { s[i] * (l[i] < 0 ? -1 : 1) * pow(m[i] / max(n, 1e-9), q - 1) }
            return (c + r * V3(f(0), f(1), f(2)), true)
        case let .cut(c, r, s, p, at, way):
            // the part of a blob on one side of z = at: past the cut, the farthest point is on its edge
            let (q, _) = Solid(kind: .blob(c, r, s, p)).support(d), l = r.transpose * (q - c)
            if (l.z - at) * way >= 0 { return (q, true) }
            let e = r.transpose * d, k = pow(max(1 - pow(abs(at / s.z), p), 0), 1 / p), m = SIMD2<Double>(abs(e.x * s.x), abs(e.y * s.y)), h = p / (p - 1)
            let n = max(pow(pow(m.x, h) + pow(m.y, h), 1 / h), 1e-9)
            return (c + r * V3((e.x < 0 ? -1 : 1) * s.x * k * pow(m.x / n, h - 1), (e.y < 0 ? -1 : 1) * s.y * k * pow(m.y / n, h - 1), at), true)
        case let .limb(a, ra, b, rb):
            let da = simd_dot(a, d) + ra, db = simd_dot(b, d) + rb
            return db >= da ? (b + d * rb, true) : (a + d * ra, false)
        }
    }
}

final class BearRig {
    var elev = 22 * DEG
    var lineW = 2.7
    var headOnly = false
    /// What it wears, the same everywhere it is drawn.
    enum Skin: String, CaseIterable { case none, nappy }
    static var skin = Skin.none
    /// The colours of its two cubes: another pair each time it takes them out.
    static let pastels = [0xF4E4CB, 0xC3E2F3, 0xFCE0E9]
    static var pair = 0
    /// A cub is mostly head: how much bigger the head is than the figure space says. Everything is then shown this much
    /// smaller, so the head stays the size it was and the body is the small one.
    static var big = 1.15
    /// How far outside the head the middle of an ear is, at least, seen from behind.
    static var earOut = 1.0
    /// How much lower the back is than the figure space says, half of it.
    static var slim = 4.0
    /// Points per outline. The on-screen bear is small and needs fewer.
    var detail = 84

    private var g: CGContext!
    private var ring = [CGPoint]()
    private var S = 0.0, C = 1.0
    private var view = V3(0, 0, 1)

    private func pt(_ p: V3) -> CGPoint { CGPoint(x: p.x, y: p.y * C - p.z * S) }
    private func depth(_ p: V3) -> Double { p.z * C + p.y * S }

    // MARK: forms
    //
    // It is drawn the way one cuts paper: every part is a whole, clean shape with its own whole outline, and the parts
    // are laid one over another from the farthest to the nearest. A line only ever opens at the root of a limb or an ear,
    // where it grows out of what is under it. Nothing else can leave a line behind.

    private struct Form { var solid: Solid, pts: [CGPoint], path: CGPath, box: CGRect }

    private func form(_ s: Solid) -> Form {
        let pts = (0..<detail).map { i in let k = ring[i]; return pt(s.support(V3(k.x, k.y * C, -k.y * S)).0) }
        let path = CGMutablePath(); path.addLines(between: pts); path.closeSubpath()
        return Form(solid: s, pts: pts, path: path, box: path.boundingBox)
    }

    /// How near the surface of a form is at a point of the picture, if it is there at all.
    private func top(_ f: Form, _ q: CGPoint) -> Double? {
        guard f.box.contains(q) else { return nil }
        switch f.solid.kind {
        case let .cut(c, R, r, p, at, way):
            guard let z = ahead(c, R, r, p, q) else { return nil }
            let c0 = pt(c), X = q.x - c0.x, Y = q.y - c0.y, back = R.transpose, o = back * V3(X, Y * C, -Y * S), d = back * view, t = z - depth(c)
            if (o.z + d.z * t - at) * way >= 0 { return z }
            // past the cut: the flat side, if we look into it
            guard abs(d.z) > 1e-6 else { return nil }
            let u = (at - o.z) / d.z, v = (o + d * u) / r
            return u < t && pow(abs(v.x), p) + pow(abs(v.y), p) + pow(abs(v.z), p) <= 1 ? depth(c) + u : nil
        case let .limb(a, ra, b, rb):
            let A = pt(a), B = pt(b), za = depth(a), zb = depth(b), lx = B.x - A.x, ly = B.y - A.y, l = hypot(lx, ly), r = (ra + rb) / 2
            let dx = q.x - A.x, dy = q.y - A.y
            func ball(_ x: Double, _ y: Double, _ r: Double, _ z: Double) -> Double? { let h = r * r - x * x - y * y; return h < 0 ? nil : z + h.squareRoot() }
            if l < 0.5 { return [ball(dx, dy, ra, za), ball(q.x - B.x, q.y - B.y, rb, zb)].compactMap { $0 }.max() }
            let along = (dx * lx + dy * ly) / l, off = (dx * ly - dy * lx) / l, h2 = r * r - off * off, m = (zb - za) / l
            if h2 < 0 { return nil }
            let at = clamp(along + h2.squareRoot() * m / (1 + m * m).squareRoot(), 0, l), left = h2 - (at - along) * (at - along)
            return left < 0 ? nil : za + m * at + left.squareRoot()
        case let .blob(c, R, r, p): return ahead(c, R, r, p, q)
        }
    }

    private func ahead(_ c: V3, _ R: M3, _ r: V3, _ p: Double, _ q: CGPoint) -> Double? {
        let c0 = pt(c), X = q.x - c0.x, Y = q.y - c0.y, back = R.transpose
        let o = back * V3(X, Y * C, -Y * S) / r, d = back * view / r, far = max(r.x, max(r.y, r.z)) * 1.25
        if p == 2 {
            let A = simd_dot(d, d), B = simd_dot(o, d), K = simd_dot(o, o) - 1, h = B * B - A * K
            return h < 0 ? nil : depth(c) + (h.squareRoot() - B) / A
        }
        // walks in from our side; the sum is convex, so each step lands short of the surface or on it
        var t = far
        for _ in 0..<9 {
            let v = o + d * t; var f = -1.0, g = 0.0
            for i in 0..<3 { let x = abs(v[i]); if x > 1e-9 { let w = p == 2.25 ? x * x.squareRoot().squareRoot() : pow(x, p - 1); f += w * x; g += p * w * (v[i] < 0 ? -1 : 1) * d[i] } }
            if f < 0.002 { return depth(c) + t }
            if g <= 1e-9 { return nil }
            t -= f / g; if t < -far { return nil }
        }
        return depth(c) + t
    }

    /// Draws something that is only partly there yet.
    private func faded(_ a: Double, _ f: () -> Void) {
        if a >= 0.99 { f(); return }
        g.saveGState(); g.setAlpha(a); g.beginTransparencyLayer(auxiliaryInfo: nil); f(); g.endTransparencyLayer(); g.restoreGState()
    }
    private func stroke(_ path: CGPath, _ w: Double, _ c: CGColor) { g.addPath(path); g.setLineWidth(w); g.setStrokeColor(c); g.strokePath() }
    private func fill(_ path: CGPath, _ c: CGColor) { g.addPath(path); g.setFillColor(c); g.fillPath() }
    private func line(_ p: [CGPoint], _ w: Double, _ c: CGColor) {
        guard p.count > 1 else { return }
        g.addLines(between: p); g.setLineWidth(w); g.setStrokeColor(c); g.strokePath()
    }
    /// A whole part: its outline all the way round, and its colour.
    private func whole(_ path: CGPath, _ c: CGColor) { stroke(path, lineW * 2, Ink.line); fill(path, c) }

    /// A part whose outline opens somewhere: `width` tells how much of the line there is at each point of the rim.
    private func open(_ path: CGPath, _ c: CGColor, _ width: (CGPoint) -> Double) {
        var raw = [CGPoint]()
        path.applyWithBlock { e in
            switch e.pointee.type {
            case .moveToPoint, .addLineToPoint: raw.append(e.pointee.points[0])
            case .addQuadCurveToPoint: raw.append(e.pointee.points[1])
            case .addCurveToPoint: raw.append(e.pointee.points[2])
            default: break
            }
        }
        // evenly spaced points, so that the line thins out evenly too
        var p = [CGPoint](); let step = 1.5
        for (i, a) in raw.enumerated() {
            let b = raw[(i + 1) % raw.count], l = hypot(b.x - a.x, b.y - a.y); if l < 0.05 { continue }
            let m = max(1, Int((l / step).rounded())); for j in 0..<m { let u = Double(j) / Double(m); p.append(CGPoint(x: mix(a.x, b.x, u), y: mix(a.y, b.y, u))) }
        }
        let n = p.count; guard n > 8 else { return }
        var area = 0.0; for i in 0..<n { let a = p[i], b = p[(i + 1) % n]; area += a.x * b.y - b.x * a.y }
        let way = area > 0 ? 1.0 : -1.0
        let kind = p.map { width($0) }; var shown = kind.map { $0 > 0.5 }
        // where it opens, a stub too short to say anything is left out
        if let gap = shown.firstIndex(of: false) {
            var run = [Int]()
            for j in 1...n {
                let i = (gap + j) % n
                if kind[i] == 0.75 { run.append(i); continue }
                if !run.isEmpty, Double(run.count) * step < 8, !shown[i] || !shown[(run[0] + n - 1) % n] { for k in run + [(run[0] + n - 1) % n, i] { shown[k] = false } }
                run = []
            }
        }
        guard let gap = shown.firstIndex(of: false) else { whole(path, c); return }
        let nor = (0..<n).map { i -> CGPoint in
            let a = p[(i + n - 2) % n], b = p[(i + 2) % n], l = max(hypot(b.x - a.x, b.y - a.y), 1e-6)
            return CGPoint(x: (b.y - a.y) / l * way, y: (a.x - b.x) / l * way)
        }
        // a line as wide as all the others, with round ends
        fill(path, c)
        var run = [CGPoint]()
        for j in 0...n {
            let i = (gap + j) % n
            if j < n, shown[i] { run.append(CGPoint(x: p[i].x + nor[i].x * lineW / 2, y: p[i].y + nor[i].y * lineW / 2)) } else { if run.count > 3 { line(run, lineW, Ink.line) }; run = [] }
        }
    }

    /// The edges of the paths of this picture, read once: asking CGPath point by point took most of the time.
    private struct Edges { var path: CGPath, box: CGRect, e = [(CGPoint, CGPoint)]() }
    private var known = [ObjectIdentifier: Edges]()
    private func inside(_ path: CGPath, _ q: CGPoint) -> Bool {
        let id = ObjectIdentifier(path)
        if known[id] == nil {
            var k = Edges(path: path, box: path.boundingBox), first = CGPoint.zero, at = CGPoint.zero
            path.applyWithBlock { e in
                let p = e.pointee.points
                func to(_ b: CGPoint) { k.e.append((at, b)); at = b }
                func bend(_ f: (Double) -> CGPoint) { for i in 1...8 { to(f(Double(i) / 8)) } }
                switch e.pointee.type {
                case .moveToPoint: if at != first { to(first) }; first = p[0]; at = first
                case .addLineToPoint: to(p[0])
                case .addQuadCurveToPoint: let a = at, b = p[0], c = p[1]; bend { t in let u = 1 - t; return CGPoint(x: u * u * a.x + 2 * u * t * b.x + t * t * c.x, y: u * u * a.y + 2 * u * t * b.y + t * t * c.y) }
                case .addCurveToPoint: let a = at, b = p[0], c = p[1], d = p[2]; bend { t in let u = 1 - t; return CGPoint(x: u * u * u * a.x + 3 * u * u * t * b.x + 3 * u * t * t * c.x + t * t * t * d.x, y: u * u * u * a.y + 3 * u * u * t * b.y + 3 * u * t * t * c.y + t * t * t * d.y) }
                default: to(first)
                }
            }
            if at != first { k.e.append((at, first)) }
            known[id] = k
        }
        let k = known[id]!; guard k.box.contains(q) else { return false }
        var turns = 0
        for (a, b) in k.e where (a.y <= q.y) != (b.y <= q.y) {
            let side = (b.x - a.x) * (q.y - a.y) - (q.x - a.x) * (b.y - a.y)
            if b.y > a.y { if side > 0 { turns += 1 } } else if side < 0 { turns -= 1 }
        }
        return turns != 0
    }

    // MARK: what goes over what

    private struct Order: Equatable {
        var chestOver = true, bagOver = false, muzzleOver = true, tailOver = false, propsOver = true
        var limbOver = [true, true, true, true]      // over the trunk: left arm, right arm, left leg, right leg
        var raised = [false, false], reach = [false, false]      // an arm before the face, an arm before the things
        var earBehind = [false, false], eye = [true, true]
        var limbs = [0, 1, 2, 3]      // the farthest first
    }
    /// The last orders, the oldest first, each with how much of it is there: a change is spread over a few pictures.
    private var layers = [(order: Order, there: Double)](), seenYaw = 0.0

    // MARK: drawing

    /// Draws around the current origin, which is the point on the floor under the bear. y goes up.
    func draw(_ ctx: CGContext, _ pose: Pose) {
        var p = pose
        g = ctx; known.removeAll(keepingCapacity: true)
        S = sin(elev); C = cos(elev); view = V3(0, S, C)
        if ring.count != detail { ring = (0..<detail).map { let a = Double($0) / Double(detail) * 2 * .pi; return CGPoint(x: cos(a), y: sin(a)) } }
        g.setLineCap(.round); g.setLineJoin(.round)
        let K = headOnly ? 1 : Self.big; lineW = 2.7 * K

        let R = rotY(p.yaw) * rotX(p.pitch) * rotZ(p.roll)
        let sq = M3(diagonal: V3(1 / sqrt(p.squash), p.squash, 1 / sqrt(p.squash))), piv = V3(0, p.pivotY, 0)
        func W(_ v: V3) -> V3 { var o = sq * (R * (v - piv) + piv); o.y += p.lift; return o }

        // trunk
        let bodyM = rotY(p.bodyYaw) * rotX(p.bodyPitch) * rotZ(p.bodyRoll), bM = R * bodyM
        // A slim back: the trunk is lower at the top, just as wide, and its belly, arms and legs stay where they were.
        let slim = headOnly ? 0 : Self.slim * smooth(0.48, 0.6, p.shoulder)
        p.body -= bodyM * V3(0, slim, 0); p.bodyR.y -= slim
        let bc = W(p.body)
        func B(_ v: V3) -> V3 { W(p.body + bodyM * v) }
        let body = form(Solid(kind: .blob(bc, bM, p.bodyR, 2.25)))
        let tail = form(Solid(kind: .blob(B(V3(p.tail * 5, 0, 0) + p.tailAt * p.bodyR) + R * p.swayTail, M3(1), V3(repeating: 5.6), 2)))

        // The nappy: a soft bag round the back of the trunk, a little wider than it, that trails behind. The trunk comes
        // out of it as a piece of its own, so where they meet there is one line and no more.
        let clothed = !headOnly && Self.skin != .none
        let ahead = simd_dot(R * V3(0, 0, 1), view)
        // It sits low, on the hips, and leaves the tummy and the back bare: a wide puffy bag with a soft bulge round each leg.
        let hang = smooth(0.6, 0.48, p.shoulder)
        let bag = V3(p.bodyR.x * mix(1.17, 1.24, hang), p.bodyR.y * mix(1.12, 1.24, hang), p.bodyR.z * 1.13), waist = p.bodyR.z * mix(-0.16, -0.1, hang)
        let bagC = B(V3(0, 0, -p.bodyR.z * 0.05)) + R * p.swayTail * 0.45
        let cloth = clothed ? form(Solid(kind: .cut(bagC, bM, bag, 2.25, waist, -1))) : nil
        let chest = clothed ? form(Solid(kind: .cut(bc, bM, p.bodyR, 2.25, waist, 1))) : body
        // Everything white is one shape: the bag, the soft roll at the top and the two bulges.
        var frill = [CGPath]()
        if clothed {
            // the elastic: a fat soft roll that stands out from the back
            let z0 = waist - 3.4, k = pow(max(1 - pow(abs(z0 / bag.z), 2.25), 0), 1 / 2.25)
            frill = [form(Solid(kind: .blob(bagC + bM * V3(0, 0, z0), bM, V3(bag.x * k + 1.8, bag.y * k + 1.8, 5.4), 2.4))).path]
            for (s, foot) in [(1.0, p.bl), (-1.0, p.br)] {
                // each goes a little way with its leg
                let hip = bagC + bM * V3(mix(12, 13, hang) * s, -p.bodyR.y * mix(0.42, 0.1, hang), -p.bodyR.z * mix(0.5, 0.66, hang))
                frill.append(form(Solid(kind: .blob(mix3(hip, W(foot), 0.22), bM, V3(14.5, 13.5, 13), 2))).path)
            }
        }

        // head: tipped back towards the viewer so the face reads as in the drawing, and turned a little less than the
        // body, which keeps both eyes in sight at three quarters
        let hc = W(p.head + V3(0, 29 * (K - 1), 0)), turned = -0.45 * sin(2 * p.yaw) * max(0, cos(p.pitch))
        let hM = rotX(-elev * 0.62) * R * rotY(p.headYaw * (1 - 0.7 * abs(sin(2 * p.yaw))) + turned) * rotX(p.headPitch) * rotZ(p.headRoll)
        let hr = V3(41.2, 31.6, 34) * K, hp = 2.25
        func H(_ v: V3) -> V3 { hc + hM * (v * K) }
        let head = form(Solid(kind: .blob(hc, hM, hr, hp))), facing = simd_dot(hM * V3(0, 0, 1), view)
        var ears = [(Form, V3)]()
        // Seen from behind at three quarters the head would swallow the ear on the near side: it always shows as much of
        // it as when seen straight from behind.
        func show(_ c: V3, _ side: Double) -> V3 {
            let w = smooth(0.05, -0.3, facing) * (1 - smooth(0.74, 0.95, simd_dot(hM * V3(side, 0, 0), view)))
            guard w > 0 else { return c }
            let o = CGPoint(x: head.box.midX, y: head.box.midY), q = pt(c), dx = q.x - o.x, dy = q.y - o.y, l = max(hypot(dx, dy), 1e-6)
            var edge = 0.0
            for i in head.pts.indices {
                let a = head.pts[i], b = head.pts[(i + 1) % head.pts.count], ax = a.x - o.x, ay = a.y - o.y, ex = b.x - a.x, ey = b.y - a.y, d = dx * ey - dy * ex
                if abs(d) > 1e-9 { let u = (ax * ey - ay * ex) / d, v = (ax * dy - ay * dx) / d; if u > 0, v >= 0, v <= 1 { edge = max(edge, u * l) } }
            }
            let more = max(0, edge + Self.earOut * K - l) * w
            return c + V3(dx / l * more, dy / l * more * C, -dy / l * more * S)
        }
        for (side, e, sway) in [(1.0, p.earL, p.swayL), (-1.0, p.earR, p.swayR)] {
            // from the side the far one shows a little ahead, not as a sliver along the near one
            let apart = 10 * smooth(0.6, 0.95, -simd_dot(hM * V3(side, 0, 0), view))
            // and the near one sits up on the back of the head
            let up = smooth(0.6, 0.95, simd_dot(hM * V3(side, 0, 0), view))
            let c = H(V3((30.5 + e * 3) * side, 27 + 4 * up - abs(e) * 5, -13 - 3 * up + apart)) + R * sway
            ears.append((form(Solid(kind: .blob(show(c, side), hM, V3(11.2, 11.2 * (1 - abs(e) * 0.12), 11) * K, 2))), show(c, side)))
        }
        let snub = -7.5 * sin(2 * atan2((hM * V3(0, 0, 1)).x, max(facing, 0)))
        let muzzle = form(Solid(kind: .blob(H(V3(snub, -11, 35.5)), hM, V3(16.2, 10.6, 10.8) * K, 2.25)))
        let nose = form(Solid(kind: .blob(H(V3(snub, -5.2, 44.8)), hM, V3(3.7, 2.1, 2.2) * K, 2)))

        // limbs. A bear cub's arms are short: whatever a gesture asks for, they never stretch.
        struct Limb { var root: V3, end: V3, tip: V3, r0: Double, r1: Double, forms: [Form], path: CGPath }
        var limbs = [Limb]()
        for (s, foot) in [(1.0, p.fl), (-1.0, p.fr)] {
            let sh = B(V3(15 * s, slim - 3, p.bodyR.z * p.shoulder)), far = W(foot) - sh, l = simd_length(far)
            let f = sh + far * (l > Moves.arm - 3 ? (Moves.arm - 3 * exp(-(l - Moves.arm + 3) / 3)) / l : 1)
            let a = form(Solid(kind: .limb(sh, min(8.6, p.pawR), f, p.pawR)))
            limbs.append(Limb(root: sh, end: f, tip: f, r0: min(8.6, p.pawR), r1: p.pawR, forms: [a], path: a.path))
        }
        for (s, foot, toe) in [(1.0, p.bl, p.toeL), (-1.0, p.br, p.toeR)] {
            // dressed, the leg comes out of the cloth partway down
            let hip = B(V3(11.5 * s, slim - 4, -p.bodyR.z * 0.34)), f = W(foot), t = W(foot + toe), top = clothed ? mix3(hip, f, 0.45) : hip, r = clothed ? p.footR - 0.15 : 9.8
            let a = form(Solid(kind: .limb(top, r, f, p.footR - 0.15))), b = form(Solid(kind: .limb(f, p.footR, t, p.footR * 0.94)))
            limbs.append(Limb(root: top, end: f, tip: t, r0: r, r1: p.footR, forms: [a, b], path: a.path.union(b.path)))
        }
        func near(_ i: Int, _ q: CGPoint) -> Double? { limbs[i].forms.compactMap { top($0, q) }.max() }

        // things
        struct Thing { var form: Form; var at: V3; var color: CGColor; var extra: () -> Void }
        var things = [Thing]()
        if !headOnly, p.blocks > 0.02 {
            func add(_ s: Solid, _ at: V3, _ c: Int, _ extra: @escaping () -> Void) { things.append(Thing(form: form(s), at: at, color: rgb(c), extra: extra)) }
            func box(_ c: V3, _ size: V3, _ turn: Double, _ yaw: Double, _ col: Int) {
                let M = R * rotY(yaw) * rotX(turn), w = W(c)
                add(Solid(kind: .blob(w, M, size, 9)), w, col) { [self] in
                    // the three edges that meet at the corner nearest to us
                    func sg(_ a: V3) -> Double { simd_dot(M * a, view) < 0 ? -1 : 1 }
                    let n = V3(sg(V3(1, 0, 0)), sg(V3(0, 1, 0)), sg(V3(0, 0, 1)))
                    func v(_ q: V3) -> CGPoint { pt(w + M * (q * size * 0.93)) }
                    for q in [V3(-n.x, n.y, n.z), V3(n.x, -n.y, n.z), V3(n.x, n.y, -n.z)] { line([v(n), v(q)], 1.5, Ink.line) }
                }
            }
            let c = Self.pastels
            box(Moves.base, Moves.cube, 0, 0.12, c[(Self.pair + 1) % 3]); box(p.block0, Moves.cube, p.tumble0, -0.1, c[Self.pair % 3])
            things.sort { depth($0.at) < depth($1.at) }
        }

        // What is over what. Each choice has to change clearly before it is taken back, so nothing flickers.
        let last = layers.last?.order
        func over(_ v: Double, _ slack: Double, _ was: Bool?) -> Bool { was == nil ? v > 0 : v > (was! ? -slack : slack) }
        var o = Order(), room = 0.0
        // the head is always over the body, or it looks hunchbacked; but from behind the nappy, nearer to us, is over the head
        o.bagOver = clothed && over(depth(bc) - depth(hc) - 16 * smooth(-0.5, -0.1, facing) - 2, 4, last?.bagOver)
        o.chestOver = over(simd_dot(bM * V3(0, 0, 1), view) + 0.2, 0.06, last?.chestOver)
        o.muzzleOver = over(facing - 0.3, 0.04, last?.muzzleOver)
        o.tailOver = over(simd_dot(bM * simd_normalize(p.tailAt), view) + 0.1, 0.05, last?.tailOver)
        for i in 0..<2 { let s = i == 0 ? 1.0 : -1.0; o.earBehind[i] = over(0.72 - simd_dot(hM * V3(s, 0, 0), view), 0.04, last?.earBehind[i]) }
        do {
            // both eyes are always there until it is seen right from the side; the far one gets narrower between muzzle and edge
            let to = (hM * V3(0, 0, 1)).x < 0 ? -1.0 : 1.0, i = to < 0 ? 1 : 0, y = pt(H(V3(0, -6.3, 30))).y
            o.eye[i] = over(0.7 - abs((hM * V3(0, 0, 1)).x), 0.03, last?.eye[i]); room = rim(head, y, to) - (muzzle.box.midX * to + muzzle.box.width / 2) - lineW
        }
        // seen from behind, or hanging, the arms are behind the trunk, all of them and at once
        let tucked = p.shoulder < 0.585 || ahead < -0.12
        for i in 0..<4 where !headOnly {
            let l = limbs[i]; var sum = 0.0, n = 0.0
            for u in [0.4, 0.6, 0.8, 1] {
                let q = pt(mix3(l.root, l.end, u)); guard let a = near(i, q), let b = [top(body, q), cloth.flatMap { top($0, q) }].compactMap({ $0 }).max() else { continue }
                sum += clamp(a - b, -14, 14); n += 1
            }
            if clothed, i > 1 {
                // dressed, only the foot may come before the cloth
                sum = 0; n = 0
                for u in [0, 0.5, 1.0] { let q = pt(mix3(l.end, l.tip, u)); guard let a = near(i, q), let b = [top(body, q), cloth.flatMap { top($0, q) }].compactMap({ $0 }).max() else { continue }; sum += a - b - 9 - 1.5 * slim; n += 1 }
                if n == 0 { n = 1; sum = -5 }
                // on all fours with its back to us, the cloth covers the feet
                if ahead < 0, (i == 2 ? p.toeL : p.toeR).z < 0 { n = 1; sum = -14 }
            }
            let v = (n > 0 ? sum / n : clamp(depth(mix3(l.root, l.end, 0.5)) - depth(bc), -14, 14)) + (i < 2 ? 8 * ahead : 0)
            o.limbOver[i] = over(v, 2.5, last?.limbOver[i]) && !(i < 2 && tucked)
        }
        func reach(_ i: Int) -> Double { depth(i < 2 ? limbs[i].end : mix3(limbs[i].end, limbs[i].tip, 0.5)) }
        o.limbs = last?.limbs ?? [0, 1, 2, 3].sorted { reach($0) < reach($1) }
        for _ in 0..<3 { for k in 0..<3 where reach(o.limbs[k]) > reach(o.limbs[k + 1]) + 4 && limbs[o.limbs[k]].path.boundingBox.intersects(limbs[o.limbs[k + 1]].path.boundingBox) { o.limbs.swapAt(k, k + 1) } }
        for i in 0..<2 {
            let f = limbs[i].end, q = pt(f)
            o.raised[i] = over(depth(f) - max(top(head, q) ?? depth(hc) + 26, top(muzzle, q) ?? -1e9) - 3.5, 1.5, last?.raised[i]) && !tucked
            let t = things.filter { $0.form.box.insetBy(dx: -6, dy: -6).contains(q) }.map { depth($0.at) }.max()
            o.reach[i] = t.map { over(depth(f) - $0, 1.5, last?.reach[i]) } ?? false
        }
        if let t = things.first { o.propsOver = over(depth(t.at) - depth(bc), 4, last?.propsOver) }

        // MARK: the parts

        /// The outline of a limb opens at its root, where it grows out of `skin`.
        func limb(_ i: Int, from u: Double = 0, _ skin: [CGPath], past laid: [CGPath] = []) {
            let l = limbs[i], a = pt(mix3(l.root, l.end, u)), e = pt(l.end), t = pt(l.tip), path = u > 0 ? form(Solid(kind: .limb(mix3(l.root, l.end, u), mix(l.r0, l.r1, u), l.end, l.r1))).path : l.path
            let far = hypot(t.x - a.x, t.y - a.y) > hypot(e.x - a.x, e.y - a.y) ? t : e, long = hypot(far.x - a.x, far.y - a.y)
            // pointing at us, the paw hides the root and is a whole ring
            let k = smooth(0.35 * l.r1, 1.2 * l.r1, long)
            if i == 1, p.crayon > 0.01 {
                // held in the paw, tip down
                let q = l.end, a = q + R * Moves.tip, b = q + (R * V3(-9, 9, 4)) * p.crayon
                whole(form(Solid(kind: .limb(b, 4 * p.crayon, a, 0.6 + 2 * p.crayon))).path, rgb(0xE2474B))
            }
            if skin.isEmpty || k == 0 { whole(path, Ink.pink); return }
            let dx = (far.x - a.x) / max(long, 1e-6), dy = (far.y - a.y) / max(long, 1e-6), r = l.r0
            // the thigh leaves out its line where an arm draws one right beside it
            let arms = i > 1 ? o.limbs.filter { $0 < 2 && o.limbOver[$0] }.map { limbs[$0].path.copy(strokingWithWidth: lineW * 4, lineCap: .round, lineJoin: .round, miterLimit: 1) } : []
            open(path, Ink.pink) { q in
                guard skin.contains(where: { inside($0, q) }), !laid.contains(where: { inside($0, q) }) else { return 1 }
                let s = (q.x - a.x) * dx + (q.y - a.y) * dy
                // a thigh is one with the body: only the foot is drawn on it
                return s < mix(-r - 1, i > 1 ? long - 0.2 * l.r1 : 0.35 * r, k) || arms.contains { inside($0, q) } ? 0 : 0.75
            }
        }
        /// From where along an arm it comes out before the head.
        func out(_ i: Int) -> Double? {
            func free(_ u: Double) -> Bool { let q = pt(mix3(limbs[i].root, limbs[i].end, u)); guard let h = top(head, q) else { return true }; return (near(i, q) ?? -1e9) > h }
            guard free(1) else { return nil }
            var a = 1.0; while a > 0.01, free(a - 0.1) { a -= 0.1 }
            if a <= 0.01 { return 0 }
            var b = a - 0.1; for _ in 0..<4 { let m = (a + b) / 2; if free(m) { a = m } else { b = m } }
            return a
        }

        func face(_ o: Order) {
            // while an order fades away the head may have turned a lot: no face shows through its back
            let muzzleOver = o.muzzleOver ? facing > 0.1 : facing > 0.55
            func snout() { whole(muzzle.path, Ink.cream); fill(nose.path, Ink.line); stroke(nose.path, 0.6, Ink.line) }
            if !muzzleOver { if facing > -0.25 { snout() } else { fill(nose.path, Ink.line); whole(muzzle.path, Ink.cream) } }
            for i in 0..<2 where o.earBehind[i] { whole(ears[i].0.path, Ink.pink); fold(ears[i].1, hM, i == 0 ? 1 : -1, K) }
            whole(head.path, Ink.pink)
            for i in 0..<2 where !o.earBehind[i] {
                let (ear, c) = ears[i], m = pt(c), z = pt(H(V3(0, 8, 0))), l = max(hypot(m.x - z.x, m.y - z.y), 1e-6), up = CGPoint(x: (m.x - z.x) / l, y: (m.y - z.y) / l)
                open(ear.path, Ink.pink) { q in
                    guard inside(head.path, q) else { return 1 }
                    // it runs a little way into the head, and further when the whole ear lies on it
                    let d = head.pts.lazy.map { hypot($0.x - q.x, $0.y - q.y) }.min()!, r = max(hypot(q.x - m.x, q.y - m.y), 1e-6), a = ((q.x - m.x) * up.x + (q.y - m.y) * up.y) / r
                    return d < 3 * K || a > -0.35 ? 1 : 0
                }
            }
            eyes(p, hc, hM, hr, hp, head, o.eye, room, K)
            if muzzleOver { snout() }
        }
        func tailUp(_ o: Order) -> Bool { let v = simd_dot(bM * simd_normalize(p.tailAt), view) + 0.1; return o.tailOver ? v > -0.25 : v > 0.25 }
        func trunk(_ o: Order) {
            let tailOver = tailUp(o)
            if !tailOver { whole(tail.path, Ink.pink) }
            for i in o.limbs where !o.limbOver[i] || clothed && i > 1 || i < 2 && tucked { limb(i, from: i < 2 ? 0.97 * smooth(0.6, 0.48, p.shoulder) : 0, []) }   // hanging, only the paws peep out
        }
        func torso(_ o: Order) {
            whole(body.path, Ink.pink)
            if !o.bagOver { clothes(o) }
            var laid = [CGPath]()
            for i in o.limbs where o.limbOver[i] && !(i < 2 && tucked) && !(o.bagOver && i > 1) { over(i, o, &laid) }
        }
        func over(_ i: Int, _ o: Order, _ laid: inout [CGPath]) {
            if clothed, i > 1 { whole(limbs[i].forms[1].path, Ink.pink) } else { limb(i, from: clothed ? 0.12 : 0, clothed ? (o.chestOver ? [chest.path] : []) : [body.path], past: laid) }
            laid.append(clothed && i > 1 ? limbs[i].forms[1].path : limbs[i].path)
        }
        func clothes(_ o: Order) {
            if let cloth {
                let all = [cloth.path] + frill, front = o.chestOver && !o.bagOver
                if !front, !o.bagOver { whole(chest.path, Ink.pink) }
                for q in all { stroke(q, lineW * 2, Ink.line) }
                for q in all { fill(q, Ink.cloth) }
                if front { whole(chest.path, Ink.pink) }
            }
            if tailUp(o) { whole(tail.path, Ink.pink) }
        }
        func props() { faded(p.blocks) { for t in things { whole(t.form.path, t.color); t.extra() } } }
        func figure(_ o: Order) {
            if headOnly { face(o); return }
            if !things.isEmpty, !o.propsOver { props() }
            trunk(o); torso(o); face(o)
            if o.bagOver { clothes(o); var laid = [CGPath](); for i in o.limbs where i > 1 && o.limbOver[i] { over(i, o, &laid) } }
            func arm(_ i: Int) { if let u = out(i) { limb(i, from: u, [body.path] + (u > 0 ? [head.path] : [])) } }
            do { for i in o.limbs where i < 2 && o.raised[i] && !tucked { arm(i) } }
            if !things.isEmpty, o.propsOver { 
                props()
                for i in o.limbs where i < 2 && o.reach[i] {
                    if o.raised[i] { arm(i); continue }
                    // over the things, but still under the chin
                    var chin = head.path.union(head.path.copy(strokingWithWidth: lineW * 2, lineCap: .round, lineJoin: .round, miterLimit: 1))
                    if o.muzzleOver { chin = chin.union(muzzle.path.union(muzzle.path.copy(strokingWithWidth: lineW * 2, lineCap: .round, lineJoin: .round, miterLimit: 1))) }
                    g.saveGState(); g.addRect(CGRect(x: -400, y: -400, width: 800, height: 800)); g.addPath(chin); g.clip(using: .evenOdd)
                    limb(i, from: clothed ? 0.12 : 0, clothed ? (o.chestOver ? [chest.path] : []) : [body.path]); g.restoreGState()
                }
            }
        }

        // what it draws lies on the floor, under everything
        if p.crayon > 0.01, p.scribble > 0.004 { faded(p.crayon) { line(Moves.trail(p.scribble).map { pt(W($0)) }, 2, rgb(0xE2474B)) } }

        // turning fast, the turn itself hides the change, and a see-through bear would not
        let pace = abs(wrapAngle(p.yaw - seenYaw)) > 0.05 ? 1 : 1.0 / 3; seenYaw = p.yaw
        for i in layers.indices { layers[i].there = min(1, layers[i].there + pace) }
        if last != o { layers.append((o, last == nil ? 1 : pace)) }
        if let k = layers.lastIndex(where: { $0.there >= 0.999 }) { layers.removeFirst(k) }
        if layers.count > 4 { layers.remove(at: 1) }
        if layers.count == 1 { figure(layers[0].order); return }
        // a true mix of the drawings, so that the edges they share stay exactly as they are
        g.beginTransparencyLayer(auxiliaryInfo: nil)
        var left = 1.0
        for (i, l) in layers.enumerated().reversed() {
            let w = i == 0 ? left : left * l.there; left -= w
            g.saveGState(); g.setAlpha(w); g.setBlendMode(.plusLighter); g.beginTransparencyLayer(auxiliaryInfo: nil)
            g.setAlpha(1); g.setBlendMode(.normal); figure(l.order)
            g.endTransparencyLayer(); g.restoreGState()
        }
        g.endTransparencyLayer()
    }

    /// The fold inside the ear, lying on the ear itself so that it turns with it.
    private func fold(_ c: V3, _ M: M3, _ side: Double, _ K: Double) {
        let n = simd_normalize(V3(side * 0.34, 0.26, 0.9)), vis = smooth(0.25, 0.55, simd_dot(M * n, view))
        guard vis > 0.7 else { return }
        let u = simd_normalize(V3(-side * 0.75, -0.65, 0.35)), v = simd_cross(u, n) * side
        // it shortens as the ear turns away, always as wide
        line((0...10).map { i in
            let t = 0.5 + (Double(i) / 10 - 0.5) * vis, a = -3.6 + 8.8 * t, b = 3.4 * (1 - pow(2 * t - 1, 2)) - 0.6
            let o: V3 = simd_normalize(n * 9 + u * a + v * b) * 10.4 * K
            return pt(c + M * o)
        }, lineW * 0.95, Ink.line)
    }

    /// A point of a solid's front, seen from its own axis, and its normal.
    private func surface(_ x: Double, _ y: Double, _ c: V3, _ M: M3, _ r: V3, _ p: Double) -> (V3, Double) {
        let a = pow(abs(x / r.x), p), b = pow(abs(y / r.y), p), z = pow(max(1 - a - b, 0.0001), 1 / p)
        func s(_ v: Double) -> Double { v < 0 ? -1 : 1 }
        let n = simd_normalize(V3(s(x) * pow(abs(x / r.x), p - 1) / r.x, s(y) * pow(abs(y / r.y), p - 1) / r.y, pow(z, p - 1) / r.z))
        return (c + M * V3(x, y, z * r.z), simd_dot(M * n, view))
    }

    /// How far a form gets to one side at some height, its line left out.
    private func rim(_ f: Form, _ y: Double, _ to: Double) -> Double {
        func at(_ y: Double) -> Double {
            var best = -1e9
            for i in f.pts.indices { let a = f.pts[i], b = f.pts[(i + 1) % f.pts.count]; if (a.y <= y) != (b.y <= y) { best = max(best, (a.x + (b.x - a.x) * (y - a.y) / (b.y - a.y)) * to) } }
            return best > -1e8 ? best : f.box.midX * to
        }
        return min(at(y - 6), at(y + 6))
    }

    /// Where the eyes were last drawn, measured on the head itself. For the checks.
    private(set) var eyesAt = [V2?](repeating: nil, count: 2)

    /// Flat ovals fixed to the head: they only move when it does. They get narrower as they turn away but never bend or skew.
    private func eyes(_ p: Pose, _ c: V3, _ M: M3, _ r: V3, _ pw: Double, _ head: Form, _ shows: [Bool], _ room: Double, _ K: Double) {
        let f = M * V3(0, 0, 1), facing = simd_dot(f, view), side2 = f.x * f.x, toRight = f.x
        let o = pt(c), u3 = pt(c + M * V3(0, 1, 0)); var up = CGPoint(x: u3.x - o.x, y: u3.y - o.y)
        let m = hypot(up.x, up.y); up = m > 0.2 ? CGPoint(x: up.x / m, y: up.y / m) : CGPoint(x: 0, y: 1)
        let right = CGPoint(x: up.y, y: -up.x)
        let lid = p.open, drawn = lid <= 0.22
        eyesAt = [nil, nil]
        for side in [1.0, -1.0] {
            // seen from the side, the near eye sits farther back and the far one comes in
            let near = side * toRight < 0
            var x0 = (28.8 + (near ? 4.2 + 4 * side2 : -4.5) * side2) * side * K
            var (q, n) = surface(x0, -6.3 * K, c, M, r, pw), most = 4.5 * K
            if !near {
                // the far one is always whole: as wide as the gap between the muzzle and the edge lets it be
                if !shows[side > 0 ? 0 : 1] { continue }
                let to = toRight < 0 ? -1.0 : 1.0, edge = rim(head, pt(q).y, to)
                // seen from the front neither is the far one yet
                let far = smooth(0.02, 0.24, abs(toRight))
                most = mix(4.5 * K, clamp((room - 2) / 2, 2.7 * K, 4.5 * K), far)
                func fits(_ x: Double) -> Bool { edge - pt(surface(x, -6.3 * K, c, M, r, pw).0).x * to > most + 1.6 }
                if !fits(x0) {
                    // exactly as far in as it takes, so that it glides and never steps
                    var bad = x0, good = x0 - 20 * side * K
                    for _ in 0..<12 { let m = (bad + good) / 2; if fits(m) { good = m } else { bad = m } }
                    x0 = mix(x0, good, far); (q, n) = surface(x0, -6.3 * K, c, M, r, pw)
                }
            }
            let e = pt(q); eyesAt[side > 0 ? 0 : 1] = V2(x0, -6.3)
            if drawn {
                // wide shapes shrink as they reach the edge, so they always fit whole and never get cut
                let seen = smooth(0.16, 0.36, n) * smooth(-0.4, -0.15, facing) ; guard seen > 0.01 else { continue }
                let w = min(clamp(n * 1.3 - 0.06, 0.3, 1), near ? 1 : most / 4.2 / K), ink = Ink.line.copy(alpha: seen)!
                func at(_ x: Double, _ y: Double) -> CGPoint { let y = y * (0.55 + 0.45 * w), x = x * K; return CGPoint(x: e.x + right.x * x * w + up.x * y, y: e.y + right.y * x * w + up.y * y) }
                line([at(-4.2, 0), at(4.2, 0)], 3.2 * K, ink)
            } else {
                let seen = smooth(-0.02, 0.2, n) * smooth(-0.4, -0.15, facing); guard seen > 0.12 else { continue }
                let w = (0.6 + 0.4 * clamp(n, 0, 1)) * seen, h = 8.6 * K * clamp(lid, 0, 1.15) * smooth(0.05, 0.55, seen)   // going out of sight it shrinks whole, it never becomes a line
                g.saveGState(); g.addPath(head.path); g.clip()
                g.addLines(between: (0..<48).map { i in
                    // an oval with full, soft ends
                    let a = Double(i) / 48 * 2 * .pi, u = cos(a), v = sin(a)
                    let x = (u < 0 ? -1 : 1) * pow(abs(u), 0.72) * min(4.5 * K * w, most), y = (v < 0 ? -1 : 1) * pow(abs(v), 0.72) * h
                    return CGPoint(x: e.x + right.x * x + up.x * y, y: e.y + right.y * x + up.y * y)
                }); g.closePath(); g.setFillColor(Ink.line); g.fillPath()
                g.restoreGState()
            }
        }
    }
}

/// Ears and tail are soft: they trail behind whatever they hang from and settle with a small bounce.
struct Flow {
    private struct Spring {
        var x = V3(0, 0, 0), v = V3(0, 0, 0)
        mutating func step(_ to: V3, _ w: Double, _ z: Double, _ dt: Double) {
            let pull: V3 = (to - x) * (w * w), drag: V3 = v * (2 * z * w)
            v += (pull - drag) * dt; x += v * dt
        }
    }
    private var l = Spring(), r = Spring(), t = Spring(), own = Spring(), head: V3?, trunk = V3(0, 0, 0), hv = V3(0, 0, 0), tv = V3(0, 0, 0)

    /// `going` is the bear's own speed over the floor seen from itself (z forward), `turning` its yaw rate.
    mutating func step(_ p: inout Pose, going: V3 = V3(0, 0, 0), turning: Double = 0, _ dt: Double) {
        let dt = clamp(dt, 1e-4, 0.08), k = 1 - exp(-dt / 0.03)
        if let h = head {
            let a: V3 = (p.head - h) / dt, b: V3 = (p.body - trunk) / dt
            hv += (a - hv) * k; tv += (b - tv) * k
        }
        head = p.head; trunk = p.body
        func lag(_ v: V3, _ most: Double) -> V3 { let v = v * V3(1, 3.2, 1); return v * (-most / (simd_length(v) + 330)) }
        func at(_ o: V3) -> V3 { going + V3(turning * o.z, 0, -turning * o.x) }
        let a = lag(hv + at(V3(30, 0, 14)), 7), b = lag(hv + at(V3(-30, 0, 14)), 7), c = lag(tv + at(V3(0, 0, -36)), 6)
        let e = V3(p.earL, p.earR, p.tail), n = max(1, Int((dt / 0.006).rounded(.up))), h = dt / Double(n)
        if own.x == V3(0, 0, 0), own.v == V3(0, 0, 0) { own.x = e }
        for _ in 0..<n { l.step(a, 15, 0.34, h); r.step(b, 14.3, 0.34, h); t.step(c, 17, 0.3, h); own.step(e, 24, 0.42, h) }
        p.swayL += l.x; p.swayR += r.x; p.swayTail += t.x
        p.earL = own.x.x; p.earR = own.x.y; p.tail = own.x.z
    }
}
