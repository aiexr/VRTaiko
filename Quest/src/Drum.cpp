#include "Drum.hpp"
#include <algorithm>
#include <cmath>

namespace vr
{
Rotation inverse(Rotation q) { return {-q.x, -q.y, -q.z, q.w}; }

Rotation operator*(Rotation a, Rotation b)
{
    return {a.w*b.x + a.x*b.w + a.y*b.z - a.z*b.y,
            a.w*b.y - a.x*b.z + a.y*b.w + a.z*b.x,
            a.w*b.z + a.x*b.y - a.y*b.x + a.z*b.w,
            a.w*b.w - a.x*b.x - a.y*b.y - a.z*b.z};
}

Point rotate(Rotation q, Point p)
{
    auto v = q * Rotation{p.x, p.y, p.z, 0} * inverse(q);
    return {v.x, v.y, v.z};
}

Key Stroke::update(Stick stick, int hand)
{
    Point p = stick.tip-Head;
    Point from = last;
    last = p;
    if (!stick.tracked) { armed=false; return None; }
    float z = dot(p,Normal), before = dot(from,Normal);
    if (z > .025f) armed = true;
    if (!armed || z > 0 || before <= 0) return None;
    armed = false;
    // Swept crossing catches fast strikes without relying on a frame inside the drum.
    Point delta = p-from;
    if (dot(delta,delta) > .40f*.40f) return None;
    Point impact = from+delta*(before/(before-z));
    float r2 = dot(impact,impact);
    if (r2 > Rim*Rim) return None;
    return r2 <= Skin*Skin ? (hand ? J : F) : (hand ? K : D);
}

void Drum::resetTracking()
{
    input = {};
    strokes[0] = strokes[1] = {};
    keys = {};
    direction = None;
}

void Drum::update(Input next, float dt)
{
    keys = {};
    tick = false;
    if (dt > .08f) strokes[0] = strokes[1] = {};
    for (int h=0; h<2; ++h)
    {
        flash[h] = std::max(0.f,flash[h]-dt);
        keys[h] = strokes[h].update(next.sticks[h],h);
        if (keys[h] == None) continue;
        rim[h] = keys[h]==D || keys[h]==K;
        flash[h] = .10f;
        ++(rim[h] ? ka : don);
    }
    if (next.back && !input.back)
    {
        keys[2] = Escape;
        metronome = false;
        don = ka = 0;
    }
    else if (next.ok && !input.ok)
    {
        keys[2] = Enter;
        metronome = !metronome;
        phase = 0;
        tick = metronome;
    }
    float magnitude = std::max(std::abs(next.x),std::abs(next.y));
    if (magnitude < .35f) direction = None;
    if (magnitude > .65f && direction == None)
    {
        direction = std::abs(next.x) > std::abs(next.y) ? (next.x>0 ? Right : Left)
                                                       : (next.y>0 ? UpArrow : Down);
        keys[3] = direction;
        tempo = std::clamp(tempo+((direction==Right || direction==UpArrow) ? 5 : -5),40,220);
    }
    if (metronome)
    {
        phase += dt*tempo/60;
        if (phase>=1) { phase -= std::floor(phase); tick=true; }
    }
    input = next;
}
}
