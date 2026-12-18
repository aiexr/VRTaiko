#include "Scene.hpp"
#include <algorithm>
#include <cassert>
#include <chrono>
#include <cmath>
#include <filesystem>
#include <fstream>
#include <iostream>

using namespace vr;
namespace fs = std::filesystem;

static bool near(Point a, Point b) { return dot(a-b,a-b) < 1.e-10f; } // 0.01 mm

static void quiet(const Drum& game)
{
    for (Key key : game.keys) assert(key==None);
    assert(!game.tick && !game.flash[0] && !game.flash[1]);
    assert(!game.strokes[0].armed && !game.strokes[1].armed);
}

static void press(Drum& game, Input input, bool Input::*button)
{
    input.*button = true;
    game.update(input,.01f);
    quiet(game);
}

static void steps(Drum& game, Input input, int count)
{
    for (int i=0; i<std::abs(count); ++i)
    {
        game.update(input,.01f);
        quiet(game);
        auto tilt=input;
        tilt.x=count>0 ? 1 : -1;
        game.update(tilt,.01f);
        quiet(game);
    }
}

static void preview(const char* dir)
{
    Drum game(dir);
    Input next;
    next.hands[0]={{-.2f,.1f,0},{},true};
    next.hands[1]={{ .2f,.1f,0},{},true};
    assert(game.pitch.degrees()==0);
    press(game,next,&Input::pitch);
    assert(game.pitch.editing);
    Scene scene;
    for (int sign : {-1,1})
    {
        for (int i=0; i<=31; ++i)
        {
            if (i) steps(game,next,sign);
            int angle=sign*std::min(i,30);
            assert(game.pitch.degrees()==angle);
            double radians=angle*3.141592653589793/180;
            Point delta{0,float(.34*std::sin(radians)),float(-.34*std::cos(radians))};
            for (int h=0; h<2; ++h)
            {
                auto s=game.sticks[h];
                assert(s.tracked && near(s.base,next.hands[h].grip));
                assert(near(s.tip,s.base+delta));
                assert(std::abs(std::sqrt(dot(s.tip-s.base,s.tip-s.base))-.34f)<.00001f);
            }
        }
        for (float aspect : {0.f,16.f/9})
        {
            scene.draw(game,aspect);
            for (const auto& v : scene.vertices) assert(v.u<2 || v.u>3);
            for (auto stick : game.sticks)
                assert(std::any_of(scene.vertices.begin(),scene.vertices.end(),[&](const Vertex& v){return near(v.position,stick.tip);}));
        }
        game.update(next,.01f);
        press(game,next,&Input::pitch);
        assert(game.pitch.degrees()==0 && game.pitch.editing);
        assert(near(game.sticks[0].tip,{-.2f,.1f,-.34f}));
    }
    steps(game,next,30);
    constexpr float half=.70710678f;
    next.hands[0].aim={0,half,0,half};
    next.hands[1].aim={0,0,half,half};
    game.update(next,.01f);
    assert(near(game.sticks[0].tip,{-.494449f,.27f,0}));
    assert(near(game.sticks[1].tip,{.03f,.1f,-.294449f}));
    next.hands[0].grip.x+=.01f;
    std::swap(next.hands[0],next.hands[1]);
    game.update(next,.01f);
    assert(near(game.sticks[1].tip,{-.484449f,.27f,0}));
    assert(near(game.sticks[0].tip,{.03f,.1f,-.294449f}));
    next.hands[0].tracked=false;
    game.update(next,.01f);
    assert(!game.sticks[0].tracked && game.sticks[1].tracked);
    press(game,next,&Input::ok);
    assert(!game.pitch.editing && Drum(dir).pitch.degrees()==30);
}

static Input contact(float x, float left, float right, int angle)
{
    Input next;
    double radians=angle*3.141592653589793/180;
    Point delta{0,float(.34*std::sin(radians)),float(-.34*std::cos(radians))};
    for (int h=0; h<2; ++h)
        next.hands[h]={Head+Point{h?x:-x,0,0}+Normal*(h?right:left)-delta,{},true};
    return next;
}

static void strikes(const char* dir, int angle, float x, int hand, float lift, bool cancel)
{
    std::ofstream(fs::path(dir)/"stick-pitch") << angle;
    Drum game(dir);
    auto low=contact(x,-.001f,-.001f,angle);
    game.update(contact(x,.05f,.05f,angle),.01f);
    assert(game.strokes[0].armed && game.strokes[1].armed);
    // Cross on entry, then move both hands above and below while editing.
    press(game,low,&Input::pitch);
    steps(game,low,angle==30 ? -1 : 1);
    game.update(contact(x,.06f,.06f,angle),.01f);
    quiet(game);
    if (!cancel) steps(game,low,angle==30 ? 1 : -1);
    press(game,low,cancel ? &Input::back : &Input::ok);
    assert(!game.pitch.editing && game.pitch.degrees()==angle);
    assert(game.tempo==120 && !game.metronome && game.don==0 && game.ka==0);
    game.update(low,.01f);
    quiet(game);
    game.update(contact(x,.0249f,.0249f,angle),.01f);
    game.update(low,.01f);
    quiet(game);
    game.update(contact(x,hand ? .0249f : lift,hand ? lift : .0249f,angle),.01f);
    assert(game.strokes[hand].armed && !game.strokes[1-hand].armed);
    game.update(low,.01f);
    Key expected=x>Rim ? None : x>Skin ? (hand ? K : D) : (hand ? J : F);
    assert(game.keys[hand]==expected && game.keys[1-hand]==None);
    assert(game.don+game.ka==(expected==None ? 0 : 1));
    for (auto stick : game.sticks) assert(near(stick.tip,Head+Point{stick.tip.x,0,0}-Normal*.001f));
    game.update(low,.01f);
    assert(!game.keys[0] && !game.keys[1]);
}

static void preferences(const char* dir)
{
    auto path=fs::path(dir)/"stick-pitch";
    for (auto bad : {"","31","-31","7deg","1.0","9999999999999"})
    {
        std::ofstream(path) << bad;
        assert(Drum(dir).pitch.degrees()==0);
    }
    std::ofstream(path) << -1;
    Drum game(dir);
    auto next=contact(0,-.001f,-.001f,-1);
    press(game,next,&Input::pitch);
    steps(game,next,6);
    assert(game.pitch.degrees()==5 && Drum(dir).pitch.degrees()==-1);
    game.update(next,.01f);
    quiet(game);
    press(game,next,&Input::back);
    assert(game.pitch.degrees()==-1 && Drum(dir).pitch.degrees()==-1);
    game.update(next,.01f);
    quiet(game);
    press(game,next,&Input::pitch);
    steps(game,next,6);
    steps(game,next,-6);
    press(game,next,&Input::ok);
    assert(!game.pitch.editing && Drum(dir).pitch.degrees()==-1);
    game.update(next,.01f);
    quiet(game);
    press(game,next,&Input::pitch);
    steps(game,next,6);
    press(game,next,&Input::pitch);
    assert(game.pitch.degrees()==0 && Drum(dir).pitch.degrees()==-1);
    game.resetTracking();
    next.ok=true;
    game.update(next,.01f);
    assert(game.pitch.editing && game.pitch.degrees()==0);
    next.ok=false;
    game.update(next,.01f);
    press(game,next,&Input::ok);
    assert(Drum(dir).pitch.degrees()==0);
    game.resetTracking();
    game.update({},.01f);
    press(game,{},&Input::pitch);
    Input hold;
    hold.x=1;
    for (int i=0; i<60; ++i) game.update(hold,.01f);
    assert(game.pitch.degrees()>1 && game.pitch.degrees()<5);
    hold.ok=true;
    game.update(hold,.01f);
    int applied=game.pitch.degrees();
    assert(!game.pitch.editing && Drum(dir).pitch.degrees()==applied);
    game.update(hold,.01f);
    quiet(game);
    assert(!game.metronome && game.tempo==120);
    game.update({},.01f);
    game.update(hold,.01f);
    assert(game.keys[2]==Enter && game.keys[3]==Right);

    Drum failed(nullptr);
    press(failed,{},&Input::pitch);
    steps(failed,{},1);
    press(failed,{},&Input::ok);
    assert(failed.pitch.editing && failed.pitch.saveFailed);
    press(failed,{},&Input::back);
    assert(!failed.pitch.editing && failed.pitch.degrees()==0);
}

int main()
{
    auto dir="pitch-test-"+std::to_string(std::chrono::steady_clock::now().time_since_epoch().count());
    if (!fs::create_directory(dir)) return 1;
    preview(dir.c_str());
    preferences(dir.c_str());
    for (int angle : {-30,0,30})
        for (float x : {.06f,.23f,.30f})
            for (int hand : {0,1})
                for (float lift : {.025f,.0251f})
                    for (bool cancel : {false,true}) strikes(dir.c_str(),angle,x,hand,lift,cancel);
    fs::remove_all(dir);
    std::cout << "Pitch controls, persistence, poses and collision tests passed\n";
}
