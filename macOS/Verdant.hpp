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
    int palette = 0;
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

    // Add empty space and keep both generations centered.
    void expand(int w, int h) {
        std::vector<uint8_t> next(w * h), old(w * h);
        int dx = (w - width) / 2, dy = (h - height) / 2;
        for (int y = 0; y < height; ++y) {
            int offset = (y + dy) * w + dx;
            std::copy_n(cells.begin() + y * width, width, next.begin() + offset);
            std::copy_n(previous.begin() + y * width, width, old.begin() + offset);
        }
        width = w;
        height = h;
        cells.swap(next);
        previous.swap(old);
    }

    void seed(std::mt19937 &rng, int columns, int rows) {
        std::uniform_real_distribution<double> unit(0, 1);
        double phase = unit(rng) * 6.283185307179586;
        int cx = width / 2, cy = height / 2;
        int rx = std::max(2, static_cast<int>(columns * 0.41));
        int ry = std::max(2, static_cast<int>(rows * 0.41));
        for (int y = cy - ry; y < cy + ry; ++y) {
            for (int x = cx - rx; x < cx + rx; ++x) {
                double density = 0.235 + 0.13 * std::sin(phase + x * 0.19 + y * 0.13)
                                       + 0.09 * std::cos(y * 0.31 - x * 0.12 - phase);
                cells[y * width + x] = unit(rng) < density;
            }
        }
        if (columns < 12 || rows < 10) {
            std::fill(cells.begin(), cells.end(), uint8_t{0});
            int c = cy * width + cx;
            for (int i : {c - width, c - width + 1, c - 1, c, c + width}) cells[i] = 1;
        }
        step();
    }
};

// Both generations are compared against the current camera. A surviving
// edge cell or a birth with no visible parent cannot initiate a zoom.
inline bool crossedEdge(const Life &life, double x, double y, double w, double h) {
    int left = static_cast<int>(std::ceil(x - 0.5)), right = static_cast<int>(std::ceil(x + w - 0.5)) - 1;
    int top = static_cast<int>(std::ceil(y - 0.5)), bottom = static_cast<int>(std::ceil(y + h - 0.5)) - 1;
    auto index = [&](int col, int row) {
        return (row + life.height) % life.height * life.width + (col + life.width) % life.width;
    };
    auto outward = [&](int col, int row) {
        if (life.cells[index(col, row)] != 1) return false;
        for (int j = std::max(top, row - 1); j <= std::min(bottom, row + 1); ++j)
            for (int k = std::max(left, col - 1); k <= std::min(right, col + 1); ++k)
                if (life.previous[index(k, j)]) return true;
        return false;
    };
    for (int i = left - 1; i <= right + 1; ++i)
        if (outward(i, top - 1) || outward(i, bottom + 1)) return true;
    for (int i = top; i <= bottom; ++i)
        if (outward(left - 1, i) || outward(right + 1, i)) return true;
    return false;
}

class Viewport {
    static constexpr double duration = 2.4;
    double from, target, transition;
public:
    const int initial;
    explicit Viewport(int pitch) : initial(pitch) { reset(); }
    void reset() { from = target = initial; transition = -duration; }
    double pitch(double time) const {
        return from + (target - from) * smooth((time - transition) / duration);
    }
    void observe(double time, bool crossed) {
        if (!crossed || target <= 1 || time < transition + duration) return;
        from = target;
        target = std::max(1.0, from / 1.18);
        transition = time;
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
        double base = std::max(10.0, std::min(w, h) / 29.0);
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
        int columns = static_cast<int>(width / camera.initial);
        int rows = static_cast<int>(height / camera.initial);
        life = Life(columns + 50, rows + 50);
        life.seed(rng, columns, rows);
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
          camera(initialPitch(w, h, settings.size)),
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
            if (w != life.width || h != life.height) life.expand(w, h);
            life.step();
            if (camera.pitch(elapsed) > 7) updateSymbols();
            double pitch = camera.pitch(elapsed);
            double cols = width / pitch, rows = height / pitch;
            camera.observe(elapsed, pitch > 1 && crossedEdge(life,
                (life.width - cols) / 2 + elapsed * 0.09, (life.height - rows) / 2 + elapsed * 0.06, cols, rows));
            bool sparse = !life.births || !visiblePopulation(elapsed);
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
