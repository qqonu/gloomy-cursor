import AppKit
import SwiftUI

@main
enum Main {
    static func main() {
        let app = NSApplication.shared
        let d = AppDelegate()
        app.delegate = d
        setvbuf(stdout, nil, _IOLBF, 0)
        app.setActivationPolicy(.accessory)
        withExtendedLifetime(d) { app.run() }
    }
}

/// Hides the system arrow while the bear stands in for it. macOS gives the arrow back by itself if the app quits.
enum SystemArrow {
    private static var hidden = false
    private static let allowed: Void = {
        // Without this, an app in the background may not change the arrow.
        typealias Conn = @convention(c) () -> Int32
        typealias SetProp = @convention(c) (Int32, Int32, CFString, CFTypeRef) -> Int32
        let h = UnsafeMutableRawPointer(bitPattern: -2)
        guard let a = dlsym(h, "CGSMainConnectionID"), let b = dlsym(h, "CGSSetConnectionProperty") else { return }
        let id = unsafeBitCast(a, to: Conn.self)()
        _ = unsafeBitCast(b, to: SetProp.self)(id, id, "SetsCursorInBackground" as CFString, kCFBooleanTrue)
    }()
    static func setHidden(_ h: Bool) {
        guard h != hidden else { return }
        _ = allowed; hidden = h
        if h { CGDisplayHideCursor(CGMainDisplayID()) } else { CGDisplayShowCursor(CGMainDisplayID()) }
    }
}

/// What marks the exact spot of the pointer.
enum Marker: String, CaseIterable { case arrow, dot, none }
enum DotColor: String, CaseIterable {
    case pink, brown
    var ink: CGColor { self == .pink ? Ink.pink : Ink.line }
}

/// One see-through, click-through window per display, each showing the same two layers.
final class Overlay {
    let screen: NSScreen, window: NSWindow
    let bear = CALayer(), dot = CALayer()
    init(_ s: NSScreen) {
        screen = s
        window = NSWindow(contentRect: s.frame, styleMask: .borderless, backing: .buffered, defer: false)
        window.isOpaque = false; window.backgroundColor = .clear; window.hasShadow = false
        window.ignoresMouseEvents = true; window.isReleasedWhenClosed = false
        window.level = NSWindow.Level(rawValue: Int(CGWindowLevelForKey(.cursorWindow)) - 1)
        window.collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        let v = NSView(frame: NSRect(origin: .zero, size: s.frame.size))
        v.wantsLayer = true; window.contentView = v
        for l in [bear] { l.anchorPoint = .zero; l.contentsScale = 2; l.isHidden = true; v.layer!.addSublayer(l) }
        // the exact spot a click lands on
        dot.bounds = CGRect(x: 0, y: 0, width: 9, height: 9); dot.cornerRadius = 4.5
        dot.zPosition = 10; dot.isHidden = true; v.layer!.addSublayer(dot)
        window.setFrame(s.frame, display: true); window.orderFrontRegardless()
    }
}

final class AppDelegate: NSObject, NSApplicationDelegate, NSMenuDelegate {
    let bear = BearController()
    private let rig = BearRig()
    private var overlays = [Overlay]()
    private var link: CADisplayLink?
    private var last = 0.0, dotSize = 1.0, drawn = 0.0, stillSince = 0.0, pace: Float = 60, lastMouse = NSPoint(x: -1, y: -1)
    private var marker: Marker { Marker(rawValue: prefs.string(forKey: "marker") ?? "") ?? .dot }
    private var dotColor: DotColor { DotColor(rawValue: prefs.string(forKey: "dotColor") ?? "") ?? .pink }
    private var hideArrow: Bool { marker != .arrow }
    private var monitors = [Any]()
    private var downAt: NSPoint?
    private var status: NSStatusItem!
    private var sheet: NSWindow?
    private let prefs = UserDefaults.standard
    private let log = CommandLine.arguments.contains("--registro")
    private var logged = Clip.idle
    private lazy var watch = CaptureWatch(log: log)
    private var away = false

    // the box the bear is drawn in, in its own units, and where its floor point sits inside
    private let box = CGSize(width: 260, height: 260), origin = CGPoint(x: 130, y: 70)

    func applicationDidFinishLaunching(_ n: Notification) {
        // only one bear at a time: the one just opened stays
        for o in NSRunningApplication.runningApplications(withBundleIdentifier: Bundle.main.bundleIdentifier ?? "") where o != .current { o.terminate() }
        prefs.register(defaults: ["scale": 0.6, "visible": true])
        // the old on/off switch, from before there were three choices
        if prefs.string(forKey: "marker") == nil, prefs.object(forKey: "hideArrow") != nil, !prefs.bool(forKey: "hideArrow") { prefs.set("arrow", forKey: "marker") }
        bear.scale = prefs.double(forKey: "scale") / BearRig.big; rig.detail = 56
        BearRig.skin = prefs.string(forKey: "skin").map { $0 == "none" ? .none : .nappy } ?? .none
        rebuild()
        NotificationCenter.default.addObserver(forName: NSApplication.didChangeScreenParametersNotification, object: nil, queue: .main) { [weak self] _ in self?.rebuild() }

        let mask: NSEvent.EventTypeMask = [.leftMouseDown, .rightMouseDown, .otherMouseDown, .leftMouseDragged, .leftMouseUp, .scrollWheel]
        if let m = NSEvent.addGlobalMonitorForEvents(matching: mask, handler: { [weak self] in self?.handle($0) }) { monitors.append(m) }
        if let m = NSEvent.addLocalMonitorForEvents(matching: mask, handler: { [weak self] in self?.handle($0); return $0 }) { monitors.append(m) }

        // an app being opened is the Mac's "loading"
        let ws = NSWorkspace.shared.notificationCenter
        ws.addObserver(forName: NSWorkspace.willLaunchApplicationNotification, object: nil, queue: .main) { [weak self] n in if Self.isRealApp(n) { self?.bear.setLoading(true) } }
        ws.addObserver(forName: NSWorkspace.didLaunchApplicationNotification, object: nil, queue: .main) { [weak self] n in if Self.isRealApp(n) { self?.bear.setLoading(false, atLeast: 2) } }

        watch.start { [weak self] in self?.step(out: true) }
        makeMenu()
        // opening it with a double click brings up its window
        if !log { showSheet() }
        if let i = CommandLine.arguments.firstIndex(of: "--captura"), i + 1 < CommandLine.arguments.count { capture(CommandLine.arguments[i + 1]) }
    }

    /// Helpers that start by themselves in the background are not "opening an app".
    private static func isRealApp(_ n: Notification) -> Bool {
        (n.userInfo?[NSWorkspace.applicationUserInfoKey] as? NSRunningApplication)?.activationPolicy == .regular
    }

    func applicationWillTerminate(_ n: Notification) { SystemArrow.setHidden(false) }
    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows: Bool) -> Bool {
        // a newer version has been put in its place: open that one instead of staying the old one
        if Self.stamp() != born, let app = Bundle.main.bundleURL as URL?, FileManager.default.fileExists(atPath: app.path) {
            let c = NSWorkspace.OpenConfiguration(); c.createsNewApplicationInstance = true
            NSWorkspace.shared.openApplication(at: app, configuration: c) { _, e in if e == nil { DispatchQueue.main.async { NSApp.terminate(nil) } } }
            return false
        }
        showSheet(); return true
    }
    private let born = AppDelegate.stamp()
    private static func stamp() -> Date? { Bundle.main.executablePath.flatMap { try? FileManager.default.attributesOfItem(atPath: $0)[.modificationDate] as? Date } }

    private var visible: Bool { prefs.bool(forKey: "visible") }

    private func rebuild() {
        link?.invalidate(); overlays.forEach { $0.window.close() }
        overlays = visible ? NSScreen.screens.map(Overlay.init) : []
        applyMarker()
        guard visible, let s = NSScreen.main ?? NSScreen.screens.first else { return }
        if let c = s.colorSpace?.cgColorSpace, c.model == .rgb { space = c }
        last = 0; pace = 60
        link = s.displayLink(target: self, selector: #selector(frame(_:)))
        link!.preferredFrameRateRange = CAFrameRateRange(minimum: 30, maximum: 60, preferred: 60)
        link!.add(to: .main, forMode: .common)
    }

    private func applyMarker() {
        bear.close = marker == .none; bear.apart = marker == .dot
        SystemArrow.setHidden(visible && hideArrow && !away)
        overlays.forEach { $0.dot.backgroundColor = dotColor.ink }
    }

    private func handle(_ e: NSEvent) {
        guard visible else { return }
        if log { print("evento", e.type.rawValue) }
        let p = NSEvent.mouseLocation
        switch e.type {
        case .leftMouseDown: downAt = p; bear.press(.left)
        case .rightMouseDown: bear.press(.right)
        case .otherMouseDown: if e.buttonNumber == 2 { bear.press(.both) }
        case .leftMouseDragged: if let d = downAt, hypot(p.x - d.x, p.y - d.y) > 24 { bear.grab(); downAt = nil }
        case .leftMouseUp: downAt = nil; bear.drop()
        case .scrollWheel:
            let d = abs(e.scrollingDeltaY) >= abs(e.scrollingDeltaX) ? e.scrollingDeltaY : 0
            bear.scroll((e.hasPreciseScrollingDeltas ? 1 : 12) * d)
        default: break
        }
    }

    @objc private func frame(_ l: CADisplayLink) {
        let now = l.timestamp, dt = last == 0 ? 1 / 60 : min(now - last, 0.08)
        last = now
        let m = NSEvent.mouseLocation
        // half the work while the pointer is still; back to full speed on the first movement
        if m != lastMouse { lastMouse = m; stillSince = now }
        let c: Float = now - stillSince <= 0.6 ? 60 : bear.drawEvery == 1 ? 60 : 30
        if c != pace { pace = c; l.preferredFrameRateRange = CAFrameRateRange(minimum: c / 2, maximum: c, preferred: c) }
        // some drops (files between apps) never tell us the button went up, and it would go on dragging for ever
        if bear.carrying, NSEvent.pressedMouseButtons & 1 == 0 { bear.drop() }
        bear.pointer(V2(m.x, m.y)); bear.update(dt)
        if log, logged != bear.clip { logged = bear.clip; print("clip", logged) }
        // out of the picture during a screenshot, with the normal arrow back meanwhile
        let hide = watch.update(now)
        step(out: hide)
        if hide { return }
        moveDot(m, dt)
        if now - drawn >= Double(bear.drawEvery) / 60 - 0.005 || drawnScale != bear.scale { drawn = now; redraw() }
        place()
    }

    private func step(out: Bool) {
        guard out != away else { return }
        away = out
        overlays.forEach { $0.window.alphaValue = out ? 0 : 1 }
        CATransaction.flush()
        SystemArrow.setHidden(!out && visible && hideArrow)
    }

    /// Follows the pointer with no delay at all. It shrinks while a button is down.
    private func moveDot(_ m: NSPoint, _ dt: Double) {
        let down = NSEvent.pressedMouseButtons != 0
        dotSize += ((down ? 0.65 : 1) - dotSize) * (1 - exp(-dt / 0.03))
        CATransaction.begin(); CATransaction.setDisableActions(true)
        for o in overlays {
            let f = o.screen.frame
            o.dot.isHidden = marker != .dot || !f.insetBy(dx: -1, dy: -1).contains(m)
            o.dot.position = CGPoint(x: m.x - f.minX, y: m.y - f.minY)
            o.dot.transform = CATransform3DMakeScale(dotSize, dotSize, 1)
        }
        CATransaction.commit()
    }

    /// Drawing in the screen's own colours saves converting every picture afterwards.
    private var space = CGColorSpace(name: CGColorSpace.sRGB)!
    private func image(_ w: Double, _ h: Double, _ k: Double, _ draw: (CGContext) -> Void) -> CGImage? {
        guard let g = CGContext(data: nil, width: Int((w * k).rounded(.up)), height: Int((h * k).rounded(.up)), bitsPerComponent: 8, bytesPerRow: 0, space: space, bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue) else { return nil }
        g.scaleBy(x: k, y: k); draw(g); return g.makeImage()
    }

    private var picture: CGImage?, drawnScale = 0.0
    private func redraw() {
        let s = bear.scale; drawnScale = s
        picture = image(box.width * s, box.height * s, 2) { g in
            g.scaleBy(x: s, y: s); g.translateBy(x: origin.x, y: origin.y); rig.draw(g, bear.pose)
        }
        CATransaction.begin(); CATransaction.setDisableActions(true)
        for o in overlays { o.bear.contents = picture }
        CATransaction.commit()
    }

    /// Cheap: only moves layers that are already drawn.
    private func place() {
        let s = bear.scale, (p, turn) = bear.place
        CATransaction.begin(); CATransaction.setDisableActions(true)
        for o in overlays {
            let c = o.screen.frame
            let r = CGRect(x: p.x - origin.x * s, y: p.y - origin.y * s, width: box.width * s, height: box.height * s)
            o.bear.isHidden = !r.insetBy(dx: -r.width / 2, dy: -r.height).intersects(c)
            o.bear.anchorPoint = CGPoint(x: origin.x / box.width, y: origin.y / box.height)
            o.bear.bounds = CGRect(origin: .zero, size: r.size)
            o.bear.position = CGPoint(x: p.x - c.minX, y: p.y - c.minY)
            o.bear.transform = CATransform3DMakeRotation(turn, 0, 0, 1)
        }
        CATransaction.commit()
    }

    /// For testing: saves what the app itself is showing, then quits.
    private func capture(_ dir: String) {
        showSheet()
        func save(_ v: NSView, _ name: String) {
            guard let r = v.bitmapImageRepForCachingDisplay(in: v.bounds) else { return }
            v.cacheDisplay(in: v.bounds, to: r)
            try? r.representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: dir + "/" + name))
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 2) { [self] in
            save(sheet!.contentView!, "app-sheet.png")
            if let c = overlays.first(where: { !$0.bear.isHidden })?.bear.contents { try? NSBitmapImageRep(cgImage: c as! CGImage).representation(using: .png, properties: [:])?.write(to: URL(fileURLWithPath: dir + "/app-overlay.png")) }
            print("overlays", overlays.map { "\($0.window.level.rawValue) \($0.window.frame) oso=\($0.bear.frame)" }, "ratón", NSEvent.mouseLocation, "clip", bear.clip)
            sheet!.contentView = NSHostingView(rootView: SheetView(knobs: knobs, perform: { _ in }, press: { _ in }, shown: .hang))
            DispatchQueue.main.asyncAfter(deadline: .now() + 0.6) { [self] in save(sheet!.contentView!, "app-play.png"); NSApp.terminate(nil) }
        }
    }

    // MARK: menu

    private func makeMenu() {
        status = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let i = NSImage(size: NSSize(width: 20, height: 20), flipped: false) { _ in
            guard let g = NSGraphicsContext.current?.cgContext else { return false }
            drawFace(g, CGRect(x: 0, y: 0, width: 20, height: 20)); return true
        }
        status.button?.image = i; status.button?.toolTip = "Gloomy Cursor"
        let m = NSMenu(); m.delegate = self; status.menu = m
    }

    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        func add(_ t: String, _ a: Selector, on: Bool? = nil, to menu: NSMenu? = nil, tag: Int = 0) {
            let i = NSMenuItem(title: t, action: a, keyEquivalent: ""); i.target = self; i.tag = tag
            if let on { i.state = on ? .on : .off }; (menu ?? m).addItem(i)
        }
        add(say("Mostrar osito", "Show bear"), #selector(toggleVisible), on: visible)
        let sub = NSMenu(), top = NSMenuItem(title: say("Puntero", "Pointer"), action: nil, keyEquivalent: ""); top.submenu = sub; m.addItem(top)
        for (i, (k, t)) in [(Marker.arrow, say("Flecha", "Arrow")), (.dot, say("Punto", "Dot")), (.none, say("Solo el osito", "Only the bear"))].enumerated() { add(t, #selector(pickMarker), on: marker == k, to: sub, tag: i) }
        m.addItem(.separator())
        add(say("Abrir la ventana…", "Open the window…"), #selector(showSheet))
        m.addItem(.separator())
        add(say("Salir", "Quit"), #selector(quit))
    }
    @objc private func toggleVisible() { prefs.set(!visible, forKey: "visible"); rebuild() }
    @objc private func pickMarker(_ i: NSMenuItem) { prefs.set(Marker.allCases[i.tag].rawValue, forKey: "marker"); applyMarker() }
    @objc private func quit() { NSApp.terminate(nil) }

    private var knobs: Knobs {
        Knobs(scale: bear.scale * BearRig.big, visible: visible, marker: marker, color: dotColor, skin: BearRig.skin,
              setScale: { [weak self] in self?.bear.scale = $0 / BearRig.big; self?.prefs.set($0, forKey: "scale") },
              setVisible: { [weak self] in self?.prefs.set($0, forKey: "visible"); self?.rebuild() },
              setMarker: { [weak self] in self?.prefs.set($0.rawValue, forKey: "marker"); self?.applyMarker() },
              setColor: { [weak self] in self?.prefs.set($0.rawValue, forKey: "dotColor"); self?.applyMarker() },
              setSkin: { [weak self] in BearRig.skin = $0; self?.prefs.set($0.rawValue, forKey: "skin"); self?.drawnScale = 0 },
              setLang: { [weak self] in Lang.now = $0; self?.prefs.set($0.rawValue, forKey: "lang") },
              quit: { NSApp.terminate(nil) })
    }

    @objc func showSheet() {
        if sheet?.isVisible != true { sheet = nil }   // fresh values, and nothing kept alive while closed
        if sheet == nil {
            let w = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1140, height: 790), styleMask: [.titled, .closable, .miniaturizable, .resizable], backing: .buffered, defer: false)
            w.title = "Gloomy Cursor"; w.titlebarAppearsTransparent = true; w.backgroundColor = .white; w.isReleasedWhenClosed = false; w.contentMinSize = NSSize(width: 620, height: 730)
            w.appearance = NSAppearance(named: .aqua)
            w.contentView = NSHostingView(rootView: SheetView(knobs: knobs, perform: { [weak self] in self?.bear.perform($0) }, press: { [weak self] in self?.bear.press($0) }))
            w.center(); sheet = w
            // closed, it is gone: nothing goes on moving where nobody sees it
            NotificationCenter.default.addObserver(forName: NSWindow.willCloseNotification, object: w, queue: .main) { [weak self] n in
                (n.object as? NSWindow)?.contentView = nil; if self?.sheet === n.object as? NSWindow { self?.sheet = nil }
            }
        }
        NSApp.activate(ignoringOtherApps: true); sheet!.makeKeyAndOrderFront(nil)
    }
}

/// The head alone, for the menu bar, the window header and the app icon.
func drawFace(_ g: CGContext, _ r: CGRect) {
    let rig = BearRig(); rig.elev = 0;
    var p = Pose(); p.headPitch = 0; p.head = V3(0, 64, 27)
    g.saveGState()
    g.clip(to: r)
    let k = r.width / 98
    g.translateBy(x: r.midX, y: r.midY); g.scaleBy(x: k, y: k); g.translateBy(x: 0, y: -67)
    rig.headOnly = true; rig.draw(g, p); g.restoreGState()
}
