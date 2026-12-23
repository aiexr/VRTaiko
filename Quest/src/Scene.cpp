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
    // same bands. Vertical posts need a horizontal light component.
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
    constexpr unsigned ink=0x203e49, rail=0x903c2c, rose=0xff7044;
    constexpr float edge=2.7f;
    quad({-24,22,-24},{24,22,-24},{24,22,24},{-24,22,24},0x319ec9);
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
        sky(-24,-3,0x31bdbb,0xfff2bb);
        sky(-3,4,0xfff2bb,0x9de5de);
        sky(4,14,0x9de5de,0x60d3e3);
        sky(14,22,0x60d3e3,0x319ec9);

        for (int row=0; row<2; ++row)
        {
            float depth=row ? 8.f : 15.f;
            float step=row ? 1.45f : 1.15f;
            int count=row ? 5 : 13;
            for (int i=-count; i<=count; ++i)
            {
                int seed=(i+17)*37+wall*23+row*11;
                float x=i*step, d=depth+(seed%5)*.22f;
                // Downtown wraps behind the player. Leave the bay open in front.
                if (wall==0 || (wall==1 && x<-2) || (wall==3 && x>2)) continue;
                float roof=row ? -.8f+.36f*(seed%7) : 1.2f+.51f*(seed%9);
                float w=step*(.34f+.035f*(seed%5));
                unsigned facade=row ? 0x388290 : 0x74b7b2;
                panel(x,-8,d,w,roof+8,facade);
                panel(x,roof,d,w*.52f,.16f,facade);
                panel(x,roof-.055f,d-.01f,w,.045f,seed%3 ? 0xfcb275 : 0xfff6db);
                float end=x+(x>0 ? -w : w);
                quad(point(end,-8,d),point(end,roof,d),point(end,roof,d+.65f),
                     point(end,-8,d+.65f),shade(facade,.76f));
                for (int j=0; j<9; ++j)
                    for (int k=-1; k<=1; ++k)
                    {
                        int window=(seed*(j+3)+k*17+j*j)%13;
                        if (window<7) continue;
                        panel(x+k*w*.58f,roof-.29f-j*.27f,d-.02f,w*.16f,.09f,
                              row ? (window<10 ? 0xa2e3de : 0xffc781) : 0xfff4cb);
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
            cylinder(bulb-Point{0,.066f,0},bulb+Point{0,.079f,0},.081f,i%2 ? 0xff7044 : 0xffdb85,10);
        }
    }
    // The terrace overlooks the same bay as the song jackets.
    quad({-24,-2.32f,-24},{24,-2.32f,-24},{24,-2.32f,24},{-24,-2.32f,24},0x238e9b);
    cylinder({-18,3.9f,-17},{-18,3.9f,-16.94f},2.72f,0xfff1c4,48);
    cylinder({-18,3.9f,-16.94f},{-18,3.9f,-16.89f},2.47f,0xff8059,48);
    for (int row=0; row<2; ++row)
    {
        auto ridge=[row](float x) {
            float y=1.4f*std::sin(x*.37f+row*1.8f)+.35f*std::sin(x*1.14f)-row*.7f;
            return Point{x,y,-15.f+row*3.f};
        };
        for (int i=-24; i<24; ++i)
        {
            Point a=ridge(i), b=ridge(i+1);
            quad(a,b,{b.x,-3,b.z},{a.x,-3,a.z},row ? 0x397f88 : 0x72b9b5);
        }
    }
    // A striped harbor light on a breakwater beyond the train.
    auto tower=[&](float low,float high,float radius,unsigned color) {
        cylinder({9.3f,low,-8},{9.3f,high,-8},radius,color,16);
    };
    tower(-2.5f,-1.73f,1.34f,0x24546a);
    tower(-1.73f,-1.46f,1.13f,0x39958b);
    for (int i=0; i<5; ++i)
        tower(-1.46f+.52f*i,-.94f+.52f*i,.48f-.036f*i,i%2 ? 0xe65b36 : 0xfff5d7);
    tower(1.14f,1.28f,.43f,ink);
    tower(1.28f,1.73f,.264f,0xffcc68);
    tower(1.73f,1.84f,.366f,rail);
    tower(1.84f,2.04f,.238f,rose);
    tower(2.04f,2.31f,.028f,ink);
    // The line disappears into the stations before the train loops.
    for (float side : {-1.f,1.f})
    {
        box({side*10.f,-3.86f,-4.8f},{1.44f,4.14f,.85f},0x265463);
        box({side*10.f,.23f,-4.8f},{1.48f,.036f,.89f},0xed693e);
    }
    box({0,-1.03f,-4.8f},{18,.085f,.19f},ink);
    box({0,-1.01f,-4.6f},{18,.012f,.01f},rose);
}

void Scene::harbor(float seconds)
{
    constexpr unsigned foam=0xfff5d7;
    // Narrow bands of wind on the water, with the sunset reflected on the left.
    for (int i=0; i<98; ++i)
    {
        float z=-3.f-(i%17)*.52f;
        float x=(i*43%83-41)*.45f+.37f*std::sin(seconds+i);
        float w=.42f+.22f*std::sin(1.2f*seconds-i);
        unsigned color=std::abs(x-z)<1.25f ? 0xffdf8a : 0x65d5cc;
        quad({x-w,-2.3f,z},{x+w,-2.3f,z},{x+w*.8f,-2.3f,z+.105f},{x-w*.8f,-2.3f,z+.105f},color);
    }
    // A day sailer tacks across the bay. Its mast and sails share one bob.
    Point hull{14.f*std::sin(.075f*seconds+.48f),-2.22f+.044f*std::sin(2*seconds),-9.8f};
    auto boat=[&](float x,float y) { return hull+Point{x,y,0}; };
    quad(boat(-.74f,0),boat(.74f,0),boat(1,.24f),boat(-1,.24f),0x173d4a);
    cylinder(hull,boat(0,2.31f),.026f,foam,6);
    quad(boat(.045f,.33f),boat(1,.33f),boat(.045f,2.24f),boat(.045f,2.24f),0xff6946);
    quad(boat(-.045f,.33f),boat(-.87f,.33f),boat(-.045f,1.8f),boat(-.045f,1.8f),foam);
    // Gulls circle beyond the lanterns, clear of the note field.
    for (int i=0; i<4; ++i)
    {
        float t=.21f*seconds+i*1.58f;
        Point body{11.3f*std::sin(t),2.67f+.6f*std::sin(2*t),-7.6f+1.1f*std::cos(t)};
        float flap=.13f*std::sin(seconds*4.3f+i)+.12f;
        for (float side : {-1.f,1.f})
        {
            Point elbow=body+Point{side*.21f,flap,0};
            Point tip=body+Point{side*.42f,flap*1.35f-.102f,.04f};
            quad(body,elbow,tip,elbow-Point{0,.07f,.1f},0x225563);
        }
    }
}

void Scene::train(float seconds)
{
    // The ends of the line are behind the skyline. Only the cars move.
    float lead=12.f-std::fmod(seconds,16.f)*1.8f;
    for (int i=0; i<4; ++i)
    {
        float x=lead+i*1.43f;
        box({x,-.76f,-4.8f},{.7f,.18f,.13f},0xe95136);
        box({x,-.89f,-4.66f},{.7f,.014f,.01f},0xfff6db);
        for (int j=-3; j<=3; ++j)
        {
            float left=x+j*.185f-.066f;
            quad({left,-.77f,-4.66f},{left+.132f,-.77f,-4.66f},
                 {left+.132f,-.65f,-4.66f},{left,-.65f,-4.66f},0xffda91);
        }
    }
}

// Rounded shells extruded toward the player. Keep the rear and front faces
// separate so the cabinet is solid even when viewed from the side.
void Scene::shell(Point c, Point half, float radius, unsigned color)
{
    Point depth{0,0,half.z};
    auto edge=[&](int i) {
        int corner=(i%32)/8;
        float angle=(corner+(i%8)/7.f)*1.57079633f;
        return c+Point{(corner==0 || corner==3 ? 1 : -1)*(half.x-radius)+radius*std::cos(angle),
                       (corner<2 ? 1 : -1)*(half.y-radius)+radius*std::sin(angle),0};
    };
    for (int i=0; i<32; ++i)
    {
        Point a=edge(i), b=edge(i+1);
        quad(c+depth,a+depth,b+depth,c+depth,color);
        quad(c-depth,a-depth,b-depth,c-depth,shade(color,.52f));
        quad(a-depth,b-depth,b+depth,a+depth,shade(color,a.y>c.y ? .83f : .56f));
    }
}

void Scene::cabinet()
{
    constexpr unsigned ink=0x092332, enamel=0x115366, sea=0x198996, foam=0xffedc7;
    constexpr unsigned brass=0xe8a046, coral=0xe94829;
    // A recessed screen inside a deep blue lacquer hull.
    shell({0,-.35f,-1.84f},{.92f,1.12f,.22f},.32f,ink);
    shell({0,.035f,-1.79f},{1.08f,.757f,.23f},.155f,enamel);
    shell({0,.035f,-1.55f},{1.048f,.727f,.043f},.142f,brass);
    shell({0,.035f,-1.507f},{1.025f,.707f,.016f},.122f,ink);
    box({0,-.04f,-1.492f},{.938f,.536f,.004f},0x092839);

    // A fan of rays behind the sun, framed by a pair of breaking waves.
    cylinder({0,.68f,-1.87f},{0,.68f,-1.59f},.319f,ink,64);
    cylinder({0,.68f,-1.59f},{0,.68f,-1.57f},.302f,brass,64);
    cylinder({0,.68f,-1.57f},{0,.68f,-1.56f},.282f,foam,64);
    for (int i=-5; i<=5; ++i)
    {
        auto ray=[&](float angle,float r) {return Point{r*std::sin(angle),.68f+r*std::cos(angle),-1.554f};};
        float t=i*.23f;
        quad(ray(t-.058f,.281f),ray(t+.058f,.281f),ray(t+.058f,.169f),ray(t-.058f,.169f),0xffbe52);
    }
    cylinder({0,.68f,-1.55f},{0,.68f,-1.525f},.184f,coral,48);

    for (float side : {-1.f,1.f})
    {
        // The stepped bands sweep out from the marquee and curl up at the tips.
        auto wave=[&](float offset,float width,float z,unsigned color) {
            auto point=[&](int i,float v) {
                float t=i/32.f;
                float y=.753f-.14f*t+.278f*t*t*t*t;
                return Point{side*(1.51f*t+offset*.28f*t*t+width*v*.28f*t*t),y+(offset+width*v)*t,z};
            };
            Point depth{0,0,-.235f};
            for (int i=0; i<32; ++i)
            {
                auto a=point(i,0), b=point(i+1,0), d=point(i,1), e=point(i+1,1);
                quad(a,b,e,d,color);
                quad(a,b,b+depth,a+depth,shade(color,.52f));
                quad(d,e,e+depth,d+depth,shade(color,.85f));
                if (i==31) quad(b,e,e+depth,b+depth,shade(color,.68f));
            }
        };
        wave(-.36f,.36f,-1.51f,ink);
        wave(-.31f,.27f,-1.499f,sea);
        wave(-.25f,.135f,-1.488f,0x46d6c9);
        wave(-.15f,.092f,-1.477f,foam);
        // Twin drum speakers with concentric rolled rims and slotted grilles.
        float x=side*1.24f;
        shell({x,-.15f,-1.83f},{.17f,.896f,.18f},.14f,enamel);
        shell({x,-.1f,-1.65f},{.126f,.773f,.043f},.12f,ink);
        for (int j=0; j<5; ++j)
            shell({x,-.225f-j*.063f,-1.597f},{.085f,.015f,.015f},.013f,j==0 ? foam : sea);
        auto disc=[&](float r,float z,unsigned color) {
            cylinder({x,.238f,z-.06f},{x,.238f,z},r,color,40);
        };
        disc(.271f,-1.586f,ink);
        disc(.251f,-1.549f,coral);
        disc(.231f,-1.525f,brass);
        disc(.214f,-1.51f,foam);
        disc(.192f,-1.495f,ink);
        for (int i=-4; i<=4; ++i)
            shell({x,.238f+i*.037f,-1.49f},{.173f-.0049f*i*i,.009f,.009f},.008f,enamel);
        disc(.088f,-1.46f,ink);
        disc(.065f,-1.45f,brass);

        // Recessed speaker grilles below the screen.
        shell({side*.68f,-.746f,-1.62f},{.351f,.185f,.156f},.145f,enamel);
        shell({side*.68f,-.746f,-1.46f},{.312f,.135f,.013f},.121f,brass);
        shell({side*.68f,-.746f,-1.44f},{.300f,.122f,.011f},.113f,ink);
        for (int i=-3; i<=3; ++i)
            shell({side*.68f,-.746f+i*.029f,-1.42f},{.27f-.007f*i*i,.006f,.01f},.005f,sea);
        shell({side*.69f,-1.15f,-1.72f},{.213f,.4f,.22f},.075f,enamel);
        shell({side*.69f,-1.185f,-1.48f},{.159f,.29f,.034f},.07f,ink);
        for (int j=-1; j<=1; ++j)
            shell({side*.69f+j*.062f,-1.21f,-1.44f},{.012f,.127f,.009f},.011f,sea);
    }
}

static constexpr Point horizontalTarget{-.75f,0,-1.72f};

// One OpenTaiko lane in two poses. The hit plane is the engine's distance
// zero. Every other position is measured from it, including the ends of rolls.
void Scene::track(const Drum& game, float seconds)
{
    constexpr unsigned ink=0x071d2c, sky=0x164057, sea=0x0c3547, foam=0xfff5d6;
    constexpr unsigned red=0xff543e, blue=0x29d8ef, gold=0xffc660;
    const Track& lane=game.track;
    bool horizontal=lane.view==View::Horizontal;

    // Open water with a dusk horizon below the note field.
    for (int i=0; i<4; ++i)
    {
        auto wall=[i](float x,float y) {
            switch(i) {
                case 0: return Point{x,y,-22};
                case 1: return Point{22,y,x};
                case 2: return Point{-x,y,22};
                default: return Point{-22,y,-x};
            }
        };
        size_t first=vertices.size();
        quad(wall(-22,-1.6f),wall(22,-1.6f),wall(22,14),wall(-22,14),sky);
        for (int j : {2,4,5}) {
            auto& v=vertices[first+j];
            v.r=6; v.g=20; v.b=36;
        }
    }
    quad({-22,-1.55f,22},{22,-1.55f,22},{22,-1.55f,-22},{-22,-1.55f,-22},ink);
    quad({-22,14,22},{22,14,22},{22,14,-22},{-22,14,-22},0x061424);
    for (int i=-12; i<=12; ++i)
    {
        float x=i*1.6f;
        box({x,-1.54f,0},{.007f,.002f,22},sea);
        box({0,-1.54f,x},{22,.002f,.007f},sea);
    }
    // Breakwater lights and the two outer edges of the pier give a fixed
    // horizon in peripheral vision while the notes travel toward the drum.
    for (float side : {-1.f,1.f})
    {
        constexpr unsigned lamp=0xffdc9a;
        for (int i=0; i<12; ++i)
        {
            float z=-2-i*1.55f;
            float x=side*(1.86f+.13f*i);
            box({x,-.91f,z},{.071f,.64f,.071f},0x09202d);
            box({x,-.32f,z},{.082f,.067f,.08f},lamp);
            box({x,-.23f,z},{.097f,.021f,.093f},ink);
            for (float y : {-.46f,-.98f})
            {
                auto rail=Point{x,y,z};
                auto next=rail+Point{side*.13f,0,-1.55f};
                quad(rail,next,next+Point{0,.032f,0},rail+Point{0,.032f,0},y<-.5f ? sea : lamp);
            }
        }
    }
    for (int i=0; i<54; ++i)
    {
        float x=((i*37)%53-26)*.65f;
        float z=-4-(i*7%17);
        box({x+.18f*std::sin(seconds+i),-1.524f,z},{.18f+.08f*(i%6),.006f,.025f},i%3 ? 0x14617a : 0x287789);
    }

    cylinder({-4.3f,7.6f,-21.2f},{-4.3f,7.6f,-21.1f},1.55f,0xffaf69,48);
    for (int i=0; i<34; ++i)
    {
        float x=i*1.34f-22;
        float h=.45f+.52f*std::sin(i*2.6f)+.66f*std::cos(i*1.15f);
        box({x,-1.62f,-20.f},{.7f,1.1f+.62f*h,.46f},0x0a2438);
        if (i%3==1)
            box({x,-.61f+.62f*h,-19.5f},{.32f,.04f,.02f},0x32969d);
    }

    bool onHead=lane.view==View::Forward;
    Point up=horizontal ? Point{0,1,0} : Up;
    Point normal=horizontal ? Point{0,0,1} : Normal;
    Point right{1,0,0};
    Point cross=horizontal ? up : right;
    Point target=horizontal ? horizontalTarget :
        onHead ? game.pitch.head()+Normal*.004f : Point{0,-.263f,-1.03f};
    // Follow the tilted skin to the far rim, then climb toward the horizon.
    // Only the notes cross the drum. At offset zero the note and collision
    // centre share the same in-plane coordinates for every calibration.
    constexpr float lip=75;
    auto center=[&](float offset) {
        if (horizontal) return target+right*(.002f*offset);
        if (!onHead) return target+Point{0,.00165f,-.0058f}*offset;
        return target+Up*(Rim*std::min(offset,lip)/lip)
                     +Point{0,.00114f,-.0042f}*std::max(0.f,offset-lip);
    };
    auto strip=[&](float x,float half,float start,float end,float lift,unsigned color) {
        auto part=[&](float from,float to) {
            auto a=center(from)+cross*x+normal*lift, b=center(to)+cross*x+normal*lift;
            quad(a-cross*half,a+cross*half,b+cross*half,b-cross*half,color);
        };
        if (onHead && start<lip && end>lip) { part(start,lip); part(lip,end); }
        else part(start,end);
    };
    float width=horizontal ? .172f : onHead ? .329f : .46f;
    float far=horizontal ? 1100 : 1250;
    float nearEdge=horizontal ? -130.f : onHead ? lip : -24.f;
    strip(0,width,nearEdge,far,-.057f,ink);
    for (float side : {-1.f,1.f})
    {
        strip(side*width,.008f,nearEdge,far,-.051f,0xd4dfda);
        strip(side*width*.92f,.003f,nearEdge,far,-.049f,0x80969d);
    }
    auto circle=[&](Point p,float radius,float inner,unsigned color) {
        auto edge=[&](int i) {
            float t=i*6.2831853f/36;
            return right*std::cos(t)+up*std::sin(t);
        };
        for (int i=0; i<36; ++i)
        {
            Point a=edge(i), b=edge(i+1);
            quad(p+a*radius,p+b*radius,p+b*inner,p+a*inner,color);
        }
    };
    float radius=horizontal ? .114f : onHead ? .112f : .129f;
    circle(target,radius,radius-.009f,onHead ? 0xbd8154 : foam);
    circle(target,radius*.83f,radius*.8f,onHead ? 0xdca46c : 0x71b3bf);
    for (int i=lane.count-1; i>=0; --i)
    {
        auto note=lane.notes[i];
        if (note.offset>far) continue;
        float limit=onHead ? -52.f : nearEdge;
        if (note.end<limit) continue;
        float start=std::max(limit,float(note.offset));
        float r=radius*((note.kind==3 || note.kind==4 || note.kind==6) ? 1.04f : .78f);
        unsigned color=note.kind==2 || note.kind==4 ? blue : note.kind<5 ? red :
                       note.kind==8 ? 0x465a68 : note.kind==7 ? 0xff9232 : gold;
        if (note.kind>=5 && note.kind<=7 && note.end>start)
        {
            float end=std::min(far,float(note.end));
            strip(0,r*.69f,start,end,0,foam);
            strip(0,r*.60f,start,end,.004f,color);
        }
        float thickness=onHead ? .004f : .023f;
        Point p=center(start)+normal*thickness;
        cylinder(p-normal*thickness,p,r,ink,32);
        circle(p+normal*.002f,r*.95f,r*.82f,foam);
        circle(p+normal*.003f,r*.82f,0,color);
    }
    float scoreX=horizontal ? .84f : -.986f;
    shell({scoreX,.46f,-1.87f},{.34f,.126f,.014f},.045f,ink);
    text(scoreX,.516f,.042f,"SCORE",gold,-1.84f);
    text(scoreX,.414f,.086f,std::to_string(game.score),foam,-1.84f);
    if (lane.good>good || lane.ok>ok || lane.miss>miss)
    {
        judgment=lane.miss>miss ? 3 : lane.ok>ok ? 2 : 1;
        judgedAt=seconds;
    }
    good=lane.good; ok=lane.ok; miss=lane.miss;
    float t=(seconds-judgedAt)/.32f;
    if (judgment && t>=0 && t<1)
    {
        unsigned color=judgment==1 ? gold : judgment==2 ? blue : red;
        float r=radius*(1+(.9f-(1-t)*(1-t))*(judgment==1 ? 1.22f : .78f));
        if (judgment!=3) circle(target+normal*.012f,r,r-.018f*(1-t),color);
        text(horizontal ? -.50f : -.39f,horizontal ? .255f+t*.061f : -.17f+t*.07f,
             .076f*(1-.45f*t*t),judgment==1 ? "GOOD" : judgment==2 ? "OK" : "MISS",
             color,horizontal ? -1.71f : -1.12f);
    }
}

void Scene::drawBalloon(const Drum& game, float aspect, float seconds)
{
    int left=game.menu || game.pitch.editing || game.score<0 ? 0 : game.track.balloon;
    if (left!=lastBalloon)
    {
        lastBalloon=left;
        balloonAt=seconds;
    }
    if (left<=0) return;
    Point p;
    float size=.078f;
    switch (game.track.view)
    {
        case View::Arcade: {
            if (aspect<=0) return;
            float w=CabinetPointer::halfWidth(aspect), h=w/aspect;
            p={-.736f*w,CabinetPointer::y+.43f*h,CabinetPointer::z+.015f};
            size=.146f*h;
            break;
        }
        case View::Horizontal:
            p=horizontalTarget+Point{0,.33f,.02f};
            size=.105f;
            break;
        case View::Forward:
            p=game.pitch.head()+Up*Rim+Point{-.49f,.035f,0};
            break;
        case View::Ahead:
            p={-.55f,-.195f,-1.07f};
            break;
        default: return;
    }
    float pulse=1-std::clamp((seconds-balloonAt)/.12f,0.f,1.f);
    auto digits=std::to_string(left);
    shell(p,{size*1.6f,size*1.05f,.006f},size*.48f,0x071d2c);
    text(p.x,p.y+size*.25f,size*(1+.18f*pulse*pulse)*std::min(1.f,3.f/digits.size()),
         digits,0xffce60,p.z+.009f);
    text(p.x,p.y-size*.56f,size*.34f,"TO POP",0xfff5d6,p.z+.009f);
}

void Scene::drawCombo(const Drum& game, float aspect, float seconds)
{
    // Follow OpenTaiko's actual streak, including misses, practice seeks and retries.
    if (game.score<0 || game.menu || game.pitch.editing || game.combo<=0)
    {
        lastCombo=0;
        return;
    }
    if (game.combo!=lastCombo)
    {
        comboAt=seconds;
        lastCombo=game.combo;
    }
    float t=std::clamp((seconds-comboAt)/.16f,0.f,1.f);
    float pulse=(1-t)*(1-t);
    Point p;
    float size;
    switch (game.track.view)
    {
        case View::Arcade: {
            if (aspect<=0) return;
            // Under the strike ring, below the note names on the game screen.
            float w=CabinetPointer::halfWidth(aspect), h=w/aspect;
            p={-.736f*w,CabinetPointer::y-.55f*h,CabinetPointer::z+.012f};
            size=std::min(.24f*h,.14f*w);
            break;
        }
        case View::Horizontal:
            p=horizontalTarget-Point{0,.325f,0};
            size=.145f;
            break;
        case View::Ahead:
            p={.68f,-.225f,-1.10f};
            size=.106f;
            break;
        case View::Forward:
            p=game.pitch.head()+Up*Rim+Point{.52f,0,0};
            size=.09f;
            break;
        default: return;
    }
    // Stroke the type against the moving water without covering it with another panel.
    auto outlined=[&](float y,float height,std::string_view line,unsigned color) {
        text(p.x,y,height,line,color,p.z);
        for (int i=0; i<8; ++i)
        {
            float angle=i*.78539816f;
            text(p.x+height*.075f*std::cos(angle),y+height*.075f*std::sin(angle),
                 height,line,0x071d2c,p.z-.002f);
        }
    };
    auto digits=std::to_string(game.combo);
    float scale=std::min(1.f,3.1f/digits.size());
    outlined(p.y+size*.07f*pulse,size*scale*(1+.15f*pulse),digits,0xffc660);
    outlined(p.y-size*.84f,size*.36f,"COMBO",0xfff5d6);
}

void Scene::draw(const Drum& g, float aspect, float seconds)
{
    constexpr unsigned cyan=0x2ee6ef, milk=0xffedc7;
    if (g.track.view!=View::Arcade && g.score>=0 && !g.menu && !g.pitch.editing && g.installation==InstallPhase::Off)
    {
        vertices.clear();
        track(g,seconds);
    }
    else
    {
        judgment=0;
        good=g.track.good;
        ok=g.track.ok;
        miss=g.track.miss;
        cabinetView(g,aspect,seconds);
        if (g.installation!=InstallPhase::Off) return;
    }
    drawCombo(g,aspect,seconds);
    drawBalloon(g,aspect,seconds);
    Point head=g.pitch.head();
    constexpr float floorY=-1.55f;
    float standTop=head.y-.45f;
    if (standTop>floorY)
        box({0,(standTop+floorY)*.5f,head.z-.27f},{.195f,(standTop-floorY)*.5f,.24f},0x562b22);
    // Recess the barrel under the collar so their side faces never coincide.
    cylinder(head-Normal*.54f,head-Normal*.04f,Rim-.004f,0xbb4b24,64);
    cylinder(head-Normal*.06f,head,Rim,0x7d331d,64);
    // One continuous cream surface, with the outline on the rim side.
    constexpr unsigned ink=0x243f50;
    cylinder(head,head+Normal*.001f,Rim,ink,64);
    Point face=head+Normal*FaceHeight;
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
        ring(Rim-.005f,Skin+.005f,cyan);
        ring(Skin+.005f,Skin,ink);
        quad(face,face+a*Skin,face+b*Skin,face,milk);
    }
    for (int i=0; i<48; ++i)
    {
        float t=6.2831853f*i/48;
        Point p=head+(Point{std::cos(t),0,0}+Up*std::sin(t))*.246f;
        cylinder(p,p+Normal*.005f,.006f,0x243f50,8);
    }
    for (int h=0; h<2; ++h)
    {
        if (g.flash[h]>0)
        {
            // Show exactly where the stick landed, including crossed hands.
            float life=g.flash[h]*10;
            float radius=StickRadius+(1-life)*(g.rim[h] ? .022f : .042f);
            auto ripple=[&](int i,float r) {
                Point p=g.strokes[h].impact+radial(i)*r;
                if (dot(p,p)>Rim*Rim) p=p*(Rim/std::sqrt(dot(p,p)));
                return head+p+Normal*.006f;
            };
            float inside=radius-.009f*life;
            for (int i=0; i<64; i+=2)
                quad(ripple(i,radius),ripple(i+2,radius),ripple(i+2,inside),ripple(i,inside),
                     g.rim[h] ? 0xffffff : 0xe67135);
        }
        auto s=g.sticks[h];
        if (!s.tracked) continue;
        auto shaft=s.tip-s.base;
        cylinder(s.base-shaft*.3f,s.tip,StickRadius,0xffdda2);

    }
}

void Scene::cabinetView(const Drum& g, float aspect, float seconds)
{
    if (background.empty())
    {
        // A physical track may have rendered before the cabinet's first frame.
        vertices.clear();
        terrace();
        cabinet();
        background.swap(vertices);
    }
    vertices=background;
    harbor(seconds);
    train(seconds);
    constexpr unsigned cyan=0x2ee6ef, vermilion=0xf45337, gold=0xffb53a, milk=0xffedc7;
    // Poly Haven's woven mat covers 1.8 metres per repeat.
    for (int i : {0,1,2,0,2,3})
    {
        bool right=i==1 || i==2, far=i>=2;
        vertices.push_back({{right?2.7f:-2.7f,-1.55f,far?-2.7f:2.7f},255,255,255,255,
                            right?7.f:4.f,far?3.f:0.f});
    }
    for (float side : {-1.f,1.f})
    {
        float pulse=g.flash[side<0 ? 0 : 1]*10;
        float x=side*1.24f;
        if (pulse>0)
            cylinder({x,.238f,-1.449f},{x,.238f,-1.444f},.064f,milk,32);
        for (int j=0; j<5; ++j)
        {
            float swell=.5f+.5f*std::sin(seconds*1.9f+j*.8f);
            unsigned light=j<5*pulse ? milk : shade(0x56e5ce,.42f+.55f*swell);
            box({x,-.225f-j*.063f,-1.58f},{.077f,.011f,.002f},light);
        }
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
                box({0,-.08f,-1.48f},{.65f,.023f,.003f},0x527b81);
                float half=.65f*g.percent/100;
                if (half>0) box({half-.65f,-.08f,-1.47f},{half,.023f,.003f},cyan);
            }
            if (!starting) text(0,-.25f,.041f,"The game will start automatically.",milk);
        }
        return;
    }
    if (!g.pitch.editing && aspect>0)
    {
        if (g.score>=0)
        {
            shell({0,.62f,-1.465f},{.42f,.078f,.026f},.06f,0xe8a046);
            shell({0,.62f,-1.435f},{.411f,.069f,.012f},.05f,0x10212a);
            text(-.266f,.62f,.04f,"SCORE",gold,-1.418f);
            text(.108f,.62f,g.score>=10000000 ? .056f : .068f,std::to_string(g.score),milk,-1.418f);
        }
        for (int h=0; h<2; ++h)
        {
            auto pointer=g.screenPointers[h];
            if (!g.menu || (!pointer.pixel && !pointer.setup)) continue;
            Point p=pointer.point+Point{0,0,.009f};
            cylinder(g.sticks[h].base,p,.0016f,milk,8);
            cylinder(p,p+Point{0,0,.003f},.016f,0x0c2433,16);
            cylinder(p+Point{0,0,.003f},p+Point{0,0,.005f},.011f,g.input.trigger[h] ? gold : milk,16);
        }
    }
    if (!g.pitch.editing && g.score<0)
    {
        shell({0,CabinetPointer::setupY,-1.47f},{.26f,.059f,.01f},.056f,0x115366);
        text(0,CabinetPointer::setupY,.043f,"X  Drum setup",milk,-1.45f);
    }
    if (g.pitch.editing)
    {
        auto hover = [&](Action action,int row=-1) {
            for (auto& pointer : g.pointers)
                if (pointer.action==action && pointer.row==row) return true;
            return false;
        };
        // Keep the panel and its laser targets in the tracking frame during live adjustments.
        const Point offset=g.pitch.playerOffset();
        constexpr float z=SetupPointer::z;
        shell({0,offset.y,-1.39f},{.84f,.47f,.004f},.04f,0x092839);
        text(0,offset.y+.395f,.058f,g.pitch.saveFailed ? "Save failed" : "Drum setup",
             g.pitch.saveFailed ? vermilion : gold,z-.01f);
        const char* labels[]={"Stick angle","Drum height","Drum distance","Player height"};
        int values[]={g.pitch.degrees(),g.pitch.height(),g.pitch.distance(),g.pitch.playerHeight()};
        for (int i=0; i<SetupPointer::rows; ++i)
        {
            float y=offset.y+SetupPointer::rowY(i);
            bool selected=i==g.pitch.row;
            box({0,y,z-.03f},{.79f,.058f,.003f},selected || hover(Action::Select,i) ? 0x16435b : 0x1f4855);
            if (selected) box({-.78f,y,z-.02f},{.01f,.058f,.003f},cyan);
            text(-.39f,y,.048f,labels[i],milk,z-.01f);
            char value[16];
            std::snprintf(value,sizeof(value),values[i] ? "%+d %s" : "%d %s",values[i],i ? "cm" : "deg");
            text(.40f,y,.05f,value,selected ? cyan : milk,z-.01f);
            for (bool plus : {false,true})
            {
                float x=plus ? SetupPointer::plusX : SetupPointer::minusX;
                bool lit=hover(plus ? Action::More : Action::Less,i);
                box({x,y,z-.02f},{.095f,.058f,.003f},lit ? gold : selected ? 0x226680 : 0x396274);
                text(x,y,.052f,plus ? "+" : "-",lit ? 0x102f39 : milk,z-.01f);
            }
        }
        const char* buttons[]={g.pitch.saveFailed ? "A  Retry" : "A  Save","B  Cancel","X  Reset"};
        for (int i=0; i<3; ++i)
        {
            float x=SetupPointer::actionX(i);
            bool lit=hover(SetupPointer::actions[i]);
            float y=offset.y+SetupPointer::actionY;
            box({x,y,z-.03f},{.25f,.06f,.003f},lit ? gold : i ? 0x1f4855 : 0x16435b);
            text(x,y,.043f,buttons[i],lit ? 0x102f39 : milk,z-.01f);
        }
        for (int h=0; h<2; ++h)
        {
            auto pointer=g.pointers[h];
            if (!pointer.visible) continue;
            Point p=pointer.point+offset;
            unsigned color=milk;
            cylinder(g.sticks[h].base,p,.0025f,color,8);
            cylinder(p,p+Point{0,0,.002f},.019f,color);
            cylinder(p+Point{0,0,.003f},p+Point{0,0,.004f},.010f,0xffffff);
        }
    }
    else if (aspect > 0)
    {
        float w=CabinetPointer::halfWidth(aspect), h=w/aspect;
        for (int corner : {0,1,2,0,2,3})
        {
            bool right=corner==1 || corner==2, top=corner>=2;
            vertices.push_back({{right?w:-w,(top?h:-h)+CabinetPointer::y,CabinetPointer::z},255,255,255,255,right?3.f:2.f,top?1.f:0.f});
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

}
}
