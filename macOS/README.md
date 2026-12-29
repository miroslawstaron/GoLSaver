# Verdant for macOS

This folder builds two native screen savers for Intel and Apple silicon Macs. The build targets macOS 12 and later and uses [Apple’s Screen Saver framework](https://developer.apple.com/documentation/screensaver).

**Verdant** shows the evolving field. **Verdant Guide** adds a slow perspective crawl along the right edge. Each pass is followed by 30 seconds with just the field. The text comes from [Guide.txt](../shared/Guide.txt).

## Build and install

1. On a Mac with Xcode Command Line Tools, open Terminal in the repository root and run `bash macOS/build.sh`. Keep the sibling `shared` folder alongside `macOS`.
2. The script runs the simulation tests, compiles both universal bundles, signs them locally, and loads each preview and settings panel in a test host. Use a graphical login session for the preview test.
3. Double-click `macOS/build/Verdant.saver` or `macOS/build/Verdant Guide.saver` and follow the installation prompt. Select the screen saver in System Settings. Each has its own symbol, starting size, speed, brightness, and color preferences. Green, Sepia, and Ice blue tint the field and the Guide text together.

The [macOS build workflow](../.github/workflows/macos.yml) produces zipped bundles for testing. They are ad hoc signed, without Developer ID signing or notarization. macOS may block downloaded builds. Building from source on your Mac is the recommended installation path.

## How it works

The simulation in `Verdant.hpp` uses B3/S23 rules. Each field opens at the chosen starting size. A new cell just beyond an edge triggers a single smooth pullback if it grew from a visible neighbor. With enough crossings, the symbols transition to dots and can reach one physical pixel per cell, including on Retina displays. The field resets its zoom during a fade to black.

The guide covers the rules and patterns described in [Martin Gardner’s 1970 column](https://www.ibiblio.org/lifepatterns/october1970.html), the [glider](https://conwaylife.com/wiki/Glider), and the [Gosper glider gun](https://conwaylife.com/wiki/Gosper_glider_gun).
