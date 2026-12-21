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
                vertices.push_back({{right ? r : l,py,depth},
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
    // Quantize the light per face in cabinet space so both eyes see the
    // same bands. Vertical lanterns need a horizontal light component.
    constexpr Point light{-.48f,.68f,.55f};
    for (int i=0; i<sides; ++i)
    {
        auto p=radial(i), q=radial(i+1);
        float facing=dot(p+q,light)/(2*radius);
        float tone=facing<-.36f ? .45f : facing<.12f ? .67f : facing<.59f ? .84f : 1.f;
        quad(a+p,a+q,b+q,b+p,shade(color,tone));
        quad(b,b+p,b+q,b,color);
        quad(a,a+p,a+q,a,color);
    }
}

// Build the fixed scenery once. Near and distant buildings sit at different
// depths so the view from the terrace changes naturally as the player leans.
void Scene::terrace()
{
    constexpr unsigned ink=0x211b3b, rail=0x522848, rose=0xff637d;
    constexpr float edge=2.7f;
    quad({-24,22,-24},{24,22,-24},{24,22,24},{-24,22,24},0x211c50);
    for (int wall=0; wall<4; ++wall)
    {
        auto point=[wall](float x,float y,float depth) {
            switch(wall)
            {
                case 0: return Point{x,y,-depth};
                case 1: return Point{depth,y,x};
                case 2: return Point{-x,y,depth};
                default:return Point{-depth,y,-x};
            }
        };
        auto panel=[&](float x,float y,float d,float w,float h,unsigned color) {
            quad(point(x-w,y,d),point(x+w,y,d),point(x+w,y+h,d),point(x-w,y+h,d),color);
        };
        auto sky=[&](float low,float high,unsigned horizon,unsigned zenith) {
            auto first=vertices.size();
            panel(0,low,24,24,high-low,horizon);
            for (int corner : {2,4,5})
            {
                auto& v=vertices[first+corner];
                v.r=zenith>>16; v.g=zenith>>8; v.b=zenith;
            }
        };
        sky(-24,-3,0x7d4b91,0xff9990);
        sky(-3,4,0xff9990,0x9151a4);
        sky(4,14,0x9151a4,0x403076);
        sky(14,22,0x403076,0x211c50);

        for (int row=0; row<2; ++row)
        {
            float depth=row ? 8.f : 15.f;
            float step=row ? 1.45f : 1.15f;
            int count=row ? 5 : 13;
            for (int i=-count; i<=count; ++i)
            {
                int seed=(i+17)*37+wall*23+row*11;
                float x=i*step, d=depth+(seed%5)*.22f;
                float roof=row ? -.8f+.36f*(seed%7) : 1.2f+.51f*(seed%9);
                float w=step*(.34f+.035f*(seed%5));
                unsigned facade=row ? 0x39305f : 0x74448c;
                panel(x,-8,d,w,roof+8,facade);
                panel(x,roof,d,w*.52f,.16f,facade);
                panel(x,roof-.055f,d-.01f,w,.045f,seed%3 ? 0xb36ca3 : 0x73a9ce);
                float end=x+(x>0 ? -w : w);
                quad(point(end,-8,d),point(end,roof,d),point(end,roof,d+.65f),
                     point(end,-8,d+.65f),shade(facade,.76f));
                for (int j=0; j<9; ++j)
                    for (int k=-1; k<=1; ++k)
                    {
                        int window=(seed*(j+3)+k*17+j*j)%13;
                        if (window<7) continue;
                        panel(x+k*w*.58f,roof-.29f-j*.27f,d-.02f,w*.16f,.09f,
                              row ? (window<10 ? 0x739bc8 : 0xffc781) : 0xc880b6);
                    }
            }
        }

        // Lacquered handrail, posts and hanging festival lights.
        auto beam=[&](float x,float y,float w,float h,float thickness,unsigned color) {
            box(point(x,y,edge),wall%2 ? Point{thickness,h,w} : Point{w,h,thickness},color);
        };
        beam(0,-.56f,edge,.045f,.065f,rail);
        beam(0,-.51f,edge,.009f,.066f,rose);
        beam(0,-1.34f,edge,.10f,.055f,ink);
        beam(0,-1.22f,edge,.012f,.06f,0x398798);
        for (int i=-6; i<6; ++i)
        {
            float x=i*.45f;
            beam(x,-1.02f,.031f,.53f,.036f,rail);
            if (i==-6) beam(x,.14f,.065f,1.69f,.065f,ink);
            auto wire=[&](float u) { return point(u,.92f+.078f*u*u,edge); };
            auto a=wire(x), b=wire(x+.45f);
            Point drop{0,.014f,0};
            quad(a,b,b-drop,a-drop,ink);
            Point bulb=(a+b)*.5f-Point{0,.12f,0};
            cylinder(bulb-Point{0,.09f,0},bulb+Point{0,.12f,0},.057f,ink,8);
            cylinder(bulb-Point{0,.066f,0},bulb+Point{0,.079f,0},.081f,i%2 ? 0xff637d : 0xffdb85,10);
        }
    }
    // The line disappears into the stations before the train loops.
    for (float side : {-1.f,1.f})
    {
        box({side*10.f,-3.86f,-4.8f},{1.44f,4.14f,.85f},0x2d2851);
        box({side*10.f,.23f,-4.8f},{1.48f,.036f,.89f},0xc75b8b);
    }
    box({0,-1.03f,-4.8f},{18,.085f,.19f},ink);
    box({0,-1.01f,-4.6f},{18,.012f,.01f},rose);
}

void Scene::train(float seconds)
{
    // The ends of the line are behind the skyline. Only the cars move.
    float lead=12.f-std::fmod(seconds,16.f)*1.8f;
    for (int i=0; i<4; ++i)
    {
        float x=lead+i*1.43f;
        box({x,-.76f,-4.8f},{.7f,.18f,.13f},0x444878);
        box({x,-.89f,-4.66f},{.7f,.014f,.01f},0x58d8de);
        for (int j=-3; j<=3; ++j)
        {
            float left=x+j*.185f-.066f;
            quad({left,-.77f,-4.66f},{left+.132f,-.77f,-4.66f},
                 {left+.132f,-.65f,-4.66f},{left,-.65f,-4.66f},0xffda91);
        }
    }
}

void Scene::draw(const Drum& g, float aspect, float seconds)
{
    if (background.empty())
    {
        terrace();
        background.swap(vertices);
    }
    vertices=background;
    train(seconds);
    constexpr unsigned cyan=0x2ee6ef, vermilion=0xf45337, gold=0xffb53a, milk=0xffedc7;
    // Poly Haven's woven mat covers 1.8 metres per repeat.
    for (int i : {0,1,2,0,2,3})
    {
        bool right=i==1 || i==2, far=i>=2;
        vertices.push_back({{right?2.7f:-2.7f,-1.55f,far?-2.7f:2.7f},255,255,255,255,
                            right?7.f:4.f,far?3.f:0.f});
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
        float pulse=g.flash[side<0 ? 0 : 1]*10;
        unsigned paper=shade(0xffe3a1,.92f+.08f*pulse);
        cylinder({x,-.11f,-1.44f},{x,.53f,-1.44f},.084f,0xa5381e,24);
        for (int n=-9; n<=9; ++n)
        {
            float y=.21f+.03f*n;
            float radius=.157f-.0009f*n*n;
            cylinder({x,y-.015f,-1.44f},{x,y+.015f,-1.44f},radius,paper,28);
            cylinder({x,y-.015f,-1.44f},{x,y-.011f,-1.44f},radius+.002f,0xc27d45,28);
        }
        box({side*.96f,-.04f,-1.48f},{.014f,.54f,.012f},gold);
        cylinder({side*.82f,-.75f,-1.15f},{side*.82f,-.75f,-1.128f},.10f,0x111426,32);
        if (side < 0 || g.pitch.editing || g.installation != InstallPhase::Off)
            for (int j=0; j<5; ++j)
                cylinder({side*(.66f+j*.07f),.65f,-1.48f},{side*(.66f+j*.07f),.65f,-1.455f},.024f,gold);
    }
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
        box({.72f,.645f,-1.47f},{.27f,.052f,.01f},0x131525);
        text(.72f,.645f,.043f,"X  Drum setup",milk,-1.45f);
    }
    if (g.pitch.editing)
    {
        auto hover = [&](Action action,int row=-1) {
            for (auto& pointer : g.pointers)
                if (pointer.action==action && pointer.row==row) return true;
            return false;
        };
        text(0,.405f,.062f,"Drum setup",gold);
        const char* labels[]={"Stick angle","Drum height","Distance"};
        int values[]={g.pitch.degrees(),g.pitch.height(),g.pitch.distance()};
        for (int i=0; i<3; ++i)
        {
            float y=SetupPointer::rowY(i);
            bool selected=i==g.pitch.row;
            box({0,y,-1.49f},{.79f,.058f,.003f},selected || hover(Action::Select,i) ? 0x16435b : 0x21253d);
            if (selected) box({-.78f,y,-1.48f},{.01f,.058f,.003f},cyan);
            text(-.39f,y,.048f,labels[i],milk);
            char value[16];
            std::snprintf(value,sizeof(value),values[i] ? "%+d %s" : "%d %s",values[i],i ? "cm" : "deg");
            text(.40f,y,.05f,value,selected ? cyan : milk);
            for (bool plus : {false,true})
            {
                float x=plus ? SetupPointer::plusX : SetupPointer::minusX;
                bool lit=hover(plus ? Action::More : Action::Less,i);
                box({x,y,-1.48f},{.095f,.058f,.003f},lit ? gold : selected ? 0x226680 : 0x333951);
                text(x,y,.052f,plus ? "+" : "-",lit ? 0x131525 : milk);
            }
        }
        const char* buttons[]={g.pitch.saveFailed ? "A  Retry" : "A  Save","B  Cancel","X  Reset"};
        for (int i=0; i<3; ++i)
        {
            float x=SetupPointer::actionX(i);
            bool lit=hover(SetupPointer::actions[i]);
            box({x,SetupPointer::actionY,-1.49f},{.25f,.06f,.003f},lit ? gold : i ? 0x21253d : 0x16435b);
            text(x,SetupPointer::actionY,.043f,buttons[i],lit ? 0x131525 : milk);
        }
        if (g.pitch.saveFailed) text(0,-.165f,.032f,"Save failed",vermilion);
        for (int h=0; h<2; ++h)
        {
            auto pointer=g.pointers[h];
            if (!pointer.visible) continue;
            Point p=pointer.point;
            unsigned color=h ? 0xff7358 : cyan;
            cylinder(g.sticks[h].base,p,.0025f,color,8);
            cylinder(p,p+Point{0,0,.002f},.019f,color);
            cylinder(p+Point{0,0,.003f},p+Point{0,0,.004f},.010f,0xffffff);
        }
    }
    else if (aspect > 0)
    {
        // The skin uses keyboard labels, including "Press Enter" on boot.
        box({-.10f,.645f,-1.47f},{.46f,.052f,.01f},0x131525);
        text(-.10f,.645f,.043f,"A  Enter      B  Back",milk,-1.45f);
        float w=std::min(.92f,.516f*aspect), h=w/aspect;
        for (int corner : {0,1,2,0,2,3})
        {
            bool right=corner==1 || corner==2, top=corner>=2;
            vertices.push_back({{right?w:-w,(top?h:-h)-.04f,-1.48f},255,255,255,255,right?3.f:2.f,top?1.f:0.f});
        }
    }
    else
    {
        text(0,.31f,.066f,"Drum practice",gold);
        text(-.38f,.12f,.078f,"DON   "+std::to_string(g.don),vermilion);
        text(.38f,.12f,.078f,"KA   "+std::to_string(g.ka),cyan);
        text(0,-.08f,.086f,std::to_string(g.tempo)+" BPM",g.metronome ? cyan : milk);
        text(0,-.26f,.043f,g.metronome ? "A   Stop click" : "A   Start click",milk);
        text(0,-.36f,.039f,"Stick   Tempo      B   Reset      Y   Recenter",milk);
        if (g.metronome)
            box({0,-.16f,-1.48f},{.61f*(1-g.phase),.012f,.004f},gold);
    }

    Point head=g.pitch.head();
    float lift=(head.y-Head.y)*.5f;
    box({0,-1.24f+lift,head.z-.27f},{.195f,.31f+lift,.24f},0x361d2a);
    cylinder(head-Normal*.54f,head-Normal*.01f,Rim,0xbb4b24,64);
    cylinder(head-Normal*.06f,head,Rim,0x7d331d,64);
    // A narrow ink edge and an off-centre pool of light on the drumhead.
    // Keep the boundary between cream and cyan exactly at the strike radius.
    constexpr unsigned ink=0x30334b;
    cylinder(head,head+Normal*.001f,Rim,ink,64);
    Point face=head+Normal*.002f;
    Point lit=face+Point{-.012f,0,0}+Up*.014f;
    auto radial=[](int i) {
        float t=6.2831853f*i/64;
        return Point{std::cos(t),0,0}+Up*std::sin(t);
    };
    for (int i=0; i<64; ++i)
    {
        auto a=radial(i), b=radial(i+1);
        auto ring=[&](float outer, float inner, unsigned color) {
            quad(face+a*outer,face+b*outer,face+b*inner,face+a*inner,color);
        };
        ring(Rim-.005f,Skin+.005f,dot(a,Up)-a.x<-.6f ? 0x1badc9 : cyan);
        ring(Skin+.005f,Skin,ink);
        auto p=lit+a*(Skin-.023f), q=lit+b*(Skin-.023f);
        quad(face+a*Skin,face+b*Skin,q,p,0xe8b985);
        quad(lit,p,q,lit,milk);
    }
    for (int i=0; i<48; ++i)
    {
        float t=6.2831853f*i/48;
        Point p=head+(Point{std::cos(t),0,0}+Up*std::sin(t))*.246f;
        cylinder(p,p+Normal*.005f,.006f,0x30334b,8);
    }
    for (int h=0; h<2; ++h)
    {
        if (g.flash[h]>0)
        {
            Point p=head+Point{(h?1.f:-1.f)*(g.rim[h]?.224f:.12f),0,0};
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
