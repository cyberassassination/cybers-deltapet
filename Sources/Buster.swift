import AppKit

// One sample per game tick. The pointer is sampled on the release frame.
struct Buster {
    struct Sample { let p: Point; let angle: CGFloat }
    let path: [Sample]
    let scale: CGFloat
    var age = 0
    var arrival: Int { path.count - 1 }
    var finished: Bool { age >= arrival + 18 }
    init(from start: Point, to end: Point, scale: CGFloat, side: CGFloat) {
        self.scale = scale
        let delta = end - start
        let ticks = max(12, min(48, Int((sqrt(24*24 + 3*delta.length/scale*2) - 24)/1.5 + 0.5)))
        var points = [Sample]()
        if delta.length < 45*scale {
            // A stationary click would bury the entire spell in Susie's body.
            // Bend out and back to the same target for point-blank casts.
            let control = start + Point(x: side*119, y: 54)*scale
            for i in 0...ticks {
                let f = CGFloat(i)/CGFloat(ticks)
                let p = start*((1-f)*(1-f)) + control*(2*f*(1-f)) + end*(f*f)
                let v = (control-start)*(1-f) + (end-control)*f
                points.append(Sample(p:p, angle:atan2(v.y,v.x)))
            }
        } else {
            let total = CGFloat(ticks)*(24 + 0.75*CGFloat(ticks-1))
            var angle = atan2(delta.y,delta.x) - side * .pi/9
            var p = start
            for i in 0..<ticks {
                if i > 0 {
                    let desired = atan2(end.y-p.y,end.x-p.x)
                    angle += atan2(sin(desired-angle),cos(desired-angle))/4
                }
                points.append(Sample(p:p,angle:angle))
                p = p + .polar(angle, (24 + 1.5*CGFloat(i))*delta.length/total)
            }
            let error = end-p
            points = points.enumerated().map { i,s in
                let t = CGFloat(i)/CGFloat(ticks)
                return Sample(p:s.p + error*(t*t),angle:s.angle)
            }
            points.append(Sample(p:end,angle:angle))
        }
        path = points
    }
    func parts(_ emit: (Point,Int,CGFloat,CGFloat,CGFloat,CGFloat) -> Void) {
        let hit = CGFloat(max(0,age-arrival))
        for i in max(0,age-17)...min(age,arrival) {
            let a = CGFloat(age-i)
            let alpha = min(1,0.25*CGFloat(i+1))-0.2-0.04*a-0.07*hit
            let height = (1.7-0.1*a)*pow(0.9,hit)
            if alpha > 0 && height > 0 {
                emit(path[i].p,4+(age-i)/2,path[i].angle,scale,height*scale/2,alpha)
            }
        }
        if age < arrival {
            emit(path[age].p,age,path[age].angle,scale,scale,min(1,0.25*CGFloat(age+1)))
        } else {
            for drag: CGFloat in [0.75,0.8] {
                let radius = 12.5*scale*(1-pow(drag,hit))/(1-drag)
                for i in 0..<4 {
                    let angle = .pi/4 + .pi/2*CGFloat(i)
                    emit(path[arrival].p + .polar(angle,radius),arrival+Int(hit)/2,
                         angle, scale*pow(0.8,hit),scale,1-0.04*hit)
                }
            }
        }
    }
}

final class SpellCanvas: Canvas {
    var bolt: Buster?
    var art: Library!
    var offset = Point.zero
    func show(_ buster: Buster?, in panel: Overlay) {
        bolt = buster
        guard let b = bolt else { panel.orderOut(nil); return }
        var box = Rect.null
        b.parts { p,_,_,_,_,_ in
            box = box.union(Rect(origin:p,size:CGSize(width:1,height:1)))
        }
        box = box.insetBy(dx:-44*b.scale,dy:-44*b.scale).integral
        offset = box.origin
        panel.setFrame(box, display: false)
        needsDisplay = true
        if !panel.isVisible { panel.orderFrontRegardless() }
    }
    override func paint(_ ctx: CGContext) {
        bolt?.parts { p,cel,angle,sx,sy,opacity in
            art.frame("beam",cel).draw(ctx,at:p-offset,scale:sx,angle:angle,stretch:sy/sx,opacity:opacity)
        }
    }
}
