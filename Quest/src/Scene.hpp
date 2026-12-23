#pragma once
#include "Drum.hpp"
#include <vector>
#include <string_view>

namespace vr
{
struct Vertex
{
    Point position;
    uint8_t r, g, b, a;
    float u = -1, v = -1;
};

class Scene
{
public:
    std::vector<Vertex> vertices;
    std::array<uint8_t,96> advance{};
    void draw(const Drum& game, float screenAspect=0, float seconds=0);
private:
    std::vector<Vertex> background;
    int good=0, ok=0, miss=0, judgment=0;
    float judgedAt=0;
    int lastCombo=0;
    float comboAt=0;
    int lastBalloon=0;
    float balloonAt=0;
    void drawBalloon(const Drum& game, float aspect, float seconds);
    void drawCombo(const Drum& game, float aspect, float seconds);
    void track(const Drum& game, float seconds);
    void terrace();
    void cabinet();
    void cabinetView(const Drum& game, float aspect, float seconds);
    void shell(Point center, Point half, float radius, unsigned color);
    void harbor(float seconds);
    void train(float seconds);
    void quad(Point a, Point b, Point c, Point d, unsigned color, uint8_t alpha=255);
    void text(float x, float y, float size, std::string_view line, unsigned color, float depth=-1.47f);
    void box(Point center, Point half, unsigned color);
    void cylinder(Point a, Point b, float radius, unsigned color, int sides=16);
};
}
