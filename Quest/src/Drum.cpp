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

Key Stroke::update(Stick stick, int hand, Point head)
{
    Point p = stick.tip-head;
    Point from = last;
    last = p;
    if (!stick.tracked) { armed=false; return None; }
    float z = dot(p,Normal), before = dot(from,Normal);
    // Allow for float rounding when subtracting the world-space drum center.
    if (z >= .025f-1.e-7f) armed = true;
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
    sticks[0] = sticks[1] = {};
    pointers[0] = pointers[1] = {};
    strokes[0] = strokes[1] = {};
    flash[0] = flash[1] = 0;
    keys = {};
    tick = false;
    direction = None;
    syncControls = true;
    repeat = 0;
}

void Drum::update(Input next, float dt)
{
    keys = {};
    tick = false;
    // Latch held controls across mode changes, recenter and focus loss. A held
    // Apply or Cancel must not become Enter or Escape on the next frame.
    bool openOrReset = next.pitch && !input.pitch && !syncControls;
    bool ok = next.ok && !input.ok && !syncControls;
    bool back = next.back && !input.back && !syncControls;
    if (installation != InstallPhase::Off)
    {
        // Consume all controller events before gameplay, including held A on retry.
        if (installFailed()) keys[2] = back ? Escape : ok ? Enter : None;
        input = next;
        syncControls = false;
        return;
    }
    float magnitude = std::max(std::abs(next.x),std::abs(next.y));
    Key move = None;
    if (magnitude < .35f) { direction = None; repeat = 0; }
    if (magnitude > .65f && direction == None)
    {
        direction = std::abs(next.x) > std::abs(next.y) ? (next.x>0 ? Right : Left)
                                                       : (next.y>0 ? UpArrow : Down);
        if (!syncControls) move = direction;
    }
    SetupPointer click;
    for (int h=0; h<2; ++h)
    {
        pointers[h] = pitch.editing ? SetupPointer::aim(next.hands[h]) : SetupPointer{};
        if (!syncControls && !openOrReset && !ok && !back && next.trigger[h] && !input.trigger[h]
            && click.action==Action::None) click=pointers[h];
    }
    input = next;
    syncControls = false;
    bool consume = pitch.editing || openOrReset;
    if (consume)
    {
        // Ignore simultaneous gameplay controls on entry. Repeat only a tilt
        // begun inside the editor, and never carry it into gameplay.
        int step = 0;
        int rowMove = move==Down ? 1 : move==UpArrow ? -1 : 0;
        if (click.action!=Action::None)
        {
            repeat = 0;
            rowMove = click.row<0 ? 0 : click.row-pitch.row;
            step = click.action==Action::More ? 1 : click.action==Action::Less ? -1 : 0;
            ok = click.action==Action::Save;
            back = click.action==Action::Cancel;
            openOrReset = click.action==Action::Reset;
        }
        else if (pitch.editing && !openOrReset && !ok && !back)
        {
            if (move == Left || move == Right)
            {
                step = move == Right ? 1 : -1;
                repeat = .45f;
            }
            else if (repeat > 0 && (direction == Right ? next.x : -next.x) > .65f)
            {
                repeat -= dt;
                if (repeat <= 0) { step = direction == Right ? 1 : -1; repeat = .10f; }
            }
        }
        else repeat = 0;
        pitch.adjust(openOrReset,ok,back,step,openOrReset ? 0 : rowMove);
        strokes[0] = strokes[1] = {};
        flash[0] = flash[1] = 0;
    }
    for (int h=0; h<2; ++h) sticks[h] = pitch.pose(next.hands[h]);
    if (consume) return;

    if (dt > .08f) strokes[0] = strokes[1] = {};
    for (int h=0; h<2; ++h)
    {
        flash[h] = std::max(0.f,flash[h]-dt);
        keys[h] = strokes[h].update(sticks[h],h,pitch.head());
        if (keys[h] == None) continue;
        rim[h] = keys[h]==D || keys[h]==K;
        flash[h] = .10f;
        ++(rim[h] ? ka : don);
    }
    if (back)
    {
        keys[2] = Escape;
        metronome = false;
        don = ka = 0;
    }
    else if (ok)
    {
        keys[2] = Enter;
        metronome = !metronome;
        phase = 0;
        tick = metronome;
    }
    if (move != None)
    {
        keys[3] = move;
        tempo = std::clamp(tempo+((move==Right || move==UpArrow) ? 5 : -5),40,220);
    }
    if (metronome)
    {
        phase += dt*tempo/60;
        if (phase>=1) { phase -= std::floor(phase); tick=true; }
    }
}
}
