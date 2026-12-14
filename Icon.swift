import AppKit

// Original pixel emblem. A little winged heart carries the three party colors.
func icon(_ width: Int, tray: Bool = false) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:width,pixelsHigh:width,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
    let ctx = NSGraphicsContext(bitmapImageRep:rep)!.cgContext
    func color(_ n:Int) -> CGColor { NSColor(srgbRed:CGFloat(n>>16)/255,green:CGFloat((n>>8)&255)/255,blue:CGFloat(n&255)/255,alpha:1).cgColor }
    let unit = CGFloat(width)/64
    ctx.scaleBy(x:unit, y:unit)
    if !tray {
        let silhouette = CGPath(roundedRect:CGRect(x:4,y:4,width:56,height:56),cornerWidth:13,cornerHeight:13,transform:nil)
        ctx.addPath(silhouette)
        ctx.clip()
        let gradient = CGGradient(colorsSpace:CGColorSpace(name:CGColorSpace.sRGB),colors:[color(0x080821),color(0x251245),color(0x493d90)] as CFArray,locations:[0,0.68,1])!
        ctx.drawLinearGradient(gradient,start:CGPoint(x:32,y:4),end:CGPoint(x:32,y:60),options:[])
        ctx.addPath(silhouette)
        ctx.setStrokeColor(color(0x7667bc));ctx.setLineWidth(1.4);ctx.strokePath()
    } else {
        ctx.translateBy(x:-8,y:-11)
        ctx.scaleBy(x:1.25,y:1.25)
    }
    ctx.setShouldAntialias(false)
    func rect(_ x:Int,_ y:Int,_ w:Int,_ h:Int,_ ink:Int){
        ctx.setFillColor(color(ink)); ctx.fill(CGRect(x:x,y:64-y-h,width:w,height:h))
    }
    func star(_ x:Int,_ y:Int,_ ink:Int) {
        rect(x-1,y-4,2,8,ink);rect(x-3,y-1,6,2,ink)
    }
    if !tray && width >= 32 {
        star(32,16,0xffdf72);star(17,43,0x6bf4ff);star(47,43,0xff75b6)
        rect(20,16,2,2,0xbfb0fe);rect(42,16,2,2,0xbfb0fe);rect(31,49,2,2,0x96ffc3)
    }
    for side in [false,true] {
        func feather(_ x:Int,_ y:Int,_ w:Int,_ ink:Int) {rect(side ? 64-x-w:x,y,w,2,ink)}
        for (i,x) in [8,8,10,12,16,12,14,18,16,18].enumerated() {
            let y = 20+i*2
            let right = min(26,12+i*5)
            feather(x,y+2,right-x,0x0c0b2b)
            feather(x,y,right-x,[4,7,9].contains(i) ? 0x87dffc : 0xfffaff)
        }
    }
    let heart = ["..rrr..rrr..",".rppprrpppr.","rwwppppppppr","rwpprrrrrrrr","rpprrrrrrrrd","rrrrrrrrrrrd",".rrrrrrrrrd.","..rrrrrrrd..","...rrrrrd...","....rrrd....",".....dd....."]
    for outline in [true,false] {
        for (i,row) in heart.enumerated() {
            for (j,v) in row.enumerated() where v != "." {
                let c:[Character:Int] = ["r":0xff234e,"d":0xc60544,"p":0xff5370,"w":0xffcbd1]
                if outline {rect(18+j*2,21+i*2,6,6,0x0d072a)}
                else {rect(20+j*2,23+i*2,2,2,c[v]!)}
            }
        }
    }
    return rep.representation(using:.png,properties:[:])!
}
let folder = URL(fileURLWithPath:CommandLine.arguments[1],isDirectory:true)
for size in [16,32,128,256,512] {
    for ratio in [1,2] {
        let name = "icon_\(size)x\(size)" + (ratio == 1 ? "" : "@2x") + ".png"
        try icon(size*ratio).write(to:folder.appendingPathComponent(name))
    }
}
if CommandLine.arguments.contains("--export") {
    try icon(72,tray:true).write(to:URL(fileURLWithPath:"packaging/Tray.png"))
    try icon(128).write(to:URL(fileURLWithPath:"docs/icon.png"))
    let sizes = [16,24,32,48,64,128,256]
    let images = sizes.map { icon($0) }
    var data = Data([0,0,1,0,UInt8(sizes.count),0])
    func word(_ value:Int) { withUnsafeBytes(of:UInt32(value).littleEndian) { data.append(contentsOf:$0) } }
    var offset = 6+16*images.count
    for (size,frame) in zip(sizes,images) {
        let n = UInt8(size%256)
        data.append(contentsOf:[n,n,0,0,1,0,32,0]);word(frame.count);word(offset)
        offset += frame.count
    }
    images.forEach { data.append($0) }
    try data.write(to:URL(fileURLWithPath:"Windows/Party.ico"))
}
