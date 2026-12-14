import AppKit

// Use the same unmodified SOUL sprite as the in-app character selector.
let path = URL(fileURLWithPath:"Resources/sprites/soul/00.png")
let source = CGImageSourceCreateWithURL(path as CFURL, nil)!
let soul = CGImageSourceCreateImageAtIndex(source, 0, nil)!
func icon(_ width: Int, tray: Bool = false) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:width,pixelsHigh:width,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
    let ctx = NSGraphicsContext(bitmapImageRep:rep)!.cgContext
    let size = CGFloat(width)
    let inset = tray ? 0 : (size * 0.0625).rounded()
    if !tray {
        let bounds = CGRect(x:inset,y:inset,width:size-inset*2,height:size-inset*2)
        let r = size * 0.19
        ctx.addPath(CGPath(roundedRect:bounds,cornerWidth:r,cornerHeight:r,transform:nil))
        ctx.setFillColor(NSColor.black.cgColor)
        ctx.fillPath()
    }
    ctx.interpolationQuality = .none
    ctx.setShouldAntialias(false)
    let side = tray ? size : (size * 0.625).rounded()
    let pad = ((size-side)/2).rounded()
    ctx.draw(soul,in:CGRect(x:pad,y:pad,width:side,height:side))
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
