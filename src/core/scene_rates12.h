#pragma once
#include "foveation.h"

namespace foveation {
// Producer only, before the color pair is borrowed. Unity applies the same
// full-eye projection at the scene resolution, before the final flip and resize.
struct SceneRates12 {
    RateMap eyes[2];
    uint32_t palettes[2]{};

    // 0 unavailable, 1 unchanged, 2 upload. Never retain managed storage.
    int Read(const uni2vr::Coordinator& frames, int token, int index, const Mask& mesh,
             int width, int height, int tile, uint32_t palette, uint8_t* bytes, int count, bool refresh) noexcept {
        if (!bytes || index < 0 || index > 1 || width < 64 || width > 16384 ||
            height < 64 || height > 16384 || (tile != 8 && tile != 16 && tile != 32) ||
            count != ((width+tile-1)/tile)*((height+tile-1)/tile)) return 0;
        auto* t = frames.PreparingFrame(token);
        if (!t || !t->prediction.render) return 0;
        const auto& view = t->prediction.eye[index];
        const auto& r = view.image;
        if (!view.valid || !Tangents(view.fov).Valid() || !Tangents(view.realFov).Valid() ||
            r.x || r.y || r.w <= 0 || r.h <= 0 || r.w != r.width || r.h != r.height) return 0;
        auto& map = eyes[index];
        try {
            bool changed = map.Update(*t, index, mesh, index == uni2vr::Left, width, height, tile);
            if (!changed && !refresh && palettes[index] == palette) return 1;
            for (int i = 0; i < count; ++i)
                bytes[i] = static_cast<uint8_t>(palette >> (map.rates[i]*8));
            palettes[index] = palette;
            return 2;
        } catch (...) {
            map = {};
            return 0;
        }
    }
};
}
