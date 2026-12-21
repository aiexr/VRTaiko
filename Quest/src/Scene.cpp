#include "Scene.hpp"
#include <algorithm>
#include <cmath>
#include <cstdio>

namespace vr
{
void Scene::quad(Point a, Point b, Point c, Point d, unsigned color, uint8_t alpha)
{
    for (auto p : {a,b,c,a,c,d})
        vertices.push_back({p, uint8_t(color >> 16), uint8_t(color >> 8), uint8_t(color), alpha});
}
void Scene::text(float x, float y, float size, std::string_view line, unsigned color, float depth)
{
    const float unit = size/49;
    const float skew = size > 0.055f ? 0.16f : 0;
    auto width = [&](int index) { return (advance[index]+2)*unit; };
    for (unsigned char c : line)
        if (c >= 32 && c < 128) x -= width(c-32)*0.5f;
    for (unsigned char c : line)
    {
        if (c < 32 || c >= 128) continue;
        const int id = c-32;
        float l = x-7*unit, r = l+94*unit, top = y+44*unit, bottom = y-50*unit;
        float u = (id%16*96+1)/1536.f, v = (id/16*96+1)/576.f;
        if (c != ' ')
        {
            for (int corner : {0,1,2,0,2,3})
            {
                bool right = corner == 1 || corner == 2;
                bool low = corner >= 2;
                float py = low ? bottom : top;
                vertices.push_back({{(right ? r : l)+(py-y)*skew,py,depth},
                    uint8_t(color>>16),uint8_t(color>>8),uint8_t(color),255,
                    u+(right ? 94/1536.f : 0),v+(low ? 94/576.f : 0)});
            }
        }
        x += width(id);
    }
}

static unsigned shade(unsigned rgb, float light)
{
    auto channel = [&](int b) { return unsigned(((rgb>>b)&255)*light)<<b; };
    return channel(16)|channel(8)|channel(0);
}

void Scene::box(Point c, Point s, unsigned color)
{
    Point x{s.x,0,0}, y{0,s.y,0}, z{0,0,s.z};
    for (float d : {-1.f,1.f})
    {
        auto a=c+x*d, b=c+y*d, f=c+z*d;
        quad(a-y-z,a-y+z,a+y+z,a+y-z,shade(color,.72f));
        quad(b-x-z,b-x+z,b+x+z,b+x-z,shade(color,.92f));
        quad(f-x-y,f+x-y,f+x+y,f-x+y,color);
    }
}

void Scene::cylinder(Point a, Point b, float radius, unsigned color, int sides)
{
    auto unit = [](Point p) { return p*(1/std::sqrt(dot(p,p))); };
    Point axis = unit(b-a);
    Point right = std::abs(axis.x)<.9f ? unit({0,-axis.z,axis.y}) : unit({axis.z,0,-axis.x});
    Point up{axis.y*right.z-axis.z*right.y,axis.z*right.x-axis.x*right.z,axis.x*right.y-axis.y*right.x};
    auto radial = [&](int i) {
        float angle = 6.2831853f*i/sides;
        return right*(radius*std::cos(angle))+up*(radius*std::sin(angle));
    };
    for (int i=0; i<sides; ++i)
    {
        auto p=radial(i), q=radial(i+1);
        quad(a+p,a+q,b+q,b+p,shade(color,.78f+.21f*p.y/radius));
        quad(b,b+p,b+q,b,color);
        quad(a,a+p,a+q,a,color);
    }
}

void Scene::draw(const Drum& g, float aspect)
{
    vertices.clear();
    constexpr unsigned cyan=0x2ee6ef, vermilion=0xf45337, gold=0xffb53a, milk=0xffedc7;
    // Poly Haven's woven mat covers 1.8 metres per repeat.
    for (int i : {0,1,2,0,2,3})
    {
        bool right=i==1 || i==2, far=i>=2;
        vertices.push_back({{right?4.5f:-4.5f,-1.55f,far?-4.5f:4.5f},255,255,255,255,
                            right?9.f:4.f,far?5.f:0.f});
    }
    box({0,1.75f,0},{4.4f,.05f,4.4f},0x221939);
    for (int i=-3; i<=3; ++i)
        box({i*1.2f,1.69f,0},{.025f,.02f,4.4f},i%2 ? cyan : 0xff8fbc);
    for (float side : {-1.f,1.f})
    {
        box({0,0,side*4.4f},{4.4f,1.8f,.04f},0x372343);
        box({side*4.4f,0,0},{.04f,1.8f,4.4f},0x382751);
        for (int i=-3; i<=3; ++i)
        {
            Point p{side*2.6f,-.4f,i*1.12f};
            unsigned accent = i%2 ? 0xff6098 : cyan;
            box(p,{.41f,1.14f,.5f},0x222336);
            box(p+Point{-.42f*side,.97f,0},{.04f,.1f,.48f},accent);
            box(p+Point{-.42f*side,.36f,0},{.02f,.36f,.4f},i%2 ? 0x893570 : 0x2468a0);
            box(p+Point{-.49f*side,-.16f,0},{.22f,.06f,.47f},accent);
            for (int j=-2; j<=2; ++j)
                box(p+Point{-.45f*side,.25f,.14f*j},{.01f,.1f+.05f*((j+i+5)%4),.042f},accent);
        }
    }
    box({0,-.48f,-1.78f},{.99f,1.07f,.26f},0x713c28);
    box({0,.77f,-1.77f},{1.365f,.045f,.32f},0x72391d);
    box({0,.732f,-1.45f},{1.35f,.014f,.014f},gold);
    box({0,-.04f,-1.514f},{.94f,.538f,.022f},0x131525);
    box({0,.645f,-1.78f},{1.02f,.10f,.30f},vermilion);
    box({0,-.75f,-1.42f},{.99f,.13f,.28f},0x292032);
    for (float side : {-1.f,1.f})
    {
        float x=side*1.14f;
        box({x,-.40f,-1.77f},{.17f,1.13f,.24f},0x603420);
        box({x,-.18f,-1.52f},{.16f,.018f,.06f},gold);
        box({x,.60f,-1.52f},{.16f,.018f,.06f},gold);
        // Warm ribbed paper lanterns in the cabinet side bays.
        cylinder({x,-.11f,-1.44f},{x,.53f,-1.44f},.084f,0xa5381e,24);
        for (int n=-9; n<=9; ++n)
        {
            float y=.21f+.03f*n;
            float radius=.157f-.0009f*n*n;
            cylinder({x,y-.015f,-1.44f},{x,y+.015f,-1.44f},radius,0xffda85,28);
            cylinder({x,y-.015f,-1.44f},{x,y-.011f,-1.44f},radius+.002f,0xc27d45,28);
        }
        box({side*.96f,-.04f,-1.48f},{.014f,.54f,.012f},gold);
        cylinder({side*.82f,-.75f,-1.15f},{side*.82f,-.75f,-1.128f},.10f,0x111426,32);
        if (side < 0 || g.pitch.editing || g.installation != InstallPhase::Off)
            for (int j=0; j<5; ++j)
                cylinder({side*(.66f+j*.07f),.65f,-1.48f},{side*(.66f+j*.07f),.65f,-1.455f},.024f,gold);
    }
    text(0,.65f,.092f,"OpenTaiko VR",milk);
    if (g.installation != InstallPhase::Off)
    {
        if (g.installFailed())
        {
            bool storage=g.installation==InstallPhase::StorageError;
            text(0,.28f,.063f,storage ? "STORAGE UNAVAILABLE" : "CHECK GAME DATA",gold);
            text(0,.09f,.044f,storage ? "Free space or restore storage access." : "Check the packaged files and skin.",milk);
            text(0,-.04f,.041f,"Keep your songs and saves.",milk);
            text(0,-.25f,.065f,"A  Retry      B  Exit",cyan);
        }
        else
        {
            bool checking=g.installation==InstallPhase::Checking;
            bool starting=g.installation==InstallPhase::Starting;
            text(0,.27f,.063f,checking ? "CHECKING GAME DATA" : starting ? "STARTING GAME" : "INSTALLING GAME DATA",gold);
            if (!checking)
            {
                char label[16];
                std::snprintf(label,sizeof(label),"%d%%",g.percent);
                text(0,.07f,.084f,label,milk);
                box({0,-.08f,-1.48f},{.65f,.023f,.003f},0x484961);
                float half=.65f*g.percent/100;
                if (half>0) box({half-.65f,-.08f,-1.47f},{half,.023f,.003f},cyan);
            }
            if (!starting) text(0,-.25f,.041f,"The game will start automatically.",milk);
        }
        return;
    }
    if (!g.pitch.editing)
    {
        box({.80f,.645f,-1.47f},{.19f,.052f,.01f},0x131525);
        text(.80f,.645f,.043f,"X  Pitch",milk,-1.45f);
    }
    if (g.pitch.editing)
    {
        text(0,.36f,.065f,"STICK PITCH",gold);
        char value[16];
        int angle = g.pitch.degrees();
        std::snprintf(value,sizeof(value),angle == 0 ? "%d deg" : "%+d deg",angle);
        text(0,.19f,.102f,value,milk);
        constexpr float span=.60f;
        box({0,.03f,-1.48f},{span,.006f,.002f},0x73778d);
        for (int n=-6; n<=6; ++n)
            box({span*n/6,.03f,-1.475f},{.004f,n%3 ? .014f : .027f,.002f},milk);
        box({span*angle/StickPitch::Limit,.03f,-1.465f},{.014f,.046f,.004f},cyan);
        text(-.75f,.03f,.048f,"-30",milk);
        text(.75f,.03f,.048f,"+30",milk);
        text(0,-.11f,.043f,"Left stick   < Lower    Raise >",cyan);
        text(0,-.27f,.049f,"X  Reset     A  Apply     B  Cancel",milk);
        if (g.pitch.saveFailed) text(0,-.42f,.04f,"Save failed. A to retry",vermilion);
        else text(0,-.42f,.04f,"Preview only  /  Hits off",gold);
    }
    else if (aspect > 0)
    {
        float w=std::min(.92f,.516f*aspect), h=w/aspect;
        for (int corner : {0,1,2,0,2,3})
        {
            bool right=corner==1 || corner==2, top=corner>=2;
            vertices.push_back({{right?w:-w,(top?h:-h)-.04f,-1.48f},255,255,255,255,right?3.f:2.f,top?1.f:0.f});
        }
    }
    else
    {
        text(0,.31f,.066f,"DRUM PRACTICE",gold);
        text(-.38f,.12f,.078f,"DON   "+std::to_string(g.don),vermilion);
        text(.38f,.12f,.078f,"KA   "+std::to_string(g.ka),cyan);
        text(0,-.08f,.086f,std::to_string(g.tempo)+" BPM",g.metronome ? cyan : milk);
        text(0,-.26f,.043f,g.metronome ? "A   Stop click" : "A   Start click",milk);
        text(0,-.39f,.039f,"Stick   Tempo      B   Reset      Y   Recenter",milk);
        if (g.metronome)
            box({0,-.16f,-1.48f},{.61f*(1-g.phase),.012f,.004f},gold);
    }

    box({0,-1.24f,-.89f},{.195f,.31f,.24f},0x361d2a);
    cylinder(Head-Normal*.54f,Head-Normal*.01f,Rim,0xbb4b24,64);
    cylinder(Head-Normal*.06f,Head,Rim,0x7d331d,64);
    cylinder(Head,Head+Normal*.001f,Rim,cyan,64);
    cylinder(Head+Normal*.001f,Head+Normal*.002f,Skin,milk,64);
    for (int i=0; i<48; ++i)
    {
        float t=6.2831853f*i/48;
        Point p=Head+(Point{std::cos(t),0,0}+Up*std::sin(t))*.246f;
        cylinder(p,p+Normal*.005f,.006f,0x30334b,8);
    }
    for (int h=0; h<2; ++h)
    {
        if (g.flash[h]>0)
        {
            Point p=Head+Point{(h?1.f:-1.f)*(g.rim[h]?.224f:.12f),0,0};
            cylinder(p+Normal*.003f,p+Normal*.004f,g.rim[h]?.016f:.05f,g.rim[h]?0xffffff:vermilion);
        }
        auto s=g.sticks[h];
        if (!s.tracked) continue;
        auto shaft=s.tip-s.base;
        cylinder(s.base-shaft*.3f,s.tip,.012f,0xffdda2);
        cylinder(s.base-shaft*.27f,s.base+shaft*.11f,.013f,h?vermilion:cyan);
    }
}
}
