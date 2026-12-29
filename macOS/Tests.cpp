#include "Verdant.hpp"
#include <cassert>
#include <iostream>

using namespace verdant;

int main() {
    Life block(6, 6);
    for (int i : {0, 5, 30, 35}) block.cells[i] = 1;
    for (int i = 0; i < 300; ++i) block.step();
    assert(block.population == 4 && block.births == 0 && block.cells[0] == 255);
    Life glider(8, 8);
    for (int i : {1, 10, 16, 17, 18}) glider.cells[i] = 1;
    for (int i = 0; i < 4; ++i) glider.step();
    assert(glider.population == 5);
    for (int i : {1, 10, 16, 17, 18}) assert(glider.cells[i + 9]);
    std::mt19937 rng(42);
    Life before = glider;
    glider.expand(16, 14, rng);
    for (int i = 0; i < 64; ++i) {
        int j = (3 + i / 8) * 16 + 4 + i % 8;
        assert(glider.cells[j] == before.cells[i] && glider.previous[j] == before.previous[i]);
    }
    for (int i = 0; i <= 8; ++i) {
        assert(symbol(Style::Glyphs, i) == i);
        assert(symbol(Style::Binary, i) == (i == 2 || i == 3));
        assert(symbol(Style::Dots, i) == 0);
    }
    Viewport camera(3840, 2160, 53);
    for (int i = 0; i < 40; ++i) camera.observe(i / 4.0, 10);
    assert(camera.pitch(10) == 53);
    double previous = 53;
    for (int i = 40; i < 280; ++i) {
        double seconds = i / 4.0;
        camera.observe(seconds, 2000);
        double value = camera.pitch(seconds);
        assert(value >= 1 && value <= previous);
        previous = value;
    }
    assert(previous == 1);
    for (Style style : {Style::Glyphs, Style::Binary, Style::Dots}) {
        Field field(640, 360, {style, 1, 1, 1}, 42);
        int draws = 0;
        auto draw = [&](double x, double y, double p, int id, double l) {
            assert(x >= -p && x <= 640 + p && y >= -p && y <= 360 + p);
            assert(id >= 0 && id < 9 && l > 0 && l <= 0.741);
            ++draws;
        };
        field.render(0, draw);
        assert(!draws);
        for (int i = 1; i <= 55; ++i) field.render(i, draw);
        assert(draws && field.currentPitch(55) == 1);
        field.render(50000, draw);
        assert(field.currentPitch(50000) == 10);
    }
    std::cout << "Life, symbols, field growth, pixel zoom, fades and restart passed.\n";
}
