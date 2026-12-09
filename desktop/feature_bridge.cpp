/* SPDX-License-Identifier: GPL-3.0-only */
#include "high_accuracy_detector.h"
#include "temporal_csi_sampler.h"
#include "ml_weights.h"
#include <array>
#include <algorithm>
#include <cstring>

namespace {
using namespace espectre;
TemporalCsiSampler sampler(100,1000);
HighAccuracyDetector detector(100);
std::array<int8_t,128> pending{};
uint32_t pending_time{};
bool pending_valid{};
constexpr uint8_t order[] = {45,6,14,25,48,46,47,49};
static_assert(sizeof(ML_FEATURE_IDS) == sizeof(order), "Update desktop feature labels");
}
extern "C" __declspec(dllexport) void reset_features() {
    sampler.reset();
    detector.clear_buffer();
    detector.set_minimum_valid_samples(sampler.minimum_valid_slots());
    pending_valid=false;
}
// Receive validated HT20 V8 records, concatenated by the desktop view.
extern "C" __declspec(dllexport) int feature_batch(const uint8_t* bytes,int length,float* out) {
    if (length < 192 || length%192 || !bytes || !out) return 0;
    for (int off=0;off<length;off+=192) {
        const auto* r=bytes+off;
        if (r[2]!=8 || r[3]!=64 || r[10]!=64 || r[12]!=128 || r[63]!=1) {
            reset_features(); continue;
        }
        uint32_t ts;
        std::memcpy(&ts,r+((r[5]&2)?30:22),sizeof(ts));
        if (sampler.admit(ts) && pending_valid) {
            if (sampler.reset_required()) detector.clear_buffer();
            detector.set_packet_timestamp_us(pending_time);
            detector.advance_missing_slots(static_cast<uint32_t>(std::min<uint64_t>(100,sampler.missing_slots_before())));
            detector.process_packet(pending.data(),pending.size());
            pending_valid=false;
        }
        if (sampler.gap_reset_required()) { detector.clear_buffer(); pending_valid=false; }
        if (sampler.selected_current()) {
            std::memcpy(pending.data(),r+64,pending.size());
            // The raw stream is already in centered bin order. LLTF lacks four edge tones.
            const bool classic = r[4]==1 || r[4]==2 || r[4]==3;
            prepare_ht20_detector_input(pending.data(),128,r[62]==1,(r[5]&1)!=0,
                classic?Ht20BinLayout::CLASSIC:Ht20BinLayout::CENTERED);
            pending_time=ts; pending_valid=true;
        }
    }
    float values[8];
    if (!sampler.is_ready() || !detector.read_features(values,8)) return 0;
    for (unsigned i=0;i<8;++i) {
        auto slot=std::find(ML_FEATURE_IDS,ML_FEATURE_IDS+8,order[i]);
        if (slot==ML_FEATURE_IDS+8) return 0;
        out[i]=values[slot-ML_FEATURE_IDS];
    }
    return 1;
}
