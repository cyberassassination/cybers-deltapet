import AppKit

/// The logs are the origin. Character panels remain the only input targets.
final class Campfire: Canvas {
    let panel = Overlay(size: CGSize(width:1,height:1), passive:true)
    var center = Point.zero
    var unit: CGFloat = 2
    var tick = 0
    var boost = 0
    var seats: [Hero:Point] = [:]
    let previous: [Hero:Point]
    let origin = Point(x:62,y:25)

    init(pets: [Companion]) {
        previous = Dictionary(uniqueKeysWithValues:pets.map { ($0.hero,$0.feet) })
        super.init(frame:.zero)
        panel.title = "모닥불"
        panel.level = NSWindow.Level(rawValue:NSWindow.Level.floating.rawValue+1)
        panel.contentView = self
    }
    required init?(coder: NSCoder) { fatalError("Programmatic view") }

    func layout(_ active: Set<Hero>, scale: CGFloat) {
        unit = scale
        panel.setContentSize(CGSize(width:124*unit,height:106*unit))
        let left = Point(x:-33,y:8), right = Point(x:33,y:8)
        let middle = Point(x:0,y:25)
        seats.removeAll()
        if active.count == 3 {
            seats = [.kris:left,.susie:right,.ralsei:middle]
        } else if active.count == 2 {
            let pair = [Hero.kris,.ralsei,.susie].filter { active.contains($0) }
            seats = [pair[0]:left,pair[1]:right]
        } else if let h = active.first {
            seats[h] = h == .ralsei ? middle : left
        }
        needsDisplay = true
    }

    func move(to target: Point, party: Party, on display: Rect? = nil) {
        let r = display ?? party.screen(target)
        var scene = Rect(x:-17,y:-6,width:34,height:42)
        for seat in seats.values {
            scene = scene.union(Rect(x:seat.x-16,y:seat.y-1,width:32,height:42))
        }
        let margin: CGFloat = 5
        center = target.clamped(Rect(x:r.minX+margin-scene.minX*unit,y:r.minY+margin-scene.minY*unit,
                                     width:r.width-scene.width*unit-2*margin,
                                     height:r.height-scene.height*unit-2*margin)).pixel
        for pet in party.pets {
            guard let offset = seats[pet.hero] else { continue }
            pet.feet = center+offset*unit
            pet.needsDisplay = true
        }
    }

    func advance(_ pets: [Companion]) {
        tick = (tick+1) % 180000
        if boost > 0 { boost -= 1 }
        if tick.isMultiple(of:3) {
            needsDisplay = true
            for pet in pets where seats[pet.hero] != nil { pet.needsDisplay = true }
        }
    }

    func seatedPose(_ h: Hero) -> (String,Int,Bool) {
        let time = CGFloat(tick)/30
        let phase = (time + (h == .kris ? 0.34:1.64)).truncatingRemainder(dividingBy:4.35)
        let hair = phase < 0.83 ? 0 : phase < 1.48 ? 1 : phase < 2.41 ? 2 : phase < 3.16 ? 1 : 0
        let flip = (seats[h]?.x ?? 0) > 0
        switch h {
        case .kris:
            let glance = (time+3).truncatingRemainder(dividingBy:15.4) < 0.94
            return (glance ? "kris_glance":"kris_sit",hair,flip)
        case .susie:
            let glance = (time+7).truncatingRemainder(dividingBy:12.8) < 1.14
            return (glance ? "susie_glance":"susie_sit",hair,flip)
        case .ralsei:
            let t = time.truncatingRemainder(dividingBy:16)
            let index = (4.6..<6.2).contains(t) ? 1 : (9.5..<10.1).contains(t) ? 2 : (10.1..<11.7).contains(t) ? 3 : 0
            return ("ralsei_sit",index,flip)
        }
    }

    private var flicker: CGFloat {
        let t = CGFloat(tick/3)
        return 0.90 + 0.08*sin(t*1.8) + 0.06*sin(t*0.71) + CGFloat(boost)/90
    }

    // Warm light only reaches the opaque pixels on the side facing the fire.
    func light(_ ctx: CGContext, body: Rect, hero: Hero) {
        let x = seats[hero]?.x ?? 0
        let start = Point(x:x == 0 ? body.midX : x < 0 ? body.maxX : 0, y:0)
        let colors = [NSColor(srgbRed:1,green:0.47,blue:0.18,alpha:0.31*flicker).cgColor,
                      NSColor(srgbRed:1,green:0.25,blue:0.08,alpha:0).cgColor] as CFArray
        ctx.saveGState()
        ctx.setBlendMode(.sourceAtop)
        let g = CGGradient(colorsSpace:CGColorSpace(name:CGColorSpace.sRGB),colors:colors,locations:nil)!
        ctx.drawRadialGradient(g,startCenter:start,startRadius:0,endCenter:start,endRadius:38*unit,options:[])
        ctx.restoreGState()
    }

    override func paint(_ ctx: CGContext) {
        ctx.saveGState()
        defer { ctx.restoreGState() }
        ctx.scaleBy(x:unit,y:unit)
        ctx.translateBy(x:origin.x,y:origin.y)
        let t = CGFloat(tick/3)
        let heat = flicker
        func glow(_ pos: Point, _ radius: CGFloat, _ alpha: CGFloat, squash: CGFloat = 1) {
            let colors = [NSColor(srgbRed:1,green:0.58,blue:0.12,alpha:alpha*heat).cgColor,
                          NSColor(srgbRed:1,green:0.25,blue:0.04,alpha:alpha*heat*0.38).cgColor,
                          NSColor(srgbRed:1,green:0.23,blue:0.04,alpha:0).cgColor] as CFArray
            let g = CGGradient(colorsSpace:CGColorSpace(name:CGColorSpace.sRGB),colors:colors,locations:nil)!
            ctx.saveGState()
            ctx.translateBy(x:pos.x,y:pos.y)
            ctx.scaleBy(x:1,y:squash)
            ctx.drawRadialGradient(g,startCenter:.zero,startRadius:0,endCenter:.zero,endRadius:radius,options:[])
            ctx.restoreGState()
        }
        ctx.setShouldAntialias(false)
        func box(_ x: Int,_ y: Int,_ w: Int,_ h: Int,_ rgb: Int,_ alpha: CGFloat = 1) {
            ctx.setFillColor(red:CGFloat(rgb>>16)/255,green:CGFloat((rgb>>8)&255)/255,
                             blue:CGFloat(rgb&255)/255,alpha:alpha)
            ctx.fill(Rect(x:x,y:y,width:w,height:h))
        }
        for seat in seats.values {
            let x = Int(seat.x), y = Int(seat.y)
            box(x-12,y-1,24,3,0x1c1024,0.25)
            box(x-9,y-2,18,1,0x1c1024,0.16)
        }
        box(-15,-3,30,5,0x211329,0.34)
        box(-11,-4,22,1,0x211329,0.22)
        glow(Point(x:0,y:9),55,0.17,squash:0.46)
        glow(.zero,46,0.35,squash:0.42)
        glow(Point(x:0,y:10),32,0.38)
        // A low ring of basalt with copper-lit upper edges.
        func stone(_ x:Int,_ y:Int,_ w:Int) {
            box(x,y,w,3,0x27192c); box(x+1,y+3,w-2,1,0x27192c)
            box(x+1,y+1,w-2,2,0x685060); box(x+1,y+2,w-3,1,0xab7462)
            box(x+2,y+3,w-4,1,0xf29553)
        }
        for x in [-12,-6,0,6] { stone(x,3,6) }
        for x in -10...10 {
            let y = 2+Int((CGFloat(x)*0.19).rounded())
            box(x,y-2,1,6,0x361727); box(x,y,1,3,0x934328)
            box(x,y+2,1,1,0xff8940)
            box(x,2-y,1,5,0x381623); box(x,3-y,1,3,0x713120)
            box(x,5-y,1,1,0xce5a25)
        }
        // Separate rising flame tips with hand-stepped contours and a white-hot core.
        func tongue(_ x:Int,_ base:Int,_ height:Int,_ width:CGFloat,_ phase:CGFloat,_ ink:Int) {
            for row in 0..<height {
                let u = CGFloat(row)/CGFloat(height)
                let drift = (1.8*sin(phase + u*5 - t*0.84)+1.2*sin(phase+t*0.43))*u
                let radius = Int((width*pow(1-u,0.83)*(0.8+0.2*sin(u*7+phase+t))).rounded())
                box(x+Int(drift.rounded())-radius,base+row,2*radius+1,1,ink)
            }
        }
        let height = Int(17*heat + 2*sin(t*0.88))
        tongue(-5,3,10+Int(3*sin(t)),4,0,0xe53d20)
        tongue(5,3,12+Int(3*cos(t*0.65)),4,1,0xf24718)
        tongue(0,3,height+2,7,1.7,0xff5716)
        tongue(-4,3,10+Int(2*sin(t)),3,0.3,0xff9e16)
        tongue(4,3,9+Int(2*cos(t)),3,1,0xffac24)
        tongue(0,3,height,6,1.7,0xffa419)
        tongue(-1,3,Int(10*heat),5,1.2,0xffec55)
        tongue(2,3,6+Int(2*sin(t)),3,0.4,0xffec55)
        tongue(0,3,Int(6*heat),3,2,0xfffed1)
        for (x,y,w) in [(-16,0,6),(-12,-3,7),(-6,-5,6),(0,-5,7),(7,-3,6),(11,0,5)] {
            stone(x,y,w)
        }
        for i in 0..<(boost>0 ? 10 : 5) {
            let a = CGFloat(i)
            let duration = 19+CGFloat((i*7)%17)
            let progress = (t+a*7).truncatingRemainder(dividingBy:duration)/duration
            let y = 10+progress*(19+CGFloat((i*13)%17))
            let x = 5*sin(a*13)+sin(t*0.32+a)*3+progress*(i%2==0 ? 8:-8)
            let fade = sin(.pi*progress)*0.95
            box(Int(x),Int(y),1,i%3==0 ? 2:1,i%2==0 ? 0xffde63:0xff8430,fade)
        }
    }
}
