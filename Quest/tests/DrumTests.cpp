#include "Scene.hpp"
#include <cassert>
#include <cmath>
#include <iostream>

using namespace vr;
static Stick tip(float x, float z)
{
    Point end=Head+Point{x,0,0}+Normal*z;
    return {end+Point{0,0,.34f},end,true};
}

static Controller hand(float x, float z)
{
    return {tip(x,z).tip+Point{0,0,.34f},{},true};
}

static void drumSurface()
{
    // A normal tip strike anywhere on either half, including the far edge.
    for (int h : {0,1})
        for (int i=0; i<72; ++i)
            for (float r : {0.f,.08f,.17f,Skin-.001f,Skin+.001f,.235f,Rim,Rim+.008f,Rim+.016f})
            {
                float angle=i*6.2831853f/72;
                Point offset=Point{std::cos(angle),0,0}*r+Up*(r*std::sin(angle));
                Drum drum;
                Input input;
                for (float height : {.055f,-.035f})
                {
                    // Point straight into the plane so the shaft cannot reach
                    // back over the rim when testing just outside its radius.
                    input.hands[h]={Head+offset+Normal*(height+.34f),{-.4472136f,0,0,.8944272f},true};
                    drum.update(input,.012f);
                }
                Key expected=r>Rim+StickRadius ? None : r>Skin ? (h ? K : D) : (h ? J : F);
                assert(drum.keys[h]==expected && drum.keys[1-h]==None);
                assert((drum.pulses[h].amplitude>0)==(expected!=None));
                if (r<=Rim) assert(dot(drum.strokes[h].impact-offset,drum.strokes[h].impact-offset)<1.e-9f);
            }

    // The tip clears the far edge, crosses the plane outside the disk,
    // then the shaft lands in a later frame. The grip never counts.
    auto overTop=[](float distance,float height) {
        auto s=tip(0,height);
        return Stick{s.base+Up*distance,s.tip+Up*distance,true};
    };
    for (int h : {0,1})
    {
        Stroke stroke;
        assert(stroke.update(overTop(.34f,.06f),h)==None);
        assert(stroke.update(overTop(.34f,-.01f),h)==None);
        assert(stroke.update(overTop(.34f,-.08f),h)==(h ? K : D));
        assert(dot(stroke.impact,Up)>.245f);
        assert(stroke.update(overTop(.34f,-.13f),h)==None);
        assert(stroke.update(overTop(.34f,.06f),h)==None);
        assert(stroke.update(overTop(.34f,-.09f),h)==(h ? K : D));
        stroke={};
        stroke.update(overTop(.44f,.05f),h);
        assert(stroke.update(overTop(.44f,-.19f),h)==None);
    }

    // A flat shaft that touches cream and rim together gives one Ka.
    Stroke flat;
    auto parallel=[](float height) {
        Point p=Head+Up*.14f+Normal*height;
        return Stick{p+Up*.34f,p,true};
    };
    flat.update(parallel(.05f),0);
    assert(flat.update(parallel(-.03f),0)==D);
    assert(flat.update(parallel(-.06f),0)==None);

    // Rotate about a stationary tip. Only the shaft moves inward.
    Stroke wrist;
    Point pivot=Head+Up*.08f+Normal*.02f;
    auto angle=[&](float a) {
        return Stick{pivot+(Normal*std::sin(a)-Up*std::cos(a))*.34f,pivot,true};
    };
    wrist.update({pivot+Normal*.38f,pivot+Normal*.04f,true},1);
    wrist.update(angle(.1f),1);
    assert(wrist.update(angle(-.1f),1)==J);
    assert(std::abs(wrist.travel-.34f*std::sin(.1f))<.0001f);
}

static void comboDisplay()
{
    for (View view : {View::Arcade,View::Forward,View::Ahead,View::Horizontal})
    {
        Drum game;
        game.score=0;
        game.track.view=view;
        Scene scene;
        scene.advance.fill(46);
        auto check=[&](float time,std::string_view expected) {
            scene.draw(game,16.f/9,time);
            std::string digits;
            float height=0;
            // Read the gold digit quads from the numeric row of the font atlas.
            for (size_t i=0; i<scene.vertices.size(); i+=6)
            {
                auto v=scene.vertices[i];
                if (v.r!=255 || v.g!=198 || v.b!=96 || v.u<0 || v.u>=1 || int(v.v*6)!=1) continue;
                digits+=char('0'+int(v.u*16));
                assert(v.position.y<0);
                height=v.position.y-scene.vertices[i+2].position.y;
            }
            assert(digits==expected);
            return height;
        };
        check(0,"");
        game.combo=1;
        float hit=check(1,"1");
        float settled=check(1.2f,"1");
        assert(hit>settled);
        game.combo=2;
        assert(check(2,"2")>settled);
        game.combo=1234;
        check(3,"1234");
        game.combo=0;
        check(3.1f,"");
        game.combo=1;
        check(3.2f,"1");
        game.menu=true;
        check(4,"");
        game.menu=false;
        game.combo=0;
        check(5,"");
    }
}

static void songScroll()
{
    for (int hz : {72,90,120})
    {
        Drum game;
        game.menu=game.songScroll=true;
        Input stick;
        stick.y=1;
        auto step=[&] { game.update(stick,1.f/hz); return game.keys[3]; };
        auto repeats=[&](int frames) {
            int count=0;
            while (frames-->0) count+=step()!=None;
            return count;
        };
        assert(step()==UpArrow);
        assert(repeats(hz/4)==0);
        int first=repeats(hz);
        int fast=repeats(hz);
        assert(first>=6 && fast>first && fast<=26);
        stick.y=-1;
        assert(step()==Down);
        assert(repeats(hz/4)==0);
        stick.y=0;
        assert(repeats(hz)==0);
        stick.y=.7f;
        assert(step()==UpArrow);
        assert(repeats(2*hz)<2*fast);
        stick.ok=true;
        assert(step()==None);
        stick.ok=false;
        assert(repeats(hz)==0);
        game.songScroll=false;
        stick.y=0;
        step();
        stick.y=1;
        assert(step()==UpArrow && repeats(hz)==0);
        game.songScroll=true;
        assert(repeats(hz)==0);
        game.resetTracking();
        assert(repeats(hz)==0);
    }
}

static void balloonDisplay()
{
    for (View view : {View::Arcade,View::Forward,View::Ahead,View::Horizontal})
    {
        Drum game;
        game.score=100;
        game.track.view=view;
        Scene scene;
        scene.advance.fill(46);
        auto digits=[&](float seconds) {
            scene.draw(game,16.f/9,seconds);
            std::string result;
            for (size_t i=0;i<scene.vertices.size();i+=6)
            {
                auto v=scene.vertices[i];
                if (v.r==255 && v.g==206 && v.b==96 && v.u>=0 && v.u<1 && int(v.v*6)==1)
                    result+=char('0'+int(v.u*16));
            }
            return result;
        };
        game.track.balloon=10;
        assert(digits(0)=="10");
        game.track.balloon=9;
        assert(digits(.2f)=="9");
        game.menu=true;
        assert(digits(.3f)=="");
        game.menu=false;
        game.track.balloon=0;
        assert(digits(.4f)=="");
    }
}

int main()
{
    drumSurface();
    comboDisplay();
    songScroll();
    balloonDisplay();
    for (int h : {0,1})
    {
        Drum cabinet;
        cabinet.menu=true;
        cabinet.pointerAspect=16.f/9;
        Input aim;
        aim.hands[h]={{0,CabinetPointer::y,-.25f},{},true};
        cabinet.update(aim,.016f);
        assert(cabinet.screenPointers[h].pixel==1+360*1280+640);
        aim.trigger[h]=true;
        cabinet.update(aim,.016f);
        assert(cabinet.screenClick==1+360*1280+640);
        cabinet.update(aim,.016f);
        assert(!cabinet.screenClick);
        for (auto pulse : cabinet.keys) assert(pulse==None);
        cabinet.resetTracking();
        cabinet.update(aim,.016f);
        assert(!cabinet.screenClick);
        cabinet.menu=false;
        cabinet.update({},.016f);
        cabinet.update(aim,.016f);
        assert(!cabinet.screenPointers[h].pixel && !cabinet.screenClick);
        for (int tab=0; tab<3; ++tab)
        {
            float x=(tab-1)*338*CabinetPointer::halfWidth(cabinet.pointerAspect)/640;
            aim.hands[h].grip={x,CabinetPointer::y+.516f*(1-70.f/360),-.25f};
            int pixel=CabinetPointer::aim(aim.hands[h],cabinet.pointerAspect).pixel-1;
            assert(std::abs(pixel%1280-(302+338*tab))<=1 && std::abs(pixel/1280-70)<=1);
        }
        aim.hands[h].grip={0,CabinetPointer::setupY,-.25f};
        cabinet.menu=true;
        aim.trigger[h]=false;
        cabinet.update(aim,.016f);
        aim.trigger[h]=true;
        cabinet.update(aim,.016f);
        assert(cabinet.pitch.editing && !cabinet.screenClick);
        aim.hands[h].grip.x=1;
        assert(!CabinetPointer::aim(aim.hands[h],cabinet.pointerAspect).pixel);
    }
    Stroke stroke;
    assert(stroke.update(tip(0,-.05f),0)==None);
    assert(stroke.update(tip(0,.08f),0)==None);
    assert(stroke.update(tip(0,-.08f),0)==F);
    assert(stroke.update(tip(0,.01f),0)==None);
    assert(stroke.update(tip(0,-.05f),0)==None);
    stroke.update(tip(.22f,.05f),0);
    assert(stroke.update(tip(.22f,-.05f),0)==D);
    stroke.update(tip(0,.05f),0);
    stroke.update({},0);
    assert(stroke.update(tip(0,-.05f),0)==None);
    stroke.update(tip(.32f,.05f),1);
    assert(stroke.update(tip(.32f,-.05f),1)==None);
    // Cross the rim halfway through the frame, allowing for stick thickness.
    constexpr float touch=FaceHeight+StickRadius;
    stroke.update(tip(.16f,touch+.05f),1);
    assert(stroke.update(tip(.28f,touch-.05f),1)==K);
    stroke.update(tip(0,.05f),1);
    assert(stroke.update(tip(0,-.05f),1)==J);

    // Equal inward speeds at different refresh rates feel the same.
    auto strike=[](float speed, float dt, float x, float slide=0) {
        Drum player;
        Input input;
        input.hands[0]=hand(x,.04f);
        player.update(input,dt);
        input.hands[0]=hand(x,touch+.002f);
        player.update(input,dt);
        input.hands[0]=hand(x+slide,touch+.002f-speed*dt);
        player.update(input,dt);
        assert(player.pulses[1].amplitude==0);
        Pulse pulse=player.pulses[0];
        player.update(input,dt);
        assert(player.pulses[0].nanoseconds==0);
        return pulse;
    };
    auto soft=strike(.4f,1.f/90,0), hard=strike(4,1.f/90,0);
    assert(soft.amplitude>0 && soft.amplitude<hard.amplitude);
    assert(soft.nanoseconds<hard.nanoseconds);
    assert(std::abs(hard.amplitude-strike(4,1.f/72,0,.1f).amplitude)<.0001f);
    assert(strike(4,1.f/90,.23f).nanoseconds<hard.nanoseconds);
    assert(strike(6,1.f/90,0).amplitude>hard.amplitude);
    assert(strike(6,1.f/90,0).nanoseconds>hard.nanoseconds);
    assert(strike(9,1.f/90,0).amplitude==1);
    assert(!strike(2,1.f/90,.29f).nanoseconds && !strike(1,.09f,0).nanoseconds);

    Drum g;
    Input next;
    next.hands[0]=hand(-.23f,.05f);
    next.hands[1]=hand(.03f,.05f);
    g.update(next,.01f);
    next.hands[0]=hand(-.23f,-.05f);
    next.hands[1]=hand(.03f,-.05f);
    next.ok=true;
    next.x=-1;
    g.update(next,.01f);
    assert(g.keys[0]==D && g.keys[1]==J && g.keys[2]==Enter && g.keys[3]==Left);
    assert(g.pulses[0].amplitude>0 && g.pulses[1].amplitude>0);
    assert(g.don==1 && g.ka==1 && g.tempo==115 && g.metronome && g.tick);
    g.update(next,.01f);
    for (auto key : g.keys) assert(key==None);
    g.update({},.01f);
    next={};
    next.back=true;
    next.y=1;
    g.update(next,.01f);
    assert(g.keys[2]==Escape && g.keys[3]==UpArrow);
    assert(g.don==0 && g.ka==0 && !g.metronome);
    g.update({},.01f);
    next.y=-1;
    g.update(next,.01f);
    assert(g.keys[3]==Down);
    g.resetTracking();
    g.update(next,.01f);
    for (auto key : g.keys) assert(key==None);
    g.update({},.01f);
    next.y=0;
    next.x=1;
    g.update(next,.01f);
    assert(g.keys[3]==Right);
    Drum player;
    Input speed;
    speed.speed=true;
    player.update(speed,.01f);
    assert(player.keys[2]==None);
    player.score=0;
    player.update({},.01f);
    player.update(speed,.01f);
    assert(player.keys[2]==F1);
    player.update(speed,.01f);
    assert(player.keys[2]==None);
    Scene scene;
    for (float aspect : {0.f,16.f/9,4.f/3})
    {
        scene.draw(g,aspect);
        int screen=0;
        assert(!scene.vertices.empty() && scene.vertices.size()%3==0);
        for (auto v : scene.vertices)
        {
            assert(std::isfinite(dot(v.position,v.position)));
            if (v.u>=2 && v.u<=3) ++screen;
        }
        assert(screen==(aspect>0 ? 6 : 0));
    }
    // No game-screen texture in the physical views. The red note face at
    // time zero must sit directly above the calibrated collision center.
    LaneNote note{0,0,1};
    for (View view : {View::Forward,View::Ahead,View::Horizontal})
    {
        player.track={view,&note,1};
        scene.draw(player,16.f/9);
        bool aligned=false;
        for (auto v : scene.vertices)
        {
            assert(v.u<2 || v.u>3);
            if (v.r!=255 || v.g!=84 || v.b!=62) continue;
            auto delta=v.position-player.pitch.head();
            if (std::abs(dot(delta,Up))<.001f && std::abs(delta.x)<.001f &&
                dot(delta,Normal)>0 && dot(delta,Normal)<.012f) aligned=true;
        }
        assert(aligned==(view==View::Forward));
    }
    // Motion stays beyond the play area, and both eyes see the same world.
    scene.draw(g,0,4);
    auto first=scene.vertices;
    scene.draw(g,0,5);
    assert(scene.vertices.size()==first.size());
    bool train=false, water=false, birds=false;
    for (size_t i=0; i<first.size(); ++i)
    {
        Point p=first[i].position;
        Point delta=scene.vertices[i].position-p;
        if (dot(delta,delta)==0) continue;
        assert(p.z < -2.7f);
        if (p.z < -4.5f && p.z > -5 && p.y> -1)
        {
            assert(delta.x<0 && delta.y==0 && delta.z==0);
            train=true;
        }
        water |= p.y < -2;
        birds |= p.y > 1;
    }
    assert(train && water && birds);
    scene.draw(g,0,4);
    for (size_t i=0; i<first.size(); ++i)
    {
        Point delta=scene.vertices[i].position-first[i].position;
        assert(dot(delta,delta)==0);
    }
    // An installer frame is independent of the game texture and cannot send
    // gameplay actions. Require a fresh press after an error and at handoff.
    Drum installer;
    next={};
    next.ok=true;
    next.pitch=true;
    next.x=1;
    for (auto phase : {InstallPhase::Checking, InstallPhase::Copying, InstallPhase::StorageError, InstallPhase::DataError})
    {
        installer.installation=phase;
        installer.percent=45;
        installer.resetTracking();
        installer.update(next,.01f);
        installer.update(next,.01f);
        for (auto key : installer.keys) assert(key==None);
        assert(!installer.pitch.editing && !installer.metronome && installer.tempo==120);
        scene.draw(installer,16.f/9);
        bool text=false;
        for (auto v : scene.vertices)
        {
            assert(v.u<2 || v.u>3);
            if (v.u>=0 && v.u<1) text=true;
        }
        assert(text);
        installer.update({},.01f);
        installer.update(next,.01f);
        assert(installer.keys[2]==(installer.installFailed() ? Enter : None));
        installer.update(next,.01f);
        assert(installer.keys[2]==None);
        Input leave;
        leave.back=true;
        installer.update(leave,.01f);
        assert(installer.keys[2]==(installer.installFailed() ? Escape : None));
    }
    installer.installation=InstallPhase::Off;
    installer.resetTracking();
    installer.update(next,.01f);
    for (auto key : installer.keys) assert(key==None);
    assert(!installer.pitch.editing);
    installer.update({},.01f);
    next.pitch=false;
    installer.update(next,.01f);
    assert(installer.keys[2]==Enter && installer.keys[3]==Right);
    std::cout << "Drum, input and scene tests passed\n";
}
