#import <ScreenSaver/ScreenSaver.h>
#import <CoreText/CoreText.h>
#include "Verdant.hpp"
#include <memory>

#ifndef VERDANT_GUIDE
#define VERDANT_GUIDE 0
#endif

// Each plug-in needs a distinct Objective-C class if the host loads both.
#if VERDANT_GUIDE
#define VerdantModule VerdantGuideView
#else
#define VerdantModule VerdantView
#endif

using verdant::Field;

static CGPathRef makeSymbol(verdant::Style style, int n) {
    CGMutablePathRef path = CGPathCreateMutable();
    auto line = [&](double x1, double y1, double x2, double y2) {
        CGPathMoveToPoint(path, nullptr, x1, y1);
        CGPathAddLineToPoint(path, nullptr, x2, y2);
    };
    if (style == verdant::Style::Dots) {
        CGPathAddEllipseInRect(path, nullptr, CGRectMake(-6, -6, 12, 12));
    } else if (style == verdant::Style::Binary) {
        if (n == 0) {
            CGPathAddEllipseInRect(path, nullptr, CGRectMake(-4.5, -7, 9, 14));
            line(0, -0.5, 0, 0.5);
        } else {
            line(-4, -4, 0, -7);
            line(0, -7, 0, 7);
            line(-4, 7, 4, 7);
        }
    } else if (n == 0) {
        CGPathAddEllipseInRect(path, nullptr, CGRectMake(-5, -5, 10, 10));
    } else if (n == 1) {
        line(0, -6, 0, 6);
    } else if (n == 2) {
        line(-6, -3, 6, -3);
        line(-6, 3, 6, 3);
    } else {
        for (int k = 0; k < n; ++k) {
            double a = 6.283185307179586 * k / n;
            double radius = n == 3 ? 8 : 7;
            double x = radius * std::sin(a), y = -radius * std::cos(a) + (n == 3 ? 1.5 : 0);
            if (n >= 7) line(x * 0.39, y * 0.39, x, y);
            else if (!k) CGPathMoveToPoint(path, nullptr, x, y);
            else CGPathAddLineToPoint(path, nullptr, x, y);
        }
        if (n < 7) CGPathCloseSubpath(path);
    }
    return path;
}

struct Tint { double r, g, b; };
static constexpr Tint colors[] = {{81, 236, 142}, {242, 188, 116}, {106, 200, 239}};

#if VERDANT_GUIDE
// Retain the font's kerning. Tilt each glyph inward according to its
// horizontal position so both sides of the text converge on the horizon.
static void drawLine(NSString *text, NSFont *font, CGFloat center, CGFloat height, double z) {
    NSAttributedString *string = [[NSAttributedString alloc] initWithString:text
        attributes:@{NSFontAttributeName:font}];
    CTLineRef line = CTLineCreateWithAttributedString((__bridge CFAttributedStringRef)string);
    CGFloat halfWidth = CTLineGetTypographicBounds(line, nullptr, nullptr, nullptr) / 2;
    double sx = 1 - 0.80 * z, sy = sx * (0.87 - 0.28 * z);
    CFArrayRef runs = CTLineGetGlyphRuns(line);
    CGContextRef ctx = NSGraphicsContext.currentContext.CGContext;
    CGContextBeginPath(ctx);
    for (CFIndex r = 0; r < CFArrayGetCount(runs); ++r) {
        auto run = static_cast<CTRunRef>(CFArrayGetValueAtIndex(runs, r));
        auto face = static_cast<CTFontRef>(CFDictionaryGetValue(CTRunGetAttributes(run), kCTFontAttributeName));
        CFIndex count = CTRunGetGlyphCount(run);
        std::vector<CGGlyph> glyphs(count);
        std::vector<CGPoint> positions(count);
        CTRunGetGlyphs(run, CFRangeMake(0, 0), glyphs.data());
        CTRunGetPositions(run, CFRangeMake(0, 0), positions.data());
        for (CFIndex k = 0; k < count; ++k) {
            double x = positions[k].x - halfWidth;
            double dy = (positions[k].y - font.capHeight / 2) * sy;
            CGAffineTransform transform = CGAffineTransformMake(sx, 0, -0.8 * x * sy / height, sy,
                center + x * (sx - 0.8 * dy / height), height * z + dy);
            CGPathRef path = CTFontCreatePathForGlyph(face, glyphs[k], &transform);
            if (path) { CGContextAddPath(ctx, path); CGPathRelease(path); }
        }
    }
    CGContextFillPath(ctx);
    CFRelease(line);
}

static void drawGuide(NSArray<NSString *> *lines, NSSize size, double seconds, Tint tint) {
    if (!lines.count) return;
    const double gap = 1.35, travel = 28;
    double duration = (lines.count - 1) * gap + travel;
    double time = std::fmod(seconds, duration + 30);
    if (time >= duration) return;

    double width = std::min(size.width * 0.435, size.height * 0.82);
    double center = size.width - 0.52 * width;
    double opacity = verdant::smooth(std::min(time, duration - time) / 2);
    NSGradient *shade = [[NSGradient alloc] initWithStartingColor:[NSColor colorWithWhite:0 alpha:0]
        endingColor:[NSColor colorWithWhite:0 alpha:opacity * 0.96]];
    [shade drawInRect:NSMakeRect(size.width - width * 1.14, 0, width * 0.32, size.height) angle:0];
    [[NSColor colorWithWhite:0 alpha:opacity * 0.96] setFill];
    NSRectFillUsingOperation(NSMakeRect(size.width - width * 0.82, 0, width * 0.82, size.height),
                             NSCompositingOperationSourceOver);

    for (NSUInteger i = 0; i < lines.count; ++i) {
        double q = (time - i * gap) / travel;
        NSString *text = lines[i];
        if (q <= 0 || q >= 1 || !text.length) continue;
        double z = q / (0.65 + 0.35 * q);
        double fade = verdant::smooth(z / 0.08) * verdant::smooth((1 - z) / 0.20);
        bool heading = [text hasPrefix:@"#"];
        if (heading) text = [text substringFromIndex:1];
        double em = width * (heading ? 0.064 : 0.055);
        NSFont *font = [NSFont systemFontOfSize:em weight:heading ? NSFontWeightBold : NSFontWeightMedium];
        auto channel = [&](double value) { return (heading ? value : 58 + 0.6 * value) / 255; };
        [[NSColor colorWithSRGBRed:channel(tint.r) green:channel(tint.g) blue:channel(tint.b) alpha:fade] setFill];
        drawLine(text, font, center, size.height * 0.94, z);
    }
}
#endif

@interface VerdantModule : ScreenSaverView
@end

@implementation VerdantModule {
    std::unique_ptr<Field> _field;
    std::vector<uint32_t> _pixels;
    verdant::Settings _settings;
    NSSize _size;
    NSTimeInterval _epoch;
    CGPathRef _paths[9];
    ScreenSaverDefaults *_defaults;
    NSPanel *_panel;
    NSArray<NSSegmentedControl *> *_controls;
    NSArray<NSString *> *_keys;
#if VERDANT_GUIDE
    NSArray<NSString *> *_lines;
#endif
}

- (instancetype)initWithFrame:(NSRect)frame isPreview:(BOOL)preview {
    self = [super initWithFrame:frame isPreview:preview];
    if (self) {
        self.animationTimeInterval = preview ? 1.0 / 20 : 1.0 / 30;
        NSBundle *bundle = [NSBundle bundleForClass:[VerdantModule class]];
        _defaults = [ScreenSaverDefaults defaultsForModuleWithName:bundle.bundleIdentifier];
        _keys = @[@"Style", @"Size", @"Speed", @"Brightness", @"Palette"];
        [_defaults registerDefaults:@{@"Style":@0, @"Size":@1, @"Speed":@1, @"Brightness":@1, @"Palette":@0}];
#if VERDANT_GUIDE
        NSURL *url = [bundle URLForResource:@"Guide" withExtension:@"txt"];
        NSString *text = [NSString stringWithContentsOfURL:url encoding:NSUTF8StringEncoding error:nullptr];
        text = [text stringByReplacingOccurrencesOfString:@"\r" withString:@""];
        _lines = [[text stringByTrimmingCharactersInSet:NSCharacterSet.newlineCharacterSet]
                  componentsSeparatedByString:@"\n"];
#endif
    }
    return self;
}

- (BOOL)isOpaque { return YES; }
- (BOOL)isFlipped { return NO; }

- (void)dealloc {
    for (CGPathRef path : _paths) if (path) CGPathRelease(path);
}

- (int)option:(int)index {
    NSInteger number = [_defaults integerForKey:_keys[index]];
    return number >= 0 && number <= 2 ? static_cast<int>(number) : (index == 0 || index == 4 ? 0 : 1);
}

- (void)startAnimation {
    _field.reset();
    [super startAnimation];
}

- (void)stopAnimation {
    [super stopAnimation];
    _field.reset();
}

- (void)animateOneFrame {
    self.needsDisplay = YES;
}

- (void)drawRect:(NSRect)dirty {
    [[NSColor blackColor] setFill];
    NSRectFill(dirty);
    NSSize size = self.bounds.size;
    if (size.width < 1 || size.height < 1) return;
    NSTimeInterval now = NSProcessInfo.processInfo.systemUptime;
    NSSize pixels = [self convertSizeToBacking:size];
    int w = std::max(1, static_cast<int>(std::round(pixels.width)));
    int h = std::max(1, static_cast<int>(std::round(pixels.height)));
    if (!_field || !NSEqualSizes(pixels, _size)) {
        _settings = {static_cast<verdant::Style>([self option:0]), [self option:1], [self option:2], [self option:3], [self option:4]};
        _field = std::make_unique<Field>(w, h, _settings, arc4random());
        _size = pixels;
        _epoch = now;
        for (int i = 0; i < 9; ++i) {
            if (_paths[i]) CGPathRelease(_paths[i]);
            _paths[i] = makeSymbol(_settings.style, i);
        }
    }
    Tint tint = colors[_settings.palette];
    double seconds = now - _epoch + (self.isPreview ? 3 : 0);
    CGContextRef ctx = NSGraphicsContext.currentContext.CGContext;
    CGContextSaveGState(ctx);
    CGContextTranslateCTM(ctx, 0, size.height);
    CGContextScaleCTM(ctx, size.width / w, -size.height / h);
    CGContextSetLineCap(ctx, kCGLineCapRound);
    CGContextSetLineJoin(ctx, kCGLineJoinRound);

    // Batch paths by light level so the drawing cost scales with live cells.
    CGMutablePathRef groups[33] = {};
    CGFloat stroke = 1;
    bool raster = false;
    _field->render(seconds, [&](double x, double y, double pitch, int id, double value) {
        if (pitch <= 7) {
            if (!raster) {
                _pixels.assign(w * h, 0);
                raster = true;
            }
            int diameter = std::max(1, static_cast<int>(std::round(pitch * 0.53)));
            int left = static_cast<int>(std::floor(x)) - diameter / 2;
            int top = static_cast<int>(std::floor(y)) - diameter / 2;
            uint32_t color = (static_cast<uint32_t>(tint.r * value) << 16)
                           | (static_cast<uint32_t>(tint.g * value) << 8)
                           | static_cast<uint32_t>(tint.b * value);
            for (int j = std::max(0, top); j < std::min(h, top + diameter); ++j)
                for (int k = std::max(0, left); k < std::min(w, left + diameter); ++k)
                    _pixels[j * w + k] = color;
            return;
        }
        int level = static_cast<int>(std::round(value * 32));
        if (!groups[level]) groups[level] = CGPathCreateMutable();
        double scale = pitch / 24;
        stroke = std::max(0.85, scale * 1.85);
        CGAffineTransform transform = CGAffineTransformMake(scale, 0, 0, scale, x, y);
        CGPathAddPath(groups[level], &transform, _paths[id]);
    });
    for (int i = 1; i <= 32; ++i) {
        if (!groups[i]) continue;
        CGFloat l = i / (32.0 * 255);
        CGContextAddPath(ctx, groups[i]);
        CGContextSetLineWidth(ctx, 2.8 * stroke);
        CGContextSetRGBStrokeColor(ctx, tint.r * l / 8, tint.g * l / 8, tint.b * l / 8, 1);
        CGContextStrokePath(ctx);
        CGContextAddPath(ctx, groups[i]);
        if (_settings.style == verdant::Style::Dots) {
            CGContextSetRGBFillColor(ctx, tint.r * l, tint.g * l, tint.b * l, 1);
            CGContextFillPath(ctx);
        } else {
            CGContextSetLineWidth(ctx, stroke);
            CGContextSetRGBStrokeColor(ctx, tint.r * l, tint.g * l, tint.b * l, 1);
            CGContextStrokePath(ctx);
        }
        CGPathRelease(groups[i]);
    }
    CGContextRestoreGState(ctx);
    if (raster) {
        CGColorSpaceRef space = CGColorSpaceCreateWithName(kCGColorSpaceSRGB);
        CGContextRef buffer = CGBitmapContextCreate(_pixels.data(), w, h, 8, 4 * w, space,
            static_cast<uint32_t>(kCGBitmapByteOrder32Little) | kCGImageAlphaNoneSkipFirst);
        if (buffer) {
            CGImageRef image = CGBitmapContextCreateImage(buffer);
            CGContextSetInterpolationQuality(ctx, kCGInterpolationNone);
            CGContextDrawImage(ctx, self.bounds, image);
            CGImageRelease(image);
            CGContextRelease(buffer);
        }
        CGColorSpaceRelease(space);
    }
#if VERDANT_GUIDE
    drawGuide(_lines, size, seconds + (self.isPreview ? 16 : 0), tint);
#endif
}

- (BOOL)hasConfigureSheet { return YES; }

- (NSWindow *)configureSheet {
    if (!_panel) {
        _panel = [[NSPanel alloc] initWithContentRect:NSMakeRect(0, 0, 458, 322)
            styleMask:NSWindowStyleMaskTitled backing:NSBackingStoreBuffered defer:NO];
        _panel.title = VERDANT_GUIDE ? @"Verdant Guide" : @"Verdant";
        NSArray *labels = @[@"Symbols", @"Starting size", @"Speed", @"Brightness", @"Color"];
        NSArray *values = @[@[@"Glyphs", @"Binary", @"Dots"], @[@"Small", @"Medium", @"Large"],
                            @[@"Slow", @"Gentle", @"Quick"], @[@"Dim", @"Soft", @"Bright"],
                            @[@"Green", @"Sepia", @"Ice blue"]];
        NSMutableArray *controls = [NSMutableArray array];
        for (int i = 0; i < 5; ++i) {
            CGFloat y = 269 - 47 * i;
            NSTextField *label = [NSTextField labelWithString:labels[i]];
            label.frame = NSMakeRect(22, y + 3, 107, 21);
            [_panel.contentView addSubview:label];
            NSSegmentedControl *choice = [NSSegmentedControl segmentedControlWithLabels:values[i]
                trackingMode:NSSegmentSwitchTrackingSelectOne target:nil action:NULL];
            choice.frame = NSMakeRect(134, y, 300, 28);
            choice.segmentDistribution = NSSegmentDistributionFillEqually;
            choice.accessibilityLabel = labels[i];
            [_panel.contentView addSubview:choice];
            [controls addObject:choice];
        }
        _controls = [controls copy];
        NSButton *cancel = [NSButton buttonWithTitle:@"Cancel" target:self action:@selector(cancel:)];
        cancel.frame = NSMakeRect(236, 16, 98, 32);
        cancel.keyEquivalent = @"\033";
        [_panel.contentView addSubview:cancel];
        NSButton *save = [NSButton buttonWithTitle:@"Save" target:self action:@selector(save:)];
        save.frame = NSMakeRect(336, 16, 98, 32);
        save.keyEquivalent = @"\r";
        [_panel.contentView addSubview:save];
    }
    for (int i = 0; i < 5; ++i) _controls[i].selectedSegment = [self option:i];
    return _panel;
}

- (void)save:(id)sender {
    for (int i = 0; i < 5; ++i) [_defaults setInteger:_controls[i].selectedSegment forKey:_keys[i]];
    [_defaults synchronize];
    _field.reset();
    self.needsDisplay = YES;
    [_panel.sheetParent endSheet:_panel returnCode:NSModalResponseOK];
}

- (void)cancel:(id)sender {
    [_panel.sheetParent endSheet:_panel returnCode:NSModalResponseCancel];
}
@end
