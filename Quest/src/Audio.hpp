#pragma once
#include <aaudio/AAudio.h>
#include <atomic>
#include <cmath>
#include <vector>

namespace vr
{
// Preview only. OpenTaiko provides its own sound when hosting the full game.
class Audio
{
    AAudioStream* stream=nullptr;
    std::vector<float> sample[3];
    std::atomic<unsigned> pending{0};
    size_t cursor[3]{};

    static aaudio_data_callback_result_t mix(AAudioStream*, void* data, void* output, int32_t frames)
    {
        auto& self=*static_cast<Audio*>(data);
        unsigned hits=self.pending.exchange(0);
        for (int i=0; i<3; ++i) if (hits & (1u<<i)) self.cursor[i]=0;
        for (int n=0; n<frames; ++n)
        {
            float v=0;
            for (int i=0; i<3; ++i)
                if (self.cursor[i]<self.sample[i].size()) v+=self.sample[i][self.cursor[i]++];
            static_cast<float*>(output)[n]=v;
        }
        return AAUDIO_CALLBACK_RESULT_CONTINUE;
    }

public:
    Audio()
    {
        for (int n=0; n<12000; ++n)
        {
            float t=n/48000.f;
            sample[0].push_back(.45f*std::exp(-19*t)*std::sin(590*t-4*std::exp(-80*t)));
            sample[1].push_back(.16f*std::exp(-60*t)*(std::sin(4200*t)+std::sin(6900*t)));
            sample[2].push_back(.17f*std::exp(-120*t)*std::sin(9800*t));
        }
        for (int i=0; i<3; ++i) cursor[i]=sample[i].size();
        AAudioStreamBuilder* builder=nullptr;
        if (AAudio_createStreamBuilder(&builder)!=AAUDIO_OK) return;
        AAudioStreamBuilder_setFormat(builder,AAUDIO_FORMAT_PCM_FLOAT);
        AAudioStreamBuilder_setChannelCount(builder,1);
        AAudioStreamBuilder_setSampleRate(builder,48000);
        AAudioStreamBuilder_setPerformanceMode(builder,AAUDIO_PERFORMANCE_MODE_LOW_LATENCY);
        AAudioStreamBuilder_setDataCallback(builder,mix,this);
        if (AAudioStreamBuilder_openStream(builder,&stream)==AAUDIO_OK)
            AAudioStream_requestStart(stream);
        AAudioStreamBuilder_delete(builder);
    }
    void play(int voice) { pending.fetch_or(1u<<voice); }
    ~Audio() { if (stream) AAudioStream_close(stream); }
};
}
