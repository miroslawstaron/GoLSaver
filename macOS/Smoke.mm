#import <ScreenSaver/ScreenSaver.h>
#include <cstdio>

int main(int argc, char **argv) {
    @autoreleasepool {
        if (argc != 3) return 1;
        [NSApplication sharedApplication];
        NSBundle *bundle = [NSBundle bundleWithPath:[NSString stringWithUTF8String:argv[1]]];
        Class viewClass = bundle.principalClass;
        if (![viewClass isSubclassOfClass:ScreenSaverView.class]) return 2;
        if (atoi(argv[2]) && ![bundle URLForResource:@"Guide" withExtension:@"txt"]) return 3;
        NSRect rect = NSMakeRect(0, 0, 640, 360);
        ScreenSaverView *view = [[viewClass alloc] initWithFrame:rect isPreview:YES];
        if (!view.hasConfigureSheet || !view.configureSheet) return 4;
        NSImage *image = [[NSImage alloc] initWithSize:rect.size];
        [image lockFocus];
        [view drawRect:rect];
        NSBitmapImageRep *bitmap = [[NSBitmapImageRep alloc] initWithFocusedViewRect:rect];
        [image unlockFocus];
        int lit = 0;
        for (NSInteger y = 0; y < bitmap.pixelsHigh; y += 3)
            for (NSInteger x = 0; x < bitmap.pixelsWide; x += 3) {
                NSColor *color = [[bitmap colorAtX:x y:y] colorUsingColorSpace:NSColorSpace.sRGBColorSpace];
                if (color.greenComponent > 0.1 && color.greenComponent > color.redComponent) ++lit;
            }
        printf("%s preview: %d green samples\n", argv[1], lit);
        return lit > 10 ? 0 : 5;
    }
}
