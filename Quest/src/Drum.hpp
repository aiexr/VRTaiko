#pragma once
#include <array>
#include <cstdint>
#include <string>

namespace vr
{
struct Rotation { float x=0, y=0, z=0, w=1; };
struct Point { float x=0, y=0, z=0; };
Rotation inverse(Rotation q);
Rotation operator*(Rotation a, Rotation b);
Point rotate(Rotation q, Point p);
inline Point operator+(Point a, Point b) { return {a.x+b.x,a.y+b.y,a.z+b.z}; }
inline Point operator-(Point a, Point b) { return {a.x-b.x,a.y-b.y,a.z-b.z}; }
inline Point operator*(Point a, float s) { return {a.x*s,a.y*s,a.z*s}; }
inline float dot(Point a, Point b) { return a.x*b.x+a.y*b.y+a.z*b.z; }

// Metres in the player's initial yaw frame. Rendering and collision share this plane.
constexpr Point Head{0,-.48f,-.62f}, Normal{0,.8f,.6f}, Up{0,.6f,-.8f};
constexpr float Skin=.205f, Rim=.258f;
constexpr float FaceHeight=.002f, StickRadius=.012f;

// USB usages consumed by CInputKeyboard_Android.TouchKeyDown.
enum Key : uint8_t { None=0, D=7, F=9, J=13, K=14, Enter=40, Escape=41, F1=58,
                     Right=79, Left=80, Down=81, UpArrow=82 };
struct Stick
{
    Point base, tip;
    bool tracked=false;
};
struct Controller
{
    Point grip;
    Rotation aim;
    bool tracked=false;
};
struct Input
{
    Controller hands[2];
    bool ok=false, back=false, center=false, pitch=false;
    float x=0, y=0;
    bool trigger[2]{};
    bool speed=false;
};

// The host texture and the controller rays use the same screen plane.
struct CabinetPointer
{
    static constexpr float y=-.04f, z=-1.48f;
    static constexpr float setupY=.615f, setupZ=-1.445f;
    static float halfWidth(float aspect);
    Point point;
    int pixel=0; // One-based, in the skin's 1280 x 720 coordinate space.
    bool setup=false;
    static CabinetPointer aim(const Controller& hand, float aspect);
};

enum class Action { None, Select, Less, More, Save, Cancel, Reset };
struct SetupPointer
{
    static constexpr int rows=4;
    static constexpr float z=-1.35f;
    static constexpr float rowY(int i) { return .25f-.14f*i; }
    static constexpr float minusX=.105f, plusX=.69f, actionY=-.34f;
    static constexpr float actionX(int i) { return (i-1)*.54f; }
    static constexpr Action actions[]{Action::Save,Action::Cancel,Action::Reset};
    Point point;
    bool visible=false;
    Action action=Action::None;
    int row=-1;
    static SetupPointer aim(const Controller& hand);
};

class StickPitch
{
    // Degrees for the stick, centimetres for drum placement and player height.
    static constexpr std::array<int,SetupPointer::rows> limits{90,200,200,200};
    std::string path;
    std::array<int,SetupPointer::rows> saved{}, values{};
    Point offset{0,0,-.34f};
    void preview();
    bool save() const;
public:
    bool editing=false, saveFailed=false;
    explicit StickPitch(const char* filesDir);
    int row=0;
    int degrees() const { return values[0]; }
    int height() const { return values[1]; }
    int distance() const { return values[2]; }
    int playerHeight() const { return values[3]; }
    Point playerOffset() const { return {0,playerHeight()*.01f,0}; }
    Controller worldHand(Controller hand) const { hand.grip=hand.grip+playerOffset(); return hand; }
    Point head() const { return Head+Point{0,height()*.01f,-distance()*.01f}; }
    Stick pose(const Controller& hand) const;
    void adjust(bool reset, bool apply, bool cancel, int step, int move);
};
struct Stroke
{
    Stick last;
    Point impact;
    float travel=0;
    bool armed=false;
    Key update(Stick stick, int hand, Point head=Head);
};
// Shared with QuestInstallation.cs. Only the managed host enters these modes.
enum class InstallPhase : int { Off, Checking, Copying, StorageError, DataError, Starting };
// Borrowed only for a synchronous quest_frame call (QuestLane.cs).
struct LaneNote { int offset, end, kind; };
enum class View : int { Arcade, Forward, Horizontal, Ahead };
struct Track
{
    View view=View::Arcade;
    const LaneNote* notes=nullptr;
    int count=0, good=0, ok=0, miss=0, balloon=0;
};
struct Pulse
{
    float amplitude=0;
    int64_t nanoseconds=0;
};
struct Drum
{
    InstallPhase installation=InstallPhase::Off;
    int percent=0;
    bool installFailed() const { return installation==InstallPhase::StorageError || installation==InstallPhase::DataError; }
    explicit Drum(const char* filesDir=nullptr) : pitch(filesDir) {}
    StickPitch pitch;
    Input input;
    Stick sticks[2];
    SetupPointer pointers[2];
    CabinetPointer screenPointers[2];
    float pointerAspect=0;
    int screenClick=0;
    Track track;
    int score=-1, combo=0;
    bool menu=false;
    Stroke strokes[2];
    bool syncControls=false;
    struct Adjustment {
        int step=0, hand=-1, repeats=0;
        float delay=.45f;
    } adjustment;
    Key direction=None;
    bool songScroll=false;
    float scrollDelay=0, scrollHeld=0;
    std::array<Key,4> keys{};
    std::array<Pulse,2> pulses{};
    float flash[2]{};
    bool rim[2]{};
    bool metronome=false;
    int tempo=120, don=0, ka=0;
    float phase=0;
    bool tick=false;
    void resetTracking();
    void update(Input next, float dt);
};
}
