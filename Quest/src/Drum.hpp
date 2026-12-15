#pragma once
#include <array>
#include <cstdint>

namespace vr
{
struct Rotation { float x=0, y=0, z=0, w=1; };
struct Point { float x=0, y=0, z=0; };
Rotation inverse(Rotation q);
Rotation operator*(Rotation a, Rotation b);
Point rotate(Rotation q, Point p);
inline Point operator+(Point a, Point b) { return {a.x+b.x,a.y+b.y,a.z+b.z}; }
inline Point operator-(Point a, Point b) { return {a.x-b.x,a.y-b.y,a.z-b.z}; }
inline Point operator*(Point a, float s) { return {a.x*s,a.y*s,a.z*s}; }
inline float dot(Point a, Point b) { return a.x*b.x+a.y*b.y+a.z*b.z; }

// Metres in the player's initial yaw frame. Rendering and collision share this plane.
constexpr Point Head{0,-.48f,-.62f}, Normal{0,.8f,.6f}, Up{0,.6f,-.8f};
constexpr float Skin=.205f, Rim=.258f;

// USB usages consumed by CInputKeyboard_Android.TouchKeyDown.
enum Key : uint8_t { None=0, D=7, F=9, J=13, K=14, Enter=40, Escape=41,
                     Right=79, Left=80, Down=81, UpArrow=82 };
struct Stick
{
    Point base, tip;
    bool tracked=false;
};
struct Input
{
    Stick sticks[2];
    bool ok=false, back=false, center=false;
    float x=0, y=0;
};
struct Stroke
{
    Point last;
    bool armed=false;
    Key update(Stick stick, int hand);
};
struct Drum
{
    Input input;
    Stroke strokes[2];
    Key direction=None;
    std::array<Key,4> keys{};
    float flash[2]{};
    bool rim[2]{};
    bool metronome=false;
    int tempo=120, don=0, ka=0;
    float phase=0;
    bool tick=false;
    void resetTracking();
    void update(Input next, float dt);
};
}
