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
    const Stick previous=last;
    last=stick;
    if (!stick.tracked) { armed=false; return None; }

    // Sweep the striking half from tip to midpoint. At 34 cm the probes
    // are 5.3 mm apart, well inside the 12 mm radius of the stick.
    constexpr int intervals=32;
    constexpr float reach=Rim+StickRadius;
    constexpr float touch=FaceHeight+StickRadius;
    constexpr float lift=.025f-1.e-7f;
    Point tip=stick.tip-head, shaft=(stick.base-stick.tip)*.5f;
    Point oldTip=previous.tip-head, oldShaft=(previous.base-previous.tip)*.5f;
    auto jumped=[](Point delta) { return dot(delta,delta)>.40f*.40f; };
    if (jumped(tip-oldTip) || jumped((tip+shaft)-(oldTip+oldShaft))) armed=false;

    bool overDrum=false, raised=true;
    float first=2.f;
    Key hit=None;
    for (int i=0; i<=intervals; ++i)
    {
        float u=float(i)/intervals;
        Point now=tip+shaft*u;
        float height=dot(now,Normal);
        Point flat=now-Normal*height;
        if (dot(flat,flat)<=reach*reach)
        {
            overDrum=true;
            if (height<lift) raised=false;
        }
        if (!armed || height>touch) continue;
        Point from=oldTip+oldShaft*u;
        float before=dot(from,Normal);
        if (before<=touch) continue;
        float t=(before-touch)/(before-height);
        Point contact=from+(now-from)*t-Normal*touch;
        float r2=dot(contact,contact);
        if (r2>reach*reach) continue;
        // A tip can pass beyond the top of the drum before the shaft
        // lands. Only actual contact consumes the stroke. A flat strike
        // touching both regions simultaneously catches the hard rim.
        bool rim=r2>Skin*Skin;
        bool tied=std::abs(t-first)<=.0001f;
        if (tied ? (!rim || hit==D || hit==K) : t>first) continue;
        first=t;
        hit=rim ? (hand ? K : D) : (hand ? J : F);
        travel=before-height;
        impact=r2>Rim*Rim ? contact*(Rim/std::sqrt(r2)) : contact;
    }
    if (hit!=None) armed=false;
    else if (overDrum ? raised : std::min(dot(tip,Normal),dot(tip+shaft,Normal))>=lift) armed=true;
    return hit;
}

float CabinetPointer::halfWidth(float aspect) { return std::min(.92f,.516f*aspect); }

CabinetPointer CabinetPointer::aim(const Controller& hand, float aspect)
{
    if (!hand.tracked || aspect<=0 || hand.grip.z<=z) return {};
    Point direction=rotate(hand.aim,{0,0,-1});
    if (direction.z>=-.01f) return {};
    Point badge=hand.grip+direction*((setupZ-hand.grip.z)/direction.z);
    if (hand.grip.z>setupZ && std::abs(badge.x)<=.26f && std::abs(badge.y-setupY)<=.059f)
        return {badge,0,true};
    Point hit=hand.grip+direction*((z-hand.grip.z)/direction.z);
    float w=halfWidth(aspect), h=w/aspect;
    if (std::abs(hit.x)>w || std::abs(hit.y-y)>h) return {};
    int col=std::clamp(int(640*(1+hit.x/w)),0,1279);
    int row=std::clamp(int(360*(1+(y-hit.y)/h)),0,719);
    return {hit,1+row*1280+col};
}

void Drum::resetTracking()
{
    input = {};
    sticks[0] = sticks[1] = {};
    pointers[0] = pointers[1] = {};
    screenPointers[0] = screenPointers[1] = {};
    screenClick = 0;
    strokes[0] = strokes[1] = {};
    flash[0] = flash[1] = 0;
    keys = {};
    pulses = {};
    tick = false;
    direction = None;
    scrollDelay = scrollHeld = 0;
    syncControls = true;
    adjustment = {};
}

void Drum::update(Input next, float dt)
{
    keys = {};
    screenClick = 0;
    pulses = {};
    tick = false;
    // Latch held controls across mode changes, recenter and focus loss. A held
    // Apply or Cancel must not become Enter or Escape on the next frame.
    bool openOrReset = next.pitch && !input.pitch && !syncControls;
    bool ok = next.ok && !input.ok && !syncControls;
    bool speed = next.speed && !input.speed && !syncControls && score>=0 && !menu;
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
    if (magnitude < .35f) direction = None;
    if (magnitude > .65f && direction == None)
    {
        direction = std::abs(next.x) > std::abs(next.y) ? (next.x>0 ? Right : Left)
                                                       : (next.y>0 ? UpArrow : Down);
        if (!syncControls) move = direction;
    }
    SetupPointer click;
    int clickHand=-1;
    for (int h=0; h<2; ++h)
    {
        screenPointers[h] = menu && !pitch.editing && !openOrReset
            ? CabinetPointer::aim(pitch.worldHand(next.hands[h]),pointerAspect) : CabinetPointer{};
        if (!syncControls && !ok && !back && move==None && !screenClick
            && next.trigger[h] && !input.trigger[h])
        {
            screenClick=screenPointers[h].pixel;
            if (screenPointers[h].setup) openOrReset=true;
        }
        pointers[h] = pitch.editing ? SetupPointer::aim(next.hands[h]) : SetupPointer{};
        if (!syncControls && !openOrReset && !ok && !back && next.trigger[h] && !input.trigger[h]
            && click.action==Action::None)
        {
            click=pointers[h];
            clickHand=h;
        }
    }
    // Only a tilt begun on the song list can repeat. Do not carry a
    // held direction through a click, a folder change, or a tracking stall.
    bool scroll = songScroll && menu && !pitch.editing && !openOrReset &&
        !next.ok && !next.back && !screenClick && !syncControls &&
        std::abs(next.y)>std::abs(next.x) && dt>0 && dt<=.08f;
    if (!scroll || (direction!=Down && direction!=UpArrow) || std::abs(next.y)<.45f)
        scrollDelay = scrollHeld = 0;
    else
    {
        Key tilt=next.y>0 ? UpArrow : Down;
        if (tilt!=direction && std::abs(next.y)>.65f)
            move=direction=tilt;
        if (move!=None)
        {
            scrollHeld=0;
            scrollDelay=.34f;
        }
        else if (scrollDelay>0 && direction==tilt)
        {
            scrollHeld+=dt;
            scrollDelay-=dt;
            if (scrollDelay<=0)
            {
                move=direction;
                float pressure=std::clamp((std::abs(next.y)-.55f)/.42f,0.f,1.f);
                float ramp=std::clamp((scrollHeld-.34f)/1.55f,0.f,1.f);
                scrollDelay=std::max(.001f,scrollDelay+1.f/(5+pressure*(3+17*ramp)));
            }
        }
    }
    input = next;
    syncControls = false;
    bool consume = pitch.editing || openOrReset;
    if (consume)
    {
        // Only repeat an adjustment begun here, while still on the same control.
        int step = 0;
        int rowMove = move==Down ? 1 : move==UpArrow ? -1 : 0;
        if (click.action!=Action::None)
        {
            rowMove = click.row<0 ? 0 : click.row-pitch.row;
            step = click.action==Action::More ? 1 : click.action==Action::Less ? -1 : 0;
            adjustment = {step,clickHand};
            ok = click.action==Action::Save;
            back = click.action==Action::Cancel;
            openOrReset = click.action==Action::Reset;
        }
        else if (pitch.editing && !openOrReset && !ok && !back)
        {
            if (move == Left || move == Right)
            {
                step = move == Right ? 1 : -1;
                adjustment = {step};
            }
            else if (adjustment.step)
            {
                int h=adjustment.hand;
                bool held=h<0 ? next.x*adjustment.step>.65f :
                    next.trigger[h] && pointers[h].row==pitch.row &&
                    pointers[h].action==(adjustment.step>0 ? Action::More : Action::Less);
                if (!held || rowMove || !(dt>0 && dt<=.08f)) adjustment={};
                else
                {
                    adjustment.delay-=dt;
                    while (adjustment.delay<=0)
                    {
                        step+=adjustment.step;
                        // Fine steps first, then 25 degrees/s or 50 cm/s.
                        ++adjustment.repeats;
                        adjustment.delay+=adjustment.repeats<6 ? .10f : pitch.row==0 ? .04f : .02f;
                    }
                }
            }
        }
        else adjustment = {};
        pitch.adjust(openOrReset,ok,back,step,openOrReset ? 0 : rowMove);
        strokes[0] = strokes[1] = {};
        flash[0] = flash[1] = 0;
    }
    for (int h=0; h<2; ++h) sticks[h] = pitch.pose(next.hands[h]);
    if (consume) return;

    if (!(dt>0 && dt<=.08f)) strokes[0] = strokes[1] = {};
    for (int h=0; h<2; ++h)
    {
        flash[h] = std::max(0.f,flash[h]-dt);
        if (screenClick) { strokes[h]={}; continue; }
        Point head=pitch.head();
        keys[h] = strokes[h].update(sticks[h],h,head);
        if (keys[h] == None) continue;
        rim[h] = keys[h]==D || keys[h]==K;
        // Use the inward speed of the part that landed, including wrist
        // rotation. Reserve the strongest pulses for hard strikes.
        float speed=strokes[h].travel/dt;
        float strength=std::clamp(speed/7.5f,0.f,1.f);
        float durationMs=rim[h] ? 15+20*strength : 21+29*strength;
        pulses[h]={.18f+.82f*strength,int64_t(durationMs*1.e6f)};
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
    else if (speed) keys[2]=F1;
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
