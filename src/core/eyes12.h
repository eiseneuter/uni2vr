#pragma once

// Called inside the D3D12 provider's per-image command list. All passes are
// ordered on one direct queue, so the two eyes can share spatial scratch.
// Temporal feedback is private to each eye and reset with the session.
struct Eyes12 {
    using Texture = ComPtr<ID3D12Resource>;
    static constexpr DXGI_FORMAT raw = DXGI_FORMAT_R8G8B8A8_UNORM;
    static constexpr DXGI_FORMAT srgb = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    static constexpr DXGI_FORMAT fp16 = DXGI_FORMAT_R16G16B16A16_FLOAT;
    Texture colour[2], edges, weights, area, search;
    struct History : TemporalPose {
        Texture sample[2];
        int at = 0, width = 0, height = 0;
    } history[2];

    bool Lookup(Pass12& gpu) {
        if (area && search) return true;
        Texture a, s;
        if (!gpu.Texture(a, AREATEX_WIDTH, AREATEX_HEIGHT, DXGI_FORMAT_R8G8_UNORM) ||
            !gpu.Texture(s, SEARCHTEX_WIDTH, SEARCHTEX_HEIGHT, DXGI_FORMAT_R8_UNORM) ||
            !gpu.Upload(a.Get(), areaTexBytes, AREATEX_PITCH) ||
            !gpu.Upload(s.Get(), searchTexBytes, SEARCHTEX_PITCH)) return false;
        area = a;
        search = s;
        return true;
    }

    bool Draw(Pass12& gpu, int eye, ID3D12Resource* src, ID3D12Resource* dst, DXGI_FORMAT fmt,
              int w, int h, int W, int H, const float* e, const float* fov, const float* window) {
        if (eye < 0 || eye > 1 || !src || !dst || src == dst || w <= 0 || h <= 0 || W <= 0 || H <= 0) return false;
        History& t = history[eye];
        int aa = g_aa;
        float sharp = g_sharp, black = g_low;
        const bool tone = fabsf(black) > .001f;
        const bool down = w > W + W/50 || h > H + H/50;
        if (aa >= 3 && (window || !e || !fov)) aa = 2;
        if (aa < 3 || t.width != w || t.height != h) t.valid = false;
        if (aa >= 3) {
            const float minimum = aa == 5 ? .16f : .11f;
            if (sharp < minimum) sharp = minimum;
        }

        // The first pass performs the only vertical flip. The portal vertex
        // shader already maps the bottom row of the window to Unity UV.y=0.
        const View12 output{dst, fmt};
        auto first = [&](View12 target) {
            if (!window) return gpu.Draw(target, kHlsl, "ps0", {{src, srgb}});
            float quad[32]{};
            quad[16] = .5f;
            quad[17] = 1.f;
            memcpy(quad + 20, window, 12 * sizeof(float));
            return gpu.Draw(target, kHlsl, "ps0", {{src, srgb}}, nullptr, 0, quad, 32, kPost, "vicon", 6, true);
        };
        if (!aa && sharp <= 0 && !tone && !down) return first(output);

        for (auto& c : colour)
            if (!gpu.Texture(c, w, h, DXGI_FORMAT_R8G8B8A8_TYPELESS)) return false;
        auto view = [&](int i, DXGI_FORMAT format) { return View12{colour[i].Get(), format}; };
        if (!first(view(0, srgb))) return false;
        const float cb[8]{1.f/w, 1.f/h, float(w), float(h), sharp};
        int cur = 0;
        if (aa == 2 || aa == 4 || aa == 5) {
            if (!Lookup(gpu) || !gpu.Texture(edges, w, h, raw) || !gpu.Texture(weights, w, h, raw)) return false;
            const char* smaa = SmaaSource().c_str();
            View12 edge{edges.Get(), raw}, weight{weights.Get(), raw};
            if (!gpu.Draw(edge, smaa, "edge", {view(0, raw)}, cb, 8, nullptr, 0, kPost, "vs", 3, true) ||
                !gpu.Draw(weight, smaa, "weight", {edge, {area.Get(), DXGI_FORMAT_R8G8_UNORM},
                    {search.Get(), DXGI_FORMAT_R8_UNORM}}, cb, 8, nullptr, 0, kPost, "vs", 3, true)) return false;
            const bool last = aa == 2 && sharp <= 0 && !tone && w == W && h == H;
            if (!gpu.Draw(last ? output : view(1, srgb), smaa, "blend",
                          {view(0, srgb), weight}, cb, 8, nullptr, 0, kPost)) return false;
            if (last) return true;
            cur = 1;
        } else if (aa == 1) {
            if (!gpu.Draw(view(1, raw), kPost, "fxaa", {view(0, raw)}, cb, 8)) return false;
            cur = 1;
        }

        // Match the D3D11 filtering domain. Temporal feedback and contrast
        // operate on encoded colour. Blending and resizing use linear samples.
        if (aa >= 3) {
            for (auto& sample : t.sample)
                if (!gpu.Texture(sample, w, h, fp16)) return false;
            float motion[32]{};
            t.Constants(motion, e, fov, aa == 5);
            t.valid = false;
            View12 next{t.sample[1-t.at].Get(), fp16};
            if (!gpu.Draw(next, kPost, "taa", {view(cur, raw), {t.sample[t.at].Get(), fp16}}, cb, 8, motion, 32) ||
                !gpu.Draw(view(1-cur, raw), kPost, "copy", {next})) return false;
            cur = 1-cur;
        }
        if (sharp > 0) {
            if (!gpu.Draw(view(1-cur, raw), kPost, "sharp", {view(cur, raw)}, cb, 8)) return false;
            cur = 1-cur;
        }
        if (tone) {
            const float contrast[8]{black};
            if (!gpu.Draw(view(1-cur, raw), kPost, "tone", {view(cur, raw)}, contrast, 8)) return false;
            cur = 1-cur;
        }
        const float scale[8]{1.f/W, 1.f/H};
        if (!gpu.Draw(output, kPost, down ? "down" : "copy", {view(cur, srgb)}, scale, 8)) return false;
        if (aa >= 3) {
            t.at = 1-t.at;
            t.width = w;
            t.height = h;
            t.Remember(e);
        }
        return true;
    }
};
