import AppKit
import AVFAudio

typealias Point = CGPoint
typealias Rect = CGRect

extension Point {
    static func + (a: Point, b: Point) -> Point { Point(x: a.x+b.x, y: a.y+b.y) }
    static func - (a: Point, b: Point) -> Point { Point(x: a.x-b.x, y: a.y-b.y) }
    static func * (a: Point, b: CGFloat) -> Point { Point(x: a.x*b, y: a.y*b) }
    var length: CGFloat { hypot(x,y) }
    var pixel: Point { Point(x: x.rounded(), y: y.rounded()) }
    static func polar(_ angle: CGFloat, _ length: CGFloat) -> Point {
        Point(x: cos(angle)*length, y: sin(angle)*length)
    }
    func clamped(_ box: Rect) -> Point {
        Point(x: min(max(x, box.minX), box.maxX), y: min(max(y, box.minY), box.maxY))
    }
}

enum Hero: Int, CaseIterable {
    case kris, susie, ralsei
    var key: String { ["kris","susie","ralsei"][rawValue] }
    var title: String { ["크리스","수지","랄세이"][rawValue] }
    var height: CGFloat { [38,43,41][rawValue] }
    var color: NSColor {
        let rgb = [0x00a2e8, 0xea79c8, 0xb5e61d][rawValue]
        return NSColor(srgbRed: CGFloat(rgb >> 16)/255, green: CGFloat((rgb >> 8)&255)/255,
                       blue: CGFloat(rgb&255)/255, alpha: 1)
    }
}

struct Cel {
    let image: CGImage
    let origin: Point
    func draw(_ ctx: CGContext, at: Point, scale: CGFloat, flip: Bool = false,
              angle: CGFloat = 0, stretch: CGFloat = 1, opacity: CGFloat = 1) {
        guard opacity > 0, scale > 0, stretch > 0 else { return }
        ctx.saveGState()
        ctx.setAlpha(min(opacity,1))
        ctx.interpolationQuality = .none
        ctx.setShouldAntialias(false)
        ctx.translateBy(x: at.x.rounded(), y: at.y.rounded())
        ctx.rotate(by: angle)
        ctx.scaleBy(x: flip ? -scale : scale, y: scale * stretch)
        ctx.draw(image, in: Rect(x: -origin.x, y: origin.y-CGFloat(image.height),
                                 width: CGFloat(image.width), height: CGFloat(image.height)))
        ctx.restoreGState()
    }
}

final class Library {
    struct Source: Decodable { let file: String; let x,y: CGFloat }
    struct Index: Decodable { let sprites: [String:[Source]]; let sounds: [String:String] }
    let frames: [String:[Cel]]
    private var players: [String:AVAudioPlayer] = [:]
    var muted = false { didSet { if muted { players.values.forEach { $0.stop() } } } }
    var played: ((String) -> Void)?
    init(folder: URL) throws {
        let index = try JSONDecoder().decode(Index.self, from: Data(contentsOf: folder.appendingPathComponent("manifest.json")))
        frames = try index.sprites.mapValues { group in
            try group.map { source in
                let path = folder.appendingPathComponent(source.file)
                guard let data = CGImageSourceCreateWithURL(path as CFURL, nil),
                      let image = CGImageSourceCreateImageAtIndex(data, 0, nil) else {
                    throw CocoaError(.fileReadCorruptFile, userInfo: [NSFilePathErrorKey:path.path])
                }
                return Cel(image: image, origin: Point(x: source.x, y: source.y))
            }
        }
        for (id, file) in index.sounds {
            let player = try AVAudioPlayer(contentsOf: folder.appendingPathComponent(file))
            player.enableRate = id == "voice"
            if id == "fire" { player.numberOfLoops = -1 }
            players[id] = player
        }
    }
    func frame(_ name: String, _ index: Int = 0) -> Cel {
        guard let strip = frames[name], !strip.isEmpty else { preconditionFailure("Missing art \(name)") }
        return strip[index % strip.count]
    }
    func play(_ key: String) {
        played?(key)
        guard !muted, let p = players[key] else { return }
        p.currentTime = 0
        if key == "voice" { p.rate = Float.random(in: 0.95...1.05) }
        p.volume = ["fire":0.65, "voice":0.36, "move":0.24, "charge":0.33, "hit":0.37][key] ?? 0.47
        #if QA
        p.volume = 0
        #endif
        p.play()
    }
    var firePlaying: Bool { players["fire"]?.isPlaying == true }
    func stop(_ key: String) {
        players[key]?.stop()
        players[key]?.currentTime = 0
    }
    func cancel(_ hero: Hero, paused: inout [AVAudioPlayer]) {
        let keys: [Hero:[String]] = [.kris:["sword"], .susie:["charge","swing","hit"], .ralsei:["voice","cast","heal"]]
        for id in keys[hero] ?? [] {
            paused.removeAll { $0 === players[id] }
            stop(id)
        }
    }
    func freeze() -> [AVAudioPlayer] {
        let active = players.filter { $0.key != "fire" && $0.value.isPlaying }.map(\.value)
        active.forEach { $0.pause() }
        return active
    }
}

final class Overlay: NSPanel {
    init(size: CGSize, passive: Bool = false) {
        super.init(contentRect: Rect(origin: .zero, size: size), styleMask: [.borderless, .nonactivatingPanel],
                   backing: .buffered, defer: false)
        level = .floating
        isOpaque = false
        backgroundColor = .clear
        hasShadow = false
        hidesOnDeactivate = false
        isMovable = false
        isReleasedWhenClosed = false
        collectionBehavior = [.canJoinAllSpaces, .stationary, .fullScreenAuxiliary, .ignoresCycle]
        ignoresMouseEvents = passive
        animationBehavior = .none
        acceptsMouseMovedEvents = true
    }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    func present(at position: Point) {
        if frame.origin != position.pixel { setFrameOrigin(position.pixel) }
        if !isVisible { orderFrontRegardless() }
    }
}

class Canvas: NSView {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    override func draw(_ dirtyRect: NSRect) {
        guard let ctx = NSGraphicsContext.current?.cgContext else { return }
        ctx.clear(dirtyRect)
        paint(ctx)
    }
    func paint(_ ctx: CGContext) {}
    func pointer(_ e: NSEvent) -> Point { window!.convertPoint(toScreen: e.locationInWindow) }
}
