import CoreGraphics
import Foundation
import ImageIO
import UniformTypeIdentifiers

let size = 1024
let cs = CGColorSpace(name: CGColorSpace.sRGB)!
let ctx = CGContext(data: nil, width: size, height: size, bitsPerComponent: 8, bytesPerRow: 0,
                    space: cs, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)!
// y axis pointing down, like SVG
ctx.translateBy(x: 0, y: CGFloat(size)); ctx.scaleBy(x: 1, y: -1)

func rgb(_ hex: UInt32, _ a: CGFloat = 1) -> CGColor {
    CGColor(colorSpace: cs, components: [CGFloat((hex >> 16) & 0xff) / 255, CGFloat((hex >> 8) & 0xff) / 255, CGFloat(hex & 0xff) / 255, a])!
}

// Background: macOS icon grid (824px rounded square, inset 100px) with a soft drop shadow
let bg = CGRect(x: 100, y: 100, width: 824, height: 824)
let bgPath = CGPath(roundedRect: bg, cornerWidth: 185, cornerHeight: 185, transform: nil)
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: 12), blur: 28, color: rgb(0x000000, 0.35))
ctx.addPath(bgPath); ctx.setFillColor(rgb(0x2453D6)); ctx.fillPath()
ctx.restoreGState()
ctx.saveGState()
ctx.addPath(bgPath); ctx.clip()
let grad = CGGradient(colorsSpace: cs, colors: [rgb(0x35C6F0), rgb(0x2F7BF0), rgb(0x2440C8)] as CFArray, locations: [0, 0.5, 1])!
ctx.drawLinearGradient(grad, start: CGPoint(x: 300, y: 100), end: CGPoint(x: 724, y: 924), options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
// subtle top highlight
let hl = CGGradient(colorsSpace: cs, colors: [rgb(0xFFFFFF, 0.22), rgb(0xFFFFFF, 0)] as CFArray, locations: [0, 1])!
ctx.drawLinearGradient(hl, start: CGPoint(x: 512, y: 100), end: CGPoint(x: 512, y: 520), options: [])
ctx.restoreGState()

// Sync arrows: two arcs around the centre, each with an arrowhead
let c = CGPoint(x: 512, y: 512), r: CGFloat = 318, stroke: CGFloat = 50
func pt(_ deg: CGFloat, _ radius: CGFloat = r) -> CGPoint {
    let a = deg * .pi / 180; return CGPoint(x: c.x + radius * cos(a), y: c.y + radius * sin(a))
}
func arrow(from a0: CGFloat, to a1: CGFloat) {
    ctx.setStrokeColor(rgb(0xFFFFFF)); ctx.setLineWidth(stroke); ctx.setLineCap(.round)
    ctx.addArc(center: c, radius: r, startAngle: a0 * .pi / 180, endAngle: a1 * .pi / 180, clockwise: false)
    ctx.strokePath()
    // arrowhead: tip ahead along the circle, base across the stroke
    let tipAngle = a1 + 21
    let tip = pt(tipAngle)
    let inner = pt(a1, r - 64), outer = pt(a1, r + 64)
    ctx.move(to: inner); ctx.addLine(to: outer); ctx.addLine(to: tip); ctx.closePath()
    ctx.setFillColor(rgb(0xFFFFFF)); ctx.setLineJoin(.round); ctx.setLineWidth(14)
    ctx.drawPath(using: .fillStroke)
}
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: 6), blur: 14, color: rgb(0x0A1F66, 0.35))
ctx.beginTransparencyLayer(auxiliaryInfo: nil)   // one shadow for the whole shape, not per stroke
arrow(from: 204, to: 318)   // top arc, left -> right
arrow(from: 24, to: 138)    // bottom arc, right -> left
ctx.endTransparencyLayer()
ctx.restoreGState()

// Folder in the centre
ctx.saveGState()
ctx.setShadow(offset: CGSize(width: 0, height: 10), blur: 20, color: rgb(0x0A1F66, 0.40))
let tab = CGPath(roundedRect: CGRect(x: 337, y: 384, width: 140, height: 64), cornerWidth: 20, cornerHeight: 20, transform: nil)
let back = CGPath(roundedRect: CGRect(x: 337, y: 414, width: 350, height: 230), cornerWidth: 26, cornerHeight: 26, transform: nil)
ctx.beginTransparencyLayer(auxiliaryInfo: nil)
ctx.addPath(tab); ctx.addPath(back); ctx.setFillColor(rgb(0xD6E6FF)); ctx.fillPath()
ctx.endTransparencyLayer()
ctx.restoreGState()
let front = CGPath(roundedRect: CGRect(x: 337, y: 460, width: 350, height: 184), cornerWidth: 26, cornerHeight: 26, transform: nil)
ctx.addPath(front)
ctx.saveGState(); ctx.clip()
let fg = CGGradient(colorsSpace: cs, colors: [rgb(0xFFFFFF), rgb(0xEEF4FF)] as CFArray, locations: [0, 1])!
ctx.drawLinearGradient(fg, start: CGPoint(x: 512, y: 460), end: CGPoint(x: 512, y: 644), options: [])
ctx.restoreGState()

let image = ctx.makeImage()!
let url = URL(fileURLWithPath: CommandLine.arguments[1])
let dest = CGImageDestinationCreateWithURL(url as CFURL, UTType.png.identifier as CFString, 1, nil)!
CGImageDestinationAddImage(dest, image, nil); CGImageDestinationFinalize(dest)
