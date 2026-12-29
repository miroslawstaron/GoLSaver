#pragma once

#include <algorithm>
#include <cmath>
#include <cstdint>
#include <random>
#include <vector>

namespace verdant {

enum class Style { Glyphs, Binary, Dots };

struct Settings {
    Style style = Style::Glyphs;
    int size = 1;
    int speed = 1;
    int brightness = 1;
};

inline bool survives(int n) { return n == 2 || n == 3; }

inline int symbol(Style style, int neighbors) {
    if (style == Style::Binary) return survives(neighbors) ? 1 : 0;
    return style == Style::Glyphs ? neighbors : 0;
}

inline double smooth(double t) {
    t = std::clamp(t, 0.0, 1.0);
    return t * t * (3 - 2 * t);
}

inline double light(int age) {
    return age ? 0.34 + 0.66 / (1 + (age - 1) * 0.22) : 0;
}

// A torus of cell ages. Zero means dead. Ages saturate so a stable block
// never becomes bright again due to integer overflow.
class Life {
public:
    int width, height;
    std::vector<uint8_t> cells, previous;
    int population = 0, births = 0;

    Life(int w, int h) : width(w), height(h), cells(w * h), previous(w * h) {}

    int neighbors(int i) const {
        int x = i % width, row = i - x;
        int above = row == 0 ? (height - 1) * width : row - width;
        int below = row == (height - 1) * width ? 0 : row + width;
        int left = x == 0 ? width - 1 : x - 1;
        int right = x + 1 == width ? 0 : x + 1;
        return (cells[above + left] > 0) + (cells[above + x] > 0) + (cells[above + right] > 0)
             + (cells[row + left] > 0) + (cells[row + right] > 0)
             + (cells[below + left] > 0) + (cells[below + x] > 0) + (cells[below + right] > 0);
    }

    void step() {
        population = births = 0;
        for (int i = 0; i < width * height; ++i) {
            int age = cells[i], n = neighbors(i);
            bool alive = age ? survives(n) : n == 3;
            previous[i] = alive ? static_cast<uint8_t>(std::min(255, age + 1)) : 0;
            population += alive;
            births += alive && age == 0;
        }
        cells.swap(previous);
    }

    // Add colonies outside the camera, keeping both generations at the
    // center so growth never replaces a visible cell or its fade history.
    void expand(int w, int h, std::mt19937 &rng) {
        std::vector<uint8_t> next(w * h), old(w * h);
        int dx = (w - width) / 2, dy = (h - height) / 2;
        for (int y = 0; y < h; ++y) {
            for (int x = 0; x < w; ++x) {
                int i = y * w + x;
                if (x >= dx && x < dx + width && y >= dy && y < dy + height) {
                    int src = (y - dy) * width + x - dx;
                    next[i] = cells[src];
                    old[i] = previous[src];
                } else {
                    next[i] = old[i] = (rng() & 255) < 38;
                }
            }
        }
        width = w;
        height = h;
        cells.swap(next);
        previous.swap(old);
    }

    void seed(std::mt19937 &rng) {
        std::uniform_real_distribution<double> unit(0, 1);
        double phase = unit(rng) * 6.283185307179586;
        for (int y = 0; y < height; ++y) {
            for (int x = 0; x < width; ++x) {
                double density = 0.235 + 0.13 * std::sin(phase + x * 0.19 + y * 0.13)
                                       + 0.09 * std::cos(y * 0.31 - x * 0.12 - phase);
                cells[y * width + x] = unit(rng) < density;
            }
        }
        for (int i = 0; i < 6; ++i) step();
    }
};

class Viewport {
    int stage = 0;
    double since = -1, transition = 0;
    const double capacity;
    static constexpr double duration = 5;

    double spacing(int level) const {
        constexpr double zoom[] = {1, 1.5, 2.15, 3};
        return std::max<double>(minimum, initial / zoom[level]);
    }

public:
    const int initial, minimum;
    Viewport(double w, double h, int pitch)
        : capacity(w * h / (pitch * pitch)), initial(pitch), minimum(std::max(6, (pitch + 2) / 3)) {}

    void reset() { stage = 0; since = -1; transition = 0; }

    double pitch(double time) const {
        if (!stage) return initial;
        if (stage == 4) {
            double t = smooth((time - transition) / 22);
            return std::pow(spacing(3), 1 - t);
        }
        double from = spacing(stage - 1);
        return from + (spacing(stage) - from) * smooth((time - transition) / duration);
    }

    void observe(double time, int count) {
        constexpr double thresholds[] = {0.085, 0.135, 0.21, 0.30};
        if (stage == 4 ||
            time < (stage == 0 ? 2 : transition + duration)) return;
        if (count < capacity * std::min(thresholds[stage], 0.06 * std::pow(initial / spacing(stage), 2) + 0.025)) since = -1;
        else if (since < 0) since = time;
        else if (time - since >= 1) {
            ++stage;
            transition = time;
            since = -1;
        }
    }
};

class Field {
    static constexpr double fade = 2.4;
    const double width, height;
    const Style style;
    std::mt19937 rng;
    Viewport camera;
    Life life;
    std::vector<uint8_t> glyph;
    double rate, intensity, start = 0, end = 0, lastStep = 0;
    int quiet = 0;

    static int initialPitch(double w, double h, int size) {
        constexpr double scales[] = {0.75, 1, 1.4};
        double base = std::max(10.0, std::min(w, h) / 41.0);
        return std::clamp(static_cast<int>(std::round(base * scales[size])), 8, 80);
    }

    // Leave the last shape in place when a cell dies so it can fade away.
    void updateSymbols() {
        if (glyph.size() != life.cells.size()) glyph.resize(life.cells.size());
        for (int i = 0; i < life.width * life.height; ++i) {
            if (life.cells[i]) glyph[i] = static_cast<uint8_t>(symbol(style, life.neighbors(i)));
        }
    }

    void restart(double now) {
        life = Life(std::max(12, static_cast<int>(std::ceil(width / camera.minimum)) + 48),
                    std::max(10, static_cast<int>(std::ceil(height / camera.minimum)) + 48));
        life.seed(rng);
        camera.reset();
        quiet = 0;
        start = lastStep = now;
        end = now + std::uniform_int_distribution<int>(65, 90)(rng);
        updateSymbols();
    }

    // x and y are offsets to the cell's top left corner, in grid units.
    template<class Visitor>
    void visit(double elapsed, double pitch, Visitor visitCell) const {
        double left = (life.width - width / pitch) / 2 + elapsed * 0.09;
        double top = (life.height - height / pitch) / 2 + elapsed * 0.06;
        for (int y = static_cast<int>(std::floor(top)); y < top + height / pitch; ++y) {
            int row = (y % life.height) * life.width;
            for (int x = static_cast<int>(std::floor(left)); x < left + width / pitch; ++x)
                visitCell(row + x % life.width, x - left, y - top);
        }
    }

    int visiblePopulation(double elapsed) const {
        double pitch = camera.pitch(elapsed);
        int count = 0;
        visit(elapsed, pitch, [&](int i, double x, double y) {
            if (life.cells[i] && x >= -0.5 && y >= -0.5 &&
                (x + 0.5) * pitch < width && (y + 0.5) * pitch < height) ++count;
        });
        return count;
    }

public:
    Field(double w, double h, Settings settings, uint32_t seed)
        : width(w), height(h), style(settings.style), rng(seed),
          camera(w, h, initialPitch(w, h, settings.size)),
          life(0, 0) {
        constexpr double rates[] = {1.6, 3, 5}, levels[] = {0.4, 0.74, 1};
        rate = rates[settings.speed];
        intensity = levels[settings.brightness];
        restart(0);
    }

    double currentPitch(double now) const { return camera.pitch(now - start); }

    // The host supplies elapsed seconds. After sleep, skip missed cycles.
    template<class DrawCell>
    void render(double now, DrawCell drawCell) {
        if (now >= end || now < lastStep) restart(now);
        while ((now - lastStep) * rate >= 1) {
            lastStep += 1 / rate;
            double elapsed = lastStep - start;
            double nextPitch = camera.pitch(elapsed + 1 / rate);
            int w = life.width, h = life.height;
            if (width / nextPitch + 32 > w && w < width)
                w = std::min(static_cast<int>(width), std::max(2 * w, static_cast<int>(width / nextPitch) + 48));
            if (height / nextPitch + 32 > h && h < height)
                h = std::min(static_cast<int>(height), std::max(2 * h, static_cast<int>(height / nextPitch) + 48));
            if (w != life.width || h != life.height) life.expand(w, h, rng);
            life.step();
            if (camera.pitch(elapsed) > 7) updateSymbols();
            int visible = visiblePopulation(elapsed);
            camera.observe(elapsed, visible);
            bool sparse = !life.births || life.population < life.cells.size() * 0.025 || !visible;
            quiet = sparse ? quiet + 1 : 0;
            if (quiet > rate * 4) end = std::min(end, now + fade);
        }
        double t = smooth((now - lastStep) * rate);
        double brightness = intensity * smooth((now - start) / fade) * smooth((end - now) / fade);
        double pitch = camera.pitch(now - start);
        visit(now - start, pitch, [&](int i, double x, double y) {
            if (!life.cells[i] && !life.previous[i]) return;
            double level = brightness * (light(life.previous[i]) * (1 - t) + light(life.cells[i]) * t);
            if (level >= 1.0 / 64)
                drawCell((x + 0.5) * pitch, (y + 0.5) * pitch, pitch, pitch <= 7 ? 0 : glyph[i], level);
        });
    }
};

} // namespace verdant
