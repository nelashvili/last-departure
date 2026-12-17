import AppKit

let output=URL(fileURLWithPath:CommandLine.arguments[1])
for (id, name) in [("sava","Sava"),("ivo","Ivo"),("talla","Talla"),("officer","Watch officer"),("ryn","Ryn Vale"),("courier","Courier"),("ref4","Resident 4"),("mira","Mira")] {
    let bitmap=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:1440,pixelsHigh:82,bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current=NSGraphicsContext(bitmapImageRep:bitmap)!
    let gold=NSColor(srgbRed:0.97,green:0.76,blue:0.51,alpha:1)
    let silver=NSColor(srgbRed:0.69,green:0.79,blue:0.84,alpha:1)
    NSColor(srgbRed:0.058,green:0.09,blue:0.11,alpha:1).setFill()
    NSRect(x:0,y:0,width:1440,height:82).fill()
    func title(_ label:String,_ x:Int,_ y:Int,_ size:CGFloat,_ color:NSColor,_ space:CGFloat){
        let attributes:[NSAttributedString.Key:Any]=[.font:NSFont.systemFont(ofSize:size,weight:.medium),.foregroundColor:color,.kern:space]
        let rect=(label as NSString).size(withAttributes:attributes)
        (label as NSString).draw(at:NSPoint(x:CGFloat(x)-rect.width/2,y:CGFloat(y)-rect.height/2),withAttributes:attributes)
    }
    title("BEFORE",360,42,21,silver,4)
    title("AFTER",1080,42,21,gold,4)
    title("LAST DEPARTURE",720,60,11,gold,2.6)
    title(name,720,30,25,.white,0)
    NSGraphicsContext.restoreGraphicsState()
    try bitmap.representation(using:.png,properties:[:])!.write(to:output.appendingPathComponent(id+".png"))
}
