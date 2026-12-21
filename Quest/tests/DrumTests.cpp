#include "Scene.hpp"
#include <cassert>
#include <cmath>
#include <iostream>

using namespace vr;
static Stick tip(float x, float z)
{
    return {{}, Head+Point{x,0,0}+Normal*z,true};
}

static Controller hand(float x, float z)
{
    return {tip(x,z).tip+Point{0,0,.34f},{},true};
}

int main()
{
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
    stroke.update(tip(.16f,.05f),1);
    assert(stroke.update(tip(.28f,-.05f),1)==K);
    stroke.update(tip(0,.05f),1);
    assert(stroke.update(tip(0,-.05f),1)==J);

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
    // The train moves outside the play area. Geometry stays deterministic
    // across complete loops, including the cached skyline.
    scene.draw(g,0,4);
    auto first=scene.vertices;
    scene.draw(g,0,5);
    assert(scene.vertices.size()==first.size());
    bool moved=false;
    for (size_t i=0; i<first.size(); ++i)
    {
        Point p=first[i].position;
        Point delta=scene.vertices[i].position-p;
        if (dot(delta,delta)==0) continue;
        assert(p.z < -4 && delta.x<0 && delta.y==0 && delta.z==0);
        moved=true;
    }
    assert(moved);
    scene.draw(g,0,20);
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
