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
        for (int i=0; i<=91; ++i)
        {
            if (i) steps(game,next,sign);
            int angle=sign*std::min(i,90);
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
    for (auto bad : {"","91","-91","7deg","1.0","9999999999999","5 3","5 201 0","5 -201 0","5 0 -201","5 0 201","5 1 2x",
                     "5 1 2 ","5 1 2 -201","5 1 2 201","5 1 2 0 1"})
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

static void placement(const char* dir)
{
    std::ofstream(fs::path(dir)/"stick-pitch") << 0;
    Drum game(dir);
    auto select = [&](float y) {
        game.update({},.01f);
        Input input;
        input.y=y;
        game.update(input,.01f);
        quiet(game);
    };
    press(game,{},&Input::pitch);
    select(-1);
    steps(game,{},14);
    select(-1);
    steps(game,{},-12);
    assert(game.pitch.height()==14 && game.pitch.distance()==-12);
    press(game,{},&Input::pitch);
    assert(game.pitch.height()==14 && game.pitch.distance()==0);
    steps(game,{},-25);
    Point center=Head+Point{0,.14f,.25f};
    assert(near(game.pitch.head(),center));
    assert(near(Drum(dir).pitch.head(),Head));
    press(game,{},&Input::ok);
    assert(near(Drum(dir).pitch.head(),center));
    press(game,{},&Input::pitch);
    select(-1);
    select(-1);
    select(1);
    steps(game,{},-4);
    assert(game.pitch.height()==10 && game.pitch.distance()==-25);
    press(game,{},&Input::back);
    assert(near(game.pitch.head(),center));

    Scene scene;
    scene.draw(game,16.f/9);
    assert(std::any_of(scene.vertices.begin(),scene.vertices.end(),[&](Vertex v) {
        return near(v.position,center+Normal*.001f);
    }));
    // Both tips stay above the default plane. Only the raised drum can register.
    for (float lift : {.04f,-.01f})
    {
        auto input=contact(.12f,lift,lift,0);
        for (auto& hand : input.hands) hand.grip=hand.grip+(center-Head);
        game.update(input,.01f);
    }
    assert(game.keys[0]==F && game.keys[1]==J);
}

static void placementLimits(const char* dir)
{
    for (int sign : {-1,1})
    {
        std::ofstream(fs::path(dir)/"stick-pitch") << sign*90 << " 0 0";
        Drum game(dir);
        press(game,{},&Input::pitch);
        for (int row : {1,2})
        {
            game.update({},.01f);
            Input down;
            down.y=-1;
            game.update(down,.01f);
            steps(game,{},sign*201);
            assert(game.pitch.row==row);
            assert((row==1 ? game.pitch.height() : game.pitch.distance())==sign*200);
        }
        press(game,{},&Input::ok);
        Drum restored(dir);
        Point center=Head+Point{0,2.f*sign,-2.f*sign};
        assert(restored.pitch.degrees()==90*sign);
        assert(near(restored.pitch.head(),center));
        LaneNote note{0,0,1};
        restored.track={View::Forward,&note,1};
        restored.score=0;
        Scene scene;
        scene.draw(restored,16.f/9);
        assert(std::any_of(scene.vertices.begin(),scene.vertices.end(),[&](Vertex v) {
            Point delta=v.position-center;
            return v.r==255 && v.g==84 && v.b==62 && std::abs(delta.x)<.001f &&
                std::abs(dot(delta,Up))<.001f && dot(delta,Normal)>0 && dot(delta,Normal)<.012f;
        }));
        // Counter-rotate the controllers so the sticks point forward at both limits.
        for (float lift : {.04f,-.01f})
        {
            auto input=contact(.23f,lift,lift,0);
            for (auto& hand : input.hands)
            {
                hand.grip=hand.grip+(center-Head);
                hand.aim={-sign*.70710678f,0,0,.70710678f};
            }
            restored.update(input,.01f);
        }
        assert(restored.keys[0]==D && restored.keys[1]==K);
    }
}

static void playerHeight(const char* dir)
{
    std::ofstream(fs::path(dir)/"stick-pitch") << "0 12 0";
    Drum game(dir);
    assert(game.pitch.playerHeight()==0 && game.pitch.height()==12);
    press(game,{},&Input::pitch);
    Input laser;
    laser.hands[0]={{SetupPointer::plusX,SetupPointer::rowY(3),-.25f},{},true};
    laser.trigger[0]=true;
    for (int i=0; i<600; ++i) game.update(laser,.01f);
    assert(game.pitch.playerHeight()==200 && game.pitch.height()==12);
    assert(game.pointers[0].row==3 && game.pointers[0].action==Action::More);
    steps(game,{},-401);
    assert(game.pitch.playerHeight()==-200);
    press(game,{},&Input::pitch);
    assert(game.pitch.playerHeight()==0 && game.pitch.height()==12);
    steps(game,{},12);
    press(game,{},&Input::ok);
    Drum restored(dir);
    assert(restored.pitch.playerHeight()==12);
    assert(near(restored.pitch.head()-restored.pitch.playerOffset(),Head));
    press(restored,{},&Input::pitch);
    laser.trigger[0]=false;
    restored.update(laser,.01f);
    laser.trigger[0]=true;
    restored.update(laser,.01f);
    assert(restored.pitch.playerHeight()==13);
    press(restored,{},&Input::back);
    restored.resetTracking();
    assert(restored.pitch.playerHeight()==12);
    // Equal drum and eye offsets keep the physical strike position unchanged.
    for (float lift : {.04f,-.01f}) restored.update(contact(.12f,lift,lift,0),.01f);
    assert(restored.keys[0]==F && restored.keys[1]==J);
    restored.menu=true;
    restored.pointerAspect=16.f/9;
    laser.hands[0].grip={0,CabinetPointer::y-.12f,-.25f};
    restored.update(laser,.01f);
    assert(near(restored.screenPointers[0].point,{0,CabinetPointer::y,CabinetPointer::z}));
    assert(near(restored.sticks[0].base,{0,CabinetPointer::y,-.25f}));
}

static void holdPlacement()
{
    Drum game;
    press(game,{},&Input::pitch);
    Input laser;
    laser.hands[0]={{SetupPointer::plusX,SetupPointer::rowY(1),-.25f},{},true};
    laser.trigger[0]=true;
    for (int i=0; i<35; ++i) game.update(laser,.01f);
    assert(game.pitch.height()==1);
    for (int i=0; i<165; ++i) game.update(laser,.01f);
    int height=game.pitch.height();
    assert(height>=55 && height<=60);
    laser.hands[0].grip.y=SetupPointer::rowY(2);
    for (int i=0; i<75; ++i) game.update(laser,.01f);
    assert(game.pitch.height()==height && game.pitch.distance()==0);
    Input tilt;
    tilt.x=-1;
    for (int i=0; i<200; ++i) game.update(tilt,.01f);
    assert(game.pitch.height()==0);
    game.resetTracking();
    for (int i=0; i<100; ++i) game.update(tilt,.01f);
    assert(game.pitch.height()==0);
}

static void laser(const char* dir)
{
    std::ofstream(fs::path(dir)/"stick-pitch") << 0;
    Drum game(dir);
    Input input;
    auto aim=[&](int hand,float x,float y) {
        input={};
        input.hands[hand]={{x,y,-.25f},{},true};
        game.update(input,.01f);
    };
    auto click=[&](int hand,float x,float y) {
        aim(hand,x,y);
        input.trigger[hand]=true;
        game.update(input,.01f);
        quiet(game);
    };
    using P=SetupPointer;
    aim(0,P::plusX,P::rowY(0));
    input.trigger[0]=true;
    press(game,input,&Input::pitch);
    game.update(input,.01f);
    assert(game.pitch.degrees()==0); // Held during entry.
    click(1,P::plusX,P::rowY(0));
    for (int i=0; i<30; ++i) game.update(input,.01f);
    assert(game.pitch.degrees()==1 && game.pointers[1].action==Action::More);
    for (int i=0; i<500; ++i) game.update(input,.01f);
    assert(game.pitch.degrees()==90 && game.pointers[1].action==Action::More);
    click(1,P::actionX(2),P::actionY);
    click(1,P::plusX,P::rowY(0));
    click(0,P::minusX,P::rowY(2));
    assert(game.pitch.row==2 && game.pitch.distance()==-1);
    click(1,P::plusX,P::rowY(1));
    assert(game.pitch.row==1 && game.pitch.height()==1);
    click(0,P::actionX(2),P::actionY);
    assert(game.pitch.height()==0 && game.pitch.distance()==-1);
    click(0,-.40f,P::rowY(0));
    assert(game.pitch.row==0);
    steps(game,{},2);
    assert(game.pitch.degrees()==3);
    click(1,P::actionX(0),P::actionY);
    assert(!game.pitch.editing && Drum(dir).pitch.degrees()==3);
    press(game,{},&Input::pitch);
    click(1,P::minusX,P::rowY(0));
    click(0,P::actionX(1),P::actionY);
    assert(!game.pitch.editing && game.pitch.degrees()==3);
    assert(!P::aim({}).visible);
    assert(!P::aim({{0,0,0},{0,1,0,0},true}).visible);
    assert(!P::aim({{1,0,0},{},true}).visible);
    auto hit=P::aim({{P::minusX,P::rowY(0)-.5f,P::z+1.f},{.229753f,0,0,.973249f},true});
    assert(hit.action==Action::Less && hit.row==0);
}

int main()
{
    auto dir="pitch-test-"+std::to_string(std::chrono::steady_clock::now().time_since_epoch().count());
    if (!fs::create_directory(dir)) return 1;
    preview(dir.c_str());
    preferences(dir.c_str());
    placement(dir.c_str());
    placementLimits(dir.c_str());
    playerHeight(dir.c_str());
    holdPlacement();
    laser(dir.c_str());
    for (int angle : {-30,0,30})
        for (float x : {.06f,.23f,.30f})
            for (int hand : {0,1})
                for (float lift : {.025f,.0251f})
                    for (bool cancel : {false,true}) strikes(dir.c_str(),angle,x,hand,lift,cancel);
    fs::remove_all(dir);
    std::cout << "Pitch controls, persistence, poses and collision tests passed\n";
}
