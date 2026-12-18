#include "Drum.hpp"
#include <algorithm>
#include <charconv>
#include <cmath>
#include <cstdio>
#include <fstream>

namespace vr
{
StickPitch::StickPitch(const char* filesDir)
{
    if (!filesDir || !*filesDir) return;
    path = std::string(filesDir)+"/stick-pitch";
    std::ifstream file(path, std::ios::binary);
    char buffer[8];
    file.read(buffer,sizeof(buffer));
    if (!file.eof() || file.bad() || !file.gcount()) return;
    int value;
    auto end = buffer+file.gcount();
    auto result = std::from_chars(buffer,end,value);
    if (result.ec != std::errc{} || result.ptr != end || value < -Limit || value > Limit) return;
    saved = value;
    preview(saved);
}

bool StickPitch::save() const
{
    if (path.empty()) return false;
    // Replace the private preference only after a complete write. Never touch
    // the external game data, even when the Android host is running.
    auto temp = path+".tmp";
    std::ofstream file(temp, std::ios::binary | std::ios::trunc);
    file << angle;
    file.close();
    if (file && std::rename(temp.c_str(),path.c_str()) == 0) return true;
    std::remove(temp.c_str());
    return false;
}

void StickPitch::preview(int degrees)
{
    angle = std::clamp(degrees,-Limit,Limit);
    float radians = angle * (3.14159265f/180);
    offset = {0,.34f*std::sin(radians),-.34f*std::cos(radians)};
}

Stick StickPitch::pose(const Controller& hand) const
{
    if (!hand.tracked) return {};
    // Pitch in the controller's aim frame before applying tracking, so roll
    // rotates the pitch axis too. Drawing and swept collisions share this tip.
    return {hand.grip,hand.grip+rotate(hand.aim,offset),true};
}

void StickPitch::adjust(bool reset, bool apply, bool cancel, int step)
{
    if (!editing) { editing = true; return; }
    if (cancel) preview(saved);
    else if (apply)
    {
        if (!save()) { saveFailed = true; return; }
        saved = angle;
    }
    else
    {
        if (reset || step) preview(reset ? 0 : angle+step);
        return;
    }
    editing = saveFailed = false;
}
}
