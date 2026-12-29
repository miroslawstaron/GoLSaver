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
    Life before = glider;
    glider.expand(16, 14);
    for (int i = 0; i < 64; ++i) {
        int j = (3 + i / 8) * 16 + 4 + i % 8;
        assert(glider.cells[j] == before.cells[i] && glider.previous[j] == before.previous[i]);
    }
    for (int i = 0; i <= 8; ++i) {
        assert(symbol(Style::Glyphs, i) == i);
        assert(symbol(Style::Binary, i) == (i == 2 || i == 3));
        assert(symbol(Style::Dots, i) == 0);
    }
    // The lines rotate in place or extend one cell outside a 6x6 viewport.
    for (int i = 0; i < 4; ++i) {
        Life edge(12, 12);
        int start = (i < 2) ? 5 * 12 + (i ? 8 : 3) : (i == 2 ? 3 : 8) * 12 + 5;
        int stride = i < 2 ? 12 : 1;
        edge.cells[start - stride] = edge.cells[start] = edge.cells[start + stride] = 1;
        edge.step();
        assert(crossedEdge(edge, 3, 3, 6, 6));
        assert(!crossedEdge(edge, 1, 1, 10, 10));
    }
    Life offscreen(12, 12);
    offscreen.cells[1 * 12 + 4] = offscreen.cells[1 * 12 + 5] = offscreen.cells[1 * 12 + 6] = 1;
    offscreen.step();
    assert(!crossedEdge(offscreen, 3, 3, 6, 6));
    Viewport camera(53);
    camera.observe(60, false);
    assert(camera.pitch(60) == 53);
    camera.observe(61, true);
    assert(camera.pitch(61) == 53 && camera.pitch(62) < 53);
    assert(camera.pitch(65) == camera.pitch(150) && camera.pitch(150) > 40);
    for (int i = 0; i < 30; ++i) camera.observe(160 + i * 3, true);
    assert(camera.pitch(260) == 1);
    camera.reset();
    assert(camera.pitch(0) == 53);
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
        assert(draws && field.currentPitch(55) >= 1);
        field.render(50000, draw);
        assert(field.currentPitch(50000) == 12);
    }
    std::cout << "Life, symbols, field growth, pixel zoom, fades and restart passed.\n";
}
