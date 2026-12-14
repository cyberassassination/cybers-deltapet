import AppKit

final class PoseCanvas: Canvas {
    weak var pet: Companion?
    override func paint(_ ctx: CGContext) { if let pet { pet.paintPose(ctx, at:pet.stagePivot) } }
}

final class Companion: Canvas {
    let hero: Hero
    unowned let party: Party
    let panel: Overlay
    let stage = Overlay(size:CGSize(width:1,height:1),passive:true)
    let large = PoseCanvas()
    var feet = Point.zero
    var home = Point.zero
    var destination: Point?
    var facing = "down"
    var wait = Int.random(in: 38...96)
    var stride = 0
    // The body window is empty during an action. Its dirty flag cannot
    // tell us whether the separate action window needs a new frame.
    var action: Int? {
        didSet {
            if (oldValue == nil) != (action == nil) { needsDisplay = true }
            if action != nil { large.needsDisplay = true }
        }
    }
    var side: CGFloat = 1
    var pressed: (point:Point, feet:Point, time:TimeInterval)?
    var dragged = false
    var scale: CGFloat { party.scale }
    var art: Library { party.art }
    var stagePivot: Point { Point(x:80,y:18)*scale }
    var pivot: Point { Point(x:body.width/2,y:2) }
    var body: Rect {
        if party.camp != nil {
            let h: CGFloat = hero == .ralsei ? 39 : 35
            return Rect(x:feet.x-15*scale,y:feet.y-2,width:30*scale,height:h*scale+4)
        }
        let w: CGFloat = hero == .susie ? 15 : 12
        return Rect(x:feet.x-w*scale, y:feet.y-2, width:2*w*scale, height:hero.height*scale+4)
    }

    init(_ hero: Hero, party: Party) {
        self.hero = hero
        self.party = party
        panel = Overlay(size: CGSize(width:1,height:1))
        super.init(frame: panel.frame)
        panel.contentView = self
        large.pet = self
        stage.contentView = large
        setAccessibilityElement(true)
        panel.title = hero.title
        setAccessibilityRole(.button)
        setAccessibilityLabel(hero.title)
        resize()
    }
    required init?(coder: NSCoder) { fatalError("Programmatic view") }
    func resize() {
        panel.setContentSize(body.size)
        stage.setContentSize(CGSize(width:160*scale,height:132*scale))
        needsDisplay = true
    }
    func sync(_ cursor: Point) {
        guard party.active.contains(hero), !party.hidden else {
            if panel.isVisible { panel.orderOut(nil) }
            if stage.isVisible { stage.orderOut(nil) }
            return
        }
        panel.present(at: feet-pivot)
        // Only the body receives events. Large animation cels and spells
        // render in passive panels, even if the pointer moves in one tick.
        if action != nil {
            let showing = !stage.isVisible
            stage.present(at:feet-stagePivot)
            if showing { large.display() }
        } else if stage.isVisible { stage.orderOut(nil) }
    }
    func place(_ p: Point) {
        stopAction()
        feet = party.limit(p, hero)
        home = feet
        rest(for: 90)
    }
    func rest(for ticks: Int) {
        destination = nil
        wait = ticks
        facing = "down"
        stride = 0
        needsDisplay = true
    }
    override func accessibilityPerformPress() -> Bool {
        guard action == nil && !party.chooser.isVisible else { return false }
        begin()
        return true
    }
    override func accessibilityPerformShowMenu() -> Bool {
        party.toggleChooser(self)
        return true
    }
    override func mouseDown(with e: NSEvent) {
        if party.chooser.isVisible { party.dismiss(); return }
        panel.orderFrontRegardless()
        pressed = (pointer(e), feet, e.timestamp)
        dragged = false
    }
    override func mouseDragged(with e: NSEvent) {
        guard let start = pressed else { return }
        let delta = pointer(e)-start.point
        guard dragged || delta.length >= 4 else { return }
        if let camp = party.camp, let seat = camp.seats[hero] {
            dragged = true
            camp.move(to:start.feet + delta - seat*scale,party:party)
            party.sync()
            return
        }
        if !dragged { stopAction(); rest(for: 90) }
        dragged = true
        feet = party.limit(start.feet+delta,hero)
        sync(pointer(e))
    }
    override func mouseUp(with e: NSEvent) {
        guard let start = pressed else { return }
        pressed = nil
        if dragged {
            if party.camp == nil { home = feet; party.save() }
        } else if e.timestamp-start.time < 0.33 && action == nil {
            begin()
        }
        dragged = false
    }
    override func rightMouseDown(with e: NSEvent) {
        if pressed == nil { party.toggleChooser(self) }
    }
    func begin() {
        if let camp = party.camp {
            camp.boost = 27
            camp.needsDisplay = true
            return
        }
        if hero == .susie && party.bolt != nil { return }
        side = facing == "left" || feet.x > party.screen(feet).maxX-55*scale ? -1 : 1
        rest(for: 50)
        action = 0
        sync(NSEvent.mouseLocation)
        if hero == .susie { art.play("charge") }
        if hero == .ralsei { art.play("voice") }
    }
    func stopAction() {
        if action != nil {
            if hero == .susie { art.stop("charge") }
            if hero == .ralsei { art.stop("voice") }
        }
        action = nil
        needsDisplay = true
    }
    func step(_ cursor: Point) {
        guard pressed == nil else { return }
        if let age = action {
            let t = age+1
            action = t
            switch hero {
            case .kris:
                if t == 3 { art.play("sword") }
                if t >= 20 { stopAction() }
            case .susie:
                if t <= 45 && abs(cursor.x-feet.x)>8 { side = cursor.x < feet.x ? -1 : 1 }
                if t == 45 {
                    art.stop("charge")
                    art.play("swing")
                    party.bolt = Buster(from: feet + Point(x:3*side,y:29)*scale,
                                        to:cursor,scale:scale,side:side)
                }
                if t >= 63 && (party.bolt.map { $0.age >= $0.arrival } ?? true) { stopAction() }
            case .ralsei:
                if [2,4,6,10,12,14].contains(t) { art.play("voice") }
                if t == 28 { art.play("cast") }
                if t == 44 { art.play("heal") }
                if t >= 65 { stopAction() }
            }
            return
        }
        guard !party.still else { return }
        if wait > 0 { wait -= 1; return }
        if destination == nil {
            let arena = party.screen(home)
            for _ in 0..<12 {
                let direction = Int.random(in:0...3)
                let axis = [Point(x:1,y:0),Point(x:-1,y:0),Point(x:0,y:1),Point(x:0,y:-1)][direction]
                let p = feet + axis * CGFloat.random(in:36...112)*scale
                if abs(p.x-home.x)>200*scale || abs(p.y-home.y)>85*scale || !arena.contains(p) { continue }
                let end = party.limit(p,hero)
                if (feet-end).length < 25 || party.occupied(end, byOtherThan:hero) { continue }
                facing = ["right","left","up","down"][direction]
                destination = end
                break
            }
        }
        guard let end = destination else { rest(for: 24); return }
        let delta = end-feet
        let speed = 0.83*scale
        if delta.length <= speed { rest(for:Int.random(in:42...142)); return }
        let next = feet + delta*(speed/delta.length)
        if party.occupied(next,byOtherThan:hero) && !party.occupied(feet,byOtherThan:hero) {
            rest(for:36)
            return
        }
        feet = next
        stride += 1
        if stride == 1 || stride % 6 == 0 { needsDisplay = true }
    }

    func pose() -> (String, Int, Bool) {
        if let camp = party.camp { return camp.seatedPose(hero) }
        guard let t = action else { return (hero.key+"_"+facing, (stride/6)%4, false) }
        switch hero {
        case .kris: return t < 3 ? ("kris_ready",0,side<0) : ("kris_swing",min(6,(t-3)/2),side<0)
        case .susie:
            if (35..<63).contains(t) { return ("susie_cast",(t-35)/2,side<0) }
            return ("susie_ready",t/5,side<0)
        case .ralsei:
            if t < 28 { return ("ralsei_blush",0,false) }
            if t < 36 { return ("ralsei_ready",(t-28)/2,side<0) }
            return ("ralsei_cast",min(10,(t-36)/2),side<0)
        }
    }
    override func paint(_ ctx: CGContext) {
        if action == nil {
            paintPose(ctx,at:pivot)
            party.camp?.light(ctx,body:bounds,hero:hero)
        }
    }
    func paintPose(_ ctx: CGContext, at pivot: Point) {
        let (name,index,flip) = pose()
        let frame = art.frame(name,index)
        frame.draw(ctx,at:pivot,scale:scale,flip:flip)
        guard let t = action else { return }
        if hero == .susie && t < 35 {
            // Draw inward sparks around the raised axe head during the charge.
            let axe = pivot + Point(x:19*side,y:46)*scale
            for i in 0..<6 {
                let age = (t+3*i)%18
                guard t+1 >= 3*i else { continue }
                let angle = CGFloat(i)*2.4+CGFloat(age)*0.035
                let point = axe + .polar(angle,CGFloat(18-age)*1.12*scale)
                art.frame("star",age/3).draw(ctx,at:point,scale:scale,opacity:0.85)
            }
        }
        if hero == .ralsei && (44..<64).contains(t) {
            for i in 0..<10 {
                let age = t-44-i/2
                guard (0..<16).contains(age) else { continue }
                let a = CGFloat(age)
                let sign: CGFloat = i.isMultiple(of:2) ? -1 : 1
                let p = Point(x:sign*(CGFloat(4+(i*7)%13)+a*0.55),
                              y:CGFloat(2+(i*13)%29)+a*(3.5+CGFloat(i%3)*0.4)-0.1*a*a)
                art.frame("sparkle",age/4).draw(ctx,at:pivot+p*scale,scale:scale*0.6,
                    angle:CGFloat(i)*2.4-max(0,a-5)*0.175,opacity:min(1,(16-a)/9))
            }
        }
    }
}
