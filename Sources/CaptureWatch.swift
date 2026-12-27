import AppKit

/// What can be seen from outside, without any permission, at one moment.
struct CaptureSigns {
    var shortcut = false                              // Command and Shift are both held
    var three = false, four = false, five = false     // those number keys
    var escape = false, mouse = false
    var cover = false                                 // the screenshot tool covers the screen to choose an area
    var toolbar = false                               // the Cmd-Shift-5 bar is open
    var photo = false                                 // the tool is running, set to take pictures and not to record
}

/// Decides when the bear steps out of the picture. Kept free of system calls so it can be tested.
struct CaptureRule {
    private var until = 0.0, choosing = false, since = 0.0, pressed = false, fromBar = false, coverSince: Double?, barAt: Double?

    /// The two keys were seen between one picture and the next.
    mutating func warn(_ now: Double) { until = max(until, now + 0.7) }

    mutating func hide(_ s: CaptureSigns, _ now: Double) -> Bool {
        // every screenshot shortcut starts with these two, so the bear is gone before the number is pressed
        if s.shortcut {
            until = max(until, now + 0.7)
            if s.four { choosing = true; since = now; pressed = false; fromBar = false }
            if s.three || s.five { choosing = false; fromBar = s.five }
        }
        if choosing {
            // Cmd-Shift-4 lasts until the area has been dragged, or Escape
            until = max(until, now + 0.7)
            if s.mouse { pressed = true } else if pressed { choosing = false }
            if s.escape || now - since > 30 { choosing = false }
        }
        if s.toolbar { fromBar = true; until = max(until, now + 0.7); barAt = now }
        // the bar is gone but its tool goes on, and not to record: it may be counting down to the picture
        if !s.toolbar, s.photo, let b = barAt { if now - b < 11 { until = max(until, now + 0.2) } else { barAt = nil } } else if !s.toolbar { barAt = nil }
        // A cover after the bar means a recording is on, and the bear belongs in it.
        if s.cover {
            let start = coverSince ?? now; coverSince = start
            if !fromBar && now - start < 30 { until = max(until, now + 0.7) }
        } else { coverSince = nil }
        return now < until
    }
}

final class CaptureWatch {
    private var rule = CaptureRule(), hiding = false, look = 0.0, alert = 0.0, cover = false, bar = false, photo = false
    private let log: Bool
    init(log: Bool) { self.log = log }

    // A picture is taken the very moment the last key goes down, and the bear may only be looking thirty times a second.
    // So the keys are watched apart from the drawing, far more often. It costs next to nothing.
    private var timer: DispatchSourceTimer?, held = false
    static var keys: Bool { let f = CGEventSource.flagsState(.combinedSessionState); return f.contains(.maskCommand) && f.contains(.maskShift) }
    func start(_ out: @escaping () -> Void) {
        let t = DispatchSource.makeTimerSource(queue: DispatchQueue(label: "teclas", qos: .userInteractive))
        t.schedule(deadline: .now(), repeating: .milliseconds(5), leeway: .milliseconds(1))
        t.setEventHandler { [weak self] in
            guard let self else { return }
            let k = Self.keys; defer { self.held = k }
            if k, !self.held { DispatchQueue.main.async { self.rule.warn(CACurrentMediaTime()); out() } }
        }
        t.resume(); timer = t
    }

    func update(_ now: Double) -> Bool {
        let f = CGEventSource.flagsState(.combinedSessionState)
        func key(_ k: CGKeyCode) -> Bool { CGEventSource.keyState(.combinedSessionState, key: k) }
        var s = CaptureSigns()
        s.shortcut = f.contains(.maskCommand) && f.contains(.maskShift)
        if s.shortcut { s.three = key(20); s.four = key(21); s.five = key(23); alert = now + 2 }
        if hiding { s.escape = key(53); alert = max(alert, now + 0.5) }
        s.mouse = NSEvent.pressedMouseButtons & 1 != 0
        // listing windows is the costly part: often only when something is going on
        if now >= look { look = now + (now < alert ? 0.1 : 1); listWindows() }
        s.cover = cover; s.toolbar = bar; s.photo = photo
        if bar || photo { alert = max(alert, now + 0.5) }
        let h = rule.hide(s, now)
        if log, h != hiding { print("captura", h ? "oculto" : "visible", "3:\(s.three) 4:\(s.four) 5:\(s.five) zona:\(cover) barra:\(bar)") }
        hiding = h
        return h
    }

    private func listWindows() {
        cover = false; bar = false; photo = false
        guard let app = NSRunningApplication.runningApplications(withBundleIdentifier: "com.apple.screencaptureui").first,
              let all = CGWindowListCopyWindowInfo([.optionOnScreenOnly], kCGNullWindowID) as? [[String: Any]] else { return }
        photo = CFPreferencesCopyAppValue("video" as CFString, "com.apple.screencapture" as CFString) as? Bool != true
        for w in all where w[kCGWindowOwnerPID as String] as? pid_t == app.processIdentifier {
            guard let d = w[kCGWindowBounds as String] as? NSDictionary, let r = CGRect(dictionaryRepresentation: d) else { continue }
            let layer = w[kCGWindowLayer as String] as? Int ?? 0
            if NSScreen.screens.contains(where: { r.width >= $0.frame.width * 0.9 && r.height >= $0.frame.height * 0.85 }) {
                // macOS keeps an empty one at layer 24 open all the time; that one means nothing
                if layer > 25 { cover = true }
            } else if r.width > 380, r.height > 36, r.height < 140 { bar = true }
        }
    }
}
