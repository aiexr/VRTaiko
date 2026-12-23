#include "Drum.hpp"
#include <algorithm>
#include <charconv>
#include <cmath>
#include <cstdio>
#include <fstream>

namespace vr
{
SetupPointer SetupPointer::aim(const Controller& hand)
{
    // Use the unadjusted aim so changing the stick angle cannot move the cursor.
    if (!hand.tracked || hand.grip.z <= z) return {};
    Point direction=rotate(hand.aim,{0,0,-1});
    if (direction.z >= -.01f) return {};
    Point p=hand.grip+direction*((z-hand.grip.z)/direction.z);
    if (std::abs(p.x)>.94f || std::abs(p.y+.04f)>.53f) return {};
    for (int i=0; i<rows; ++i)
    {
        if (std::abs(p.y-rowY(i))<.067f && std::abs(p.x)<.79f)
        {
            if (std::abs(p.x-minusX)<.10f) return {p,true,Action::Less,i};
            if (std::abs(p.x-plusX)<.10f) return {p,true,Action::More,i};
            return {p,true,Action::Select,i};
        }
    }
    for (int i=0; i<3; ++i)
        if (std::abs(p.y-actionY)<.06f && std::abs(p.x-actionX(i))<.25f)
            return {p,true,actions[i]};
    return {p,true};
}

StickPitch::StickPitch(const char* filesDir)
{
    if (!filesDir || !*filesDir) return;
    path = std::string(filesDir)+"/stick-pitch";
    std::ifstream file(path, std::ios::binary);
    char buffer[24];
    file.read(buffer,sizeof(buffer));
    if (!file.eof() || file.bad() || !file.gcount()) return;
    // Older installations saved just the angle, or angle and drum placement.
    auto end = buffer+file.gcount();
    const char* cursor = buffer;
    decltype(values) loaded{};
    for (int i=0; i<SetupPointer::rows; ++i)
    {
        if (i && *cursor++!=' ') return;
        auto result = std::from_chars(cursor,end,loaded[i]);
        int limit = limits[i];
        if (result.ec != std::errc{} || loaded[i]<-limit || loaded[i]>limit) return;
        cursor = result.ptr;
        if (cursor == end)
        {
            if (i==1) return;
            break;
        }
    }
    if (cursor != end) return;
    saved = values = loaded;
    preview();
}

bool StickPitch::save() const
{
    if (path.empty()) return false;
    // Replace the private preference only after a complete write. Never touch
    // the external game data, even when the Android host is running.
    auto temp = path+".tmp";
    std::ofstream file(temp, std::ios::binary | std::ios::trunc);
    file << degrees() << ' ' << height() << ' ' << distance() << ' ' << playerHeight();
    file.close();
    if (file && std::rename(temp.c_str(),path.c_str()) == 0) return true;
    std::remove(temp.c_str());
    return false;
}

void StickPitch::preview()
{
    float radians = degrees() * (3.14159265f/180);
    offset = {0,.34f*std::sin(radians),-.34f*std::cos(radians)};
}

Stick StickPitch::pose(const Controller& hand) const
{
    if (!hand.tracked) return {};
    // Pitch in the controller's aim frame before applying tracking, so roll
    // rotates the pitch axis too. Drawing and swept collisions share this tip.
    Point base=worldHand(hand).grip;
    return {base,base+rotate(hand.aim,offset),true};
}

void StickPitch::adjust(bool reset, bool apply, bool cancel, int step, int move)
{
    if (!editing) { row = 0; editing = true; return; }
    if (cancel) { values = saved; preview(); }
    else if (apply)
    {
        if (!save()) { saveFailed = true; return; }
        saved = values;
    }
    else
    {
        row = std::clamp(row+move,0,SetupPointer::rows-1);
        if (reset || step)
        {
            int limit = limits[row];
            values[row] = reset ? 0 : std::clamp(values[row]+step,-limit,limit);
            preview();
        }
        return;
    }
    editing = saveFailed = false;
}
}
