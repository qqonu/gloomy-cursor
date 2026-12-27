import SwiftUI
import simd

private let candy = Color(red: 1, green: 0.86, blue: 0.905)
private let ink = Color(cgColor: Ink.line), rose = Color(red: 0.83, green: 0.23, blue: 0.45), dim = Color(red: 0.55, green: 0.31, blue: 0.35)
/// Chunky and round, like the lettering of a sticker.
private func title(_ s: CGFloat) -> Font { .custom("Arial Rounded MT Bold", size: s) }
private func text(_ s: CGFloat) -> Font { .custom("HiraMaruProN-W4", size: s) }

struct Knobs {
    var scale: Double, visible: Bool, marker: Marker, color: DotColor, skin: BearRig.Skin
    var setScale: (Double) -> Void, setVisible: (Bool) -> Void, setMarker: (Marker) -> Void, setColor: (DotColor) -> Void, setSkin: (BearRig.Skin) -> Void, setLang: (Lang) -> Void, quit: () -> Void
}

/// One thing the bear does, in a word or two.
private struct Note: Identifiable {
    var clip: Clip, name: String, still: Double
    var id: String { clip.id }
}
private var notes: [Note] { [
    Note(clip: .pawRight, name: say("Pata derecha", "Right paw"), still: 0.27),
    Note(clip: .pawLeft, name: say("Pata izquierda", "Left paw"), still: 0.22),
    Note(clip: .pawBoth, name: say("Las dos patas", "Both paws"), still: 0.3),
    Note(clip: .carry, name: say("Arrastrar", "Dragging"), still: 0.3),
    Note(clip: .hang, name: say("Scroll", "Scrolling"), still: 0.2),
    Note(clip: .tumble, name: say("Mareo", "Dizzy"), still: 0.6),
    Note(clip: .run, name: say("Correr", "Running"), still: 0.1),
    Note(clip: .walk, name: say("Gatear", "Crawling"), still: 0.1),
    Note(clip: .idle, name: say("Mirar", "Looking"), still: 0.1),
    Note(clip: .sit, name: say("Sentarse", "Sitting"), still: 0.1),
    Note(clip: .draw, name: say("Pintar", "Drawing"), still: 0.55),
    Note(clip: .loading, name: say("Cubos", "Blocks"), still: 0.35)] }
/// Paints the bear into a SwiftUI canvas. `at` is where its feet go, y down.
private func paint(_ ctx: GraphicsContext, _ p: Pose, at: CGPoint, scale: Double, turn: Double = 0) {
    ctx.withCGContext { g in
        g.saveGState(); g.translateBy(x: at.x, y: at.y); g.rotate(by: -turn); g.scaleBy(x: scale / BearRig.big, y: -scale / BearRig.big); BearRig().draw(g, p); g.restoreGState()
    }
}

/// Keeps the ears and the tail swinging from one picture to the next.
private final class Puppet {
    var flow = Flow(), last = 0.0, t = 0.0, clip: Clip?
    func pose(_ c: Clip, _ now: Double, spin: Double) -> Pose {
        let dt = last == 0 ? 1 / 60 : clamp(now - last, 0, 0.05); last = now
        if clip != c { clip = c; t = 0; flow = Flow() }
        t += dt / c.duration
        // a breath between one time and the next
        let rest = c.loops ? 0 : 0.7 / c.duration
        if t >= 1 + rest { t -= 1 + rest }
        var p = c.pose(min(t, 1))
        flow.step(&p, going: V3(0, 0, c == .run ? 220 : c == .walk ? 64 : c == .carry ? 50 : 0), turning: spin, dt)
        return p
    }
}

struct SheetView: View {
    @State var knobs: Knobs
    var perform: (Clip) -> Void
    var press: (BearController.Button) -> Void
    @State var shown = Clip.sit
    @State private var lang = Lang.now

    var body: some View {
        // side by side in a wide window; in a narrow one the choices go on top and the moves below
        GeometryReader { z in
            if z.size.width >= 900 {
                HStack(spacing: 0) { cover.frame(width: 348).padding([.leading, .vertical], 22); moves.padding(22) }
            } else {
                VStack(spacing: 18) {
                    HStack(alignment: .top, spacing: 24) {
                        VStack(spacing: 8) { Portrait(clip: shown).frame(maxWidth: .infinity, maxHeight: .infinity); footer }
                        VStack(alignment: .leading, spacing: 17) { pointer; clothes; size; toggle }.frame(width: 310)
                    }.font(title(16)).foregroundStyle(ink).fixedSize(horizontal: false, vertical: true)
                    moves
                }.padding(26)
            }
        }.background(Color.white.ignoresSafeArea()).frame(minWidth: 620, minHeight: 730)
    }

    /// Everything it does, all in sight at once whatever the size of the window.
    private var moves: some View {
        VStack(spacing: 12) {
            ForEach(0..<3, id: \.self) { r in
                HStack(spacing: 12) { ForEach(notes[r * 4..<r * 4 + 4]) { n in Card(note: n, on: shown == n.clip) { show(n.clip) } } }
            }
        }
    }

    private func show(_ c: Clip) {
        shown = c
        switch c { case .pawLeft: press(.right); case .pawRight: press(.left); case .pawBoth: press(.both); default: perform(c) }
    }

    /// The bear, close up, and the few choices there are.
    private var cover: some View {
        VStack(alignment: .leading, spacing: 0) {
            Portrait(clip: shown).frame(minHeight: 150, maxHeight: 400).frame(maxWidth: .infinity)
            Spacer().frame(height: 22)
            VStack(alignment: .leading, spacing: 17) { pointer; clothes; size; toggle; footer }.font(title(16)).foregroundStyle(ink)
        }
        .padding(22)
    }
    private var pointer: some View {
        VStack(alignment: .leading, spacing: 9) {
            Text(say("Puntero", "Pointer"))
            HStack(spacing: 9) {
                pick(.arrow, say("Flecha", "Arrow")) { Image(systemName: "cursorarrow").font(.system(size: 21)).foregroundStyle(ink) }
                pick(.dot, say("Punto", "Dot")) { Circle().fill(Color(cgColor: knobs.color.ink)).frame(width: 13, height: 13) }
                pick(.none, say("Solo osito", "Only bear")) { Canvas { c, s in c.withCGContext { g in g.translateBy(x: 0, y: s.height); g.scaleBy(x: 1, y: -1); drawFace(g, CGRect(origin: .zero, size: s)) } }.frame(width: 34, height: 34) }
            }
            if knobs.marker == .dot {
                HStack(spacing: 12) {
                    Text(say("Color del punto", "Dot colour")).font(text(13)); Spacer()
                    swatch(.pink, say("Rosa", "Pink")); swatch(.brown, say("Marrón", "Brown"))
                }.padding(.top, 2)
            }
        }
    }
    private var clothes: some View {
        VStack(alignment: .leading, spacing: 9) {
            Text(say("Ropita", "Clothes"))
            HStack(spacing: 9) { wear(.none, say("Sin nada", "Nothing")); wear(.nappy, say("Con pañal", "Diaper")) }
        }
    }
    private var size: some View {
        VStack(alignment: .leading, spacing: 5) {
            HStack { Text(say("Tamaño", "Size")); Spacer(); Text("\(Int((knobs.scale * 100).rounded())) %").font(text(13)).foregroundStyle(dim) }
            Slider(value: Binding(get: { knobs.scale }, set: { knobs.scale = $0; knobs.setScale($0) }), in: 0.3...1.2).tint(rose).accessibilityLabel(say("Tamaño", "Size"))
        }
    }
    private var toggle: some View {
        Toggle(isOn: Binding(get: { knobs.visible }, set: { knobs.visible = $0; knobs.setVisible($0) })) { Text(say("Osito en pantalla", "Bear on screen")).frame(maxWidth: .infinity, alignment: .leading) }.toggleStyle(.switch).tint(rose)
    }
    private var footer: some View {
        HStack(spacing: 6) {
            Button { knobs.quit() } label: { Text(say("Salir", "Quit")).font(title(14)).foregroundStyle(ink).padding(.horizontal, 16).padding(.vertical, 7).background(candy, in: Capsule()) }.buttonStyle(.plain)
            Spacer()
            ForEach(Lang.allCases, id: \.self) { l in
                Button { lang = l; knobs.setLang(l) } label: { Chosen(name: l.name, on: lang == l).padding(.horizontal, 8).padding(.vertical, 4).contentShape(Rectangle()) }
                    .buttonStyle(.plain).accessibilityAddTraits(lang == l ? .isSelected : [])
            }
        }
    }

    private func pick<V: View>(_ m: Marker, _ name: String, @ViewBuilder _ art: () -> V) -> some View {
        let on = knobs.marker == m
        return Button { knobs.marker = m; knobs.setMarker(m) } label: {
            VStack(spacing: 5) { art().frame(height: 36); Chosen(name: name, on: on) }
                .frame(maxWidth: .infinity).padding(.vertical, 9)
                .contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
    }
    /// Each choice shown on the bear itself, from behind, which is where the difference is.
    private func wear(_ k: BearRig.Skin, _ name: String) -> some View {
        let on = knobs.skin == k
        return Button { knobs.skin = k; knobs.setSkin(k) } label: {
            VStack(spacing: 5) {
                Canvas { c, s in
                    let now = BearRig.skin; BearRig.skin = k; defer { BearRig.skin = now }
                    var p = Moves.seated; p.yaw = 145 * DEG; paint(c, p, at: CGPoint(x: s.width / 2, y: s.height - 5), scale: 0.44)
                }.frame(height: 54)
                Chosen(name: name, on: on)
            }
            .frame(maxWidth: .infinity).padding(.vertical, 8)
            .contentShape(Rectangle())
        }.buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
    }
    private func swatch(_ c: DotColor, _ name: String) -> some View {
        let on = knobs.color == c
        return Button { knobs.color = c; knobs.setColor(c) } label: {
            Circle().fill(Color(cgColor: c.ink)).frame(width: 20, height: 20).padding(4).overlay(Circle().strokeBorder(on ? ink : dim.opacity(0.3), lineWidth: 2.5)).contentShape(Circle())
        }.buttonStyle(.plain).help(name).accessibilityLabel(name).accessibilityAddTraits(on ? .isSelected : [])
    }
}

/// The name of a choice. The one in use is pink and underlined: there are no boxes anywhere.
private struct Chosen: View {
    var name: String, on: Bool
    var body: some View {
        Text(name).font(text(12)).foregroundStyle(on ? rose : dim).padding(.bottom, 5)
            .overlay(alignment: .bottom) { Capsule().fill(on ? rose : .clear).frame(height: 2.5) }
    }
}

private struct Portrait: View {
    var clip: Clip
    @State private var yaw = -25.0
    @State private var from: Double?
    @State private var puppet = Puppet()
    @Environment(\.controlActiveState) private var front
    var body: some View {
        // it only moves while the window is the one in use
        TimelineView(.animation(minimumInterval: 1 / 24, paused: front == .inactive)) { t in
            Canvas { c, s in
                let fit = min(1, s.height / 262)
                var p = puppet.pose(clip, t.date.timeIntervalSinceReferenceDate, spin: 0); p.yaw += (clip == .hang || clip.face != nil ? yaw + 25 : yaw) * DEG + (clip.face ?? 0)
                if clip == .hang {
                    let a = 0.07 * sin(puppet.t * 2 * .pi), h = Moves.holdY * 0.927 * 1.55 / BearRig.big * fit
                    paint(c, p, at: CGPoint(x: s.width / 2 + sin(a) * h, y: s.height / 2 - 100 * fit + cos(a) * h), scale: 1.55 * fit, turn: a)
                } else {
                    paint(c, p, at: CGPoint(x: s.width / 2, y: s.height * 0.8), scale: 1.75 * fit)
                }
            }
        }
        .contentShape(Rectangle())
        .gesture(DragGesture(minimumDistance: 1).onChanged { g in if from == nil { from = yaw }; yaw = from! + g.translation.width * 0.9 }.onEnded { _ in from = nil })
        .onChange(of: clip) { yaw = -25 }
        .accessibilityLabel(say("El osito de cerca", "The bear up close"))
    }
}

private struct Card: View {
    var note: Note, on: Bool, tap: () -> Void
    @State private var over = false
    @State private var puppet = Puppet()
    @Environment(\.controlActiveState) private var front
    var body: some View {
        Button(action: tap) {
            VStack(spacing: 3) {
                TimelineView(.animation(minimumInterval: over ? 1 / 30 : 1 / 18, paused: front == .inactive)) { t in
                    Canvas { c, s in
                        var p = front == .inactive ? note.clip.pose(note.still) : puppet.pose(note.clip, t.date.timeIntervalSinceReferenceDate, spin: 0); if note.clip != .hang { p.yaw += note.clip.face ?? -28 * DEG }
                        if note.clip == .hang { paint(c, p, at: CGPoint(x: s.width / 2, y: s.height - 8), scale: min(s.height / 135, s.width / 150)) }
                        else { paint(c, p, at: CGPoint(x: s.width / 2, y: s.height * 0.8), scale: min(s.height / 135, s.width / 150)) }
                    }
                }.frame(maxHeight: .infinity).scaleEffect(over ? 1.12 : 1).animation(.spring(response: 0.3, dampingFraction: 0.7), value: over)
                Text(note.name).font(title(15)).lineLimit(1).minimumScaleFactor(0.8).foregroundStyle(on ? rose : ink).padding(.top, 8).padding(.horizontal, 4).padding(.bottom, 10)
            }
            .padding(4).frame(maxWidth: .infinity)
            .contentShape(Rectangle())
        }.buttonStyle(.plain).onHover { over = $0 }
    }
}
