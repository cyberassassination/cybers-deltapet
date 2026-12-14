import AppKit

/// Two targets per column. Selecting the portrait switches to a solo member,
/// while the entire lower row acts as three independent visibility switches.
final class Chooser: Canvas, NSViewToolTipOwner {
    private static let inset: CGFloat = 6
    private static let column: CGFloat = 96
    static let footer: CGFloat = 48
    private static let split: CGFloat = 42 + footer
    static let size = CGSize(width: column * CGFloat(Hero.allCases.count) + 2 * inset, height: 132 + footer)
    private static let restRect = Rect(x: inset, y: inset, width: size.width / 2 - inset, height: footer)
    private static let soundRect = restRect.offsetBy(dx: restRect.width, dy: 0)

    var art: Library!
    var selected: Set<Hero> = [] { didSet { needsDisplay = true } }
    var source: Hero = .kris { didSet { hover = nil; restHot = false; soundHot = false; needsDisplay = true } }
    var choose: ((Hero, Bool) -> Void)?
    var close: (() -> Void)?
    var resting = false { didSet { needsDisplay = true } }
    var toggleRest: (() -> Void)?
    var fireSoundOn: Bool = true { didSet { needsDisplay = true } }
    var toggleFireSound: (() -> Void)?
    private var restHot = false
    private var soundHot = false

    private struct Target: Equatable {
        let hero: Hero
        let checkbox: Bool
        var rect: Rect {
            let x = inset + CGFloat(hero.rawValue) * column
            let bottom = checkbox ? inset + footer : split
            let top = checkbox ? split : size.height - inset
            return Rect(x: x, y: bottom, width: column, height: top - bottom)
        }
    }
    private var hover: Target?
    private let targets = Hero.allCases.flatMap { hero in
        [Target(hero: hero, checkbox: false), Target(hero: hero, checkbox: true)]
    }

    override func viewDidMoveToWindow() {
        super.viewDidMoveToWindow()
        removeAllToolTips()
        guard window != nil else { return }
        setAccessibilityRole(.group)
        setAccessibilityLabel("Choose party members")
        for target in targets { addToolTip(target.rect, owner: self, userData: nil) }
        addToolTip(Self.restRect, owner: self, userData: nil)
        addToolTip(Self.soundRect, owner: self, userData: nil)
    }

    func view(_ view: NSView, stringForToolTip tag: NSView.ToolTipTag,
              point: NSPoint, userData data: UnsafeMutableRawPointer?) -> String {
        if Self.restRect.contains(point) { return resting ? "Leave the campfire" : "Rest by the campfire" }
        if Self.soundRect.contains(point) { return fireSoundOn ? "Mute the campfire" : "Unmute the campfire" }
        guard let t = target(at: point) else { return "" }
        let name = t.hero.title
        if !t.checkbox { return "Show only \(name)" }
        if !selected.contains(t.hero) { return "Add \(name) to the party" }
        return selected.count > 1 ? "Hide \(name)" : "Keep at least one party member"
    }

    override func resetCursorRects() {
        super.resetCursorRects()
        for target in targets { addCursorRect(target.rect, cursor: .pointingHand) }
        addCursorRect(Self.restRect, cursor: .pointingHand)
        addCursorRect(Self.soundRect, cursor: .pointingHand)
    }

    private func target(at point: Point) -> Target? {
        targets.first { $0.rect.contains(point) }
    }

    func updateHover(_ local: Point) {
        let next = target(at: local)
        let overRest = Self.restRect.contains(local)
        let overSound = Self.soundRect.contains(local)
        guard next != hover || overRest != restHot || overSound != soundHot else { return }
        hover = next
        restHot = overRest
        soundHot = overSound
        if next != nil || restHot || soundHot { art.play("move") }
        needsDisplay = true
    }

    override func mouseDown(with event: NSEvent) {
        let point = convert(event.locationInWindow, from: nil)
        if Self.restRect.contains(point) { toggleRest?(); return }
        if Self.soundRect.contains(point) { toggleFireSound?(); return }
        guard let t = target(at: point) else { return }
        choose?(t.hero, t.checkbox)
    }
    override func rightMouseDown(with event: NSEvent) { close?() }

    override func paint(_ ctx: CGContext) {
        ctx.saveGState()
        defer { ctx.restoreGState() }
        ctx.setShouldAntialias(false)
        func fill(_ box: Rect, _ ink: NSColor) {
            ctx.setFillColor(ink.cgColor)
            ctx.fill(box)
        }
        let outer = Rect(origin: .zero, size: Self.size)
        fill(outer, .black)
        fill(outer.insetBy(dx: 2, dy: 2), .white)
        fill(outer.insetBy(dx: 5, dy: 5), .black)

        for hero in Hero.allCases {
            let top = Target(hero: hero, checkbox: false).rect
            let bottom = Target(hero: hero, checkbox: true).rect
            let focused = !restHot && !soundHot && (hover?.hero ?? source) == hero
            let checked = selected.contains(hero)
            let toggleHot = hover == Target(hero: hero, checkbox: true)
            let x = top.midX
            let color = hero.color
            if focused {
                let area = (toggleHot ? bottom : top).insetBy(dx: 2, dy: 2)
                fill(area, color)
                fill(area.insetBy(dx: 2, dy: 2), .black)
            }
            let name = art.frame(hero.key + "_name")
            let nameX = x + (focused && !toggleHot ? 10 : 0)
            let opacity: CGFloat = checked || focused ? 1 : 0.70
            let nameY = 112 + Self.footer
            name.draw(ctx, at: Point(x: nameX, y: nameY), scale: 2, opacity: opacity)
            art.frame(hero.key + "_face").draw(ctx, at: Point(x: x, y: 74 + Self.footer), scale: 2, opacity: opacity)
            if focused {
                let heartX = toggleHot ? x - 26 : nameX - 12 - CGFloat(name.image.width)
                art.frame("soul").draw(ctx, at: Point(x: heartX, y: toggleHot ? bottom.midY : nameY), scale: 1)
            }
            let box = Rect(x: x - 10, y: bottom.midY - 10, width: 20, height: 20)
            fill(box, checked || toggleHot ? color : .lightGray)
            if checked {
                // Pixel steps keep the tick sharp on displays at either backing scale.
                for i in 0..<7 {
                    let y = bottom.midY - 5 + CGFloat(abs(i - 2)) * 2
                    fill(Rect(x: x - 8 + CGFloat(i) * 2, y: y, width: 4, height: 4), .black)
                }
            } else {
                fill(box.insetBy(dx: 2, dy: 2), .black)
            }
        }
        paintFooter(ctx)
    }

    private func paintFooter(_ ctx: CGContext) {
        let gold = NSColor(srgbRed: 1, green: 0.78, blue: 0.33, alpha: 1)
        let ember = NSColor(srgbRed: 0.99, green: 0.32, blue: 0.10, alpha: 1)
        let dark = NSColor(srgbRed: 0.20, green: 0.085, blue: 0.035, alpha: 1)
        func button(_ rect: Rect, active: Bool, hot: Bool, pixels: [String]) {
            let box = rect.insetBy(dx: 3, dy: 3)
            ctx.setFillColor((hot ? gold : active ? ember : dark).cgColor)
            ctx.fill(box)
            ctx.setFillColor((active || hot ? dark : .black).cgColor)
            ctx.fill(box.insetBy(dx: 2, dy: 2))
            if hot { art.frame("soul").draw(ctx, at: Point(x: box.midX - 34, y: box.midY), scale: 1) }
            let inks: [Character:NSColor] = ["r": ember, "y": gold, "w": .white, "x": .systemRed, "g": .lightGray]
            let left = box.midX - CGFloat(pixels[0].count)
            let top = box.midY + CGFloat(pixels.count) - 2
            for (row, line) in pixels.enumerated() {
                for (column, value) in line.enumerated() {
                    guard let ink = inks[value] else { continue }
                    ctx.setFillColor(ink.cgColor)
                    ctx.fill(Rect(x: left + CGFloat(column * 2), y: top - CGFloat(row * 2), width: 2, height: 2))
                }
            }
        }
        let flame = ["....r.....","....rr....","...rrr....","...ryrr.r.","..rryrrrr.",
                     ".rryyyryr.",".ryyyyyyrr","rryyywyyyr","ryyywwwyyr","rrywwwwyr.",
                     ".rrywwyr..","..rrrrr..."]
        let speaker = ["......ww....yy..",".....www.....yy.","....wwww......yy","...wwwww.yy...yy",
                       "wwwwwwww..yy..yy","wwwwwwww..yy..yy","wwwwwwww..yy..yy","wwwwwwww..yy..yy",
                       "...wwwww.yy...yy","....wwww......yy",".....www.....yy.","......ww....yy.."]
        let silent = ["......gg........",".....ggg........","....gggg........","...ggggg..xx..xx",
                      "gggggggg...xxxx.","gggggggg....xx..","gggggggg....xx..","gggggggg...xxxx.",
                      "...ggggg..xx..xx","....gggg........",".....ggg........","......gg........"]
        button(Self.restRect, active: resting, hot: restHot, pixels: flame)
        button(Self.soundRect, active: fireSoundOn, hot: soundHot, pixels: fireSoundOn ? speaker : silent)
    }
}
