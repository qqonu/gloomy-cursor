import Foundation
import CoreGraphics
import ImageIO
@main struct M{static func main(){
 let dir=CommandLine.arguments[1]
 for (n,px) in [("16x16",16),("16x16@2x",32),("32x32",32),("32x32@2x",64),("128x128",128),("128x128@2x",256),("256x256",256),("256x256@2x",512),("512x512",512),("512x512@2x",1024)]{
  let c=CGContext(data:nil,width:px,height:px,bitsPerComponent:8,bytesPerRow:0,space:CGColorSpace(name:CGColorSpace.sRGB)!,bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
  let u=Double(px)/1024; c.scaleBy(x:u,y:u)
  let r=BearRig();r.elev=0;r.headOnly=true;var p=Pose();p.headPitch=0
  c.translateBy(x:512,y:512);c.scaleBy(x:10.4,y:10.4);c.translateBy(x:0,y:-67);r.draw(c,p)
  let d=CGImageDestinationCreateWithURL(URL(fileURLWithPath:"\(dir)/icon_\(n).png") as CFURL,"public.png" as CFString,1,nil)!;CGImageDestinationAddImage(d,c.makeImage()!,nil);CGImageDestinationFinalize(d)}
}}
