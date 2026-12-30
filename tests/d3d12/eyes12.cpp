#include "WarpPass12.h"
#include "eyes12.h"

// Synthetic bottom-up encoded RGBA. The diagonal blue edge exercises both
// spatial AA modes. Red and green carry orientation and gamma references.
constexpr int w = 66, h = 48;
int main() {
    WarpPass12 test;
    auto& gpu = test.gpu;
    Eyes12 eyes;

    constexpr auto format = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB;
    ComPtr<ID3D12Resource> source, target;
    assert(gpu.Texture(source, w, h, DXGI_FORMAT_R8G8B8A8_TYPELESS));
    std::vector<BYTE> pixels(w*h*4);
    for (int y = 0; y < h; ++y) for (int x = 0; x < w; ++x) {
        auto p = pixels.data() + 4*(y*w+x);
        p[0] = y >= h/2 ? 177 : 54;
        p[1] = x >= w/2 ? 133 : 87;
        p[2] = x > 2*y ? 223 : 35;
        p[3] = 255;
    }
    test.Begin();
    assert(gpu.Upload(source.Get(), pixels.data(), w*4));
    test.Submit();
    float pose[8]{1,0,0,0,1}, fov[4]{-1,1,1,-1};
    auto draw = [&](int aa, int index, const float* window = nullptr, int W = w, int H = h) {
        g_aa = aa;
        test.Begin();
        assert(gpu.Texture(target, W, H, format));
        assert(eyes.Draw(gpu, index, source.Get(), target.Get(), format, w, h, W, H, pose, fov, window));
        return test.Read(target.Get());
    };
    auto plain = draw(0, 0);
    for (int y = 0; y < h; ++y)
        for (int i = 0; i < w*4; ++i)
            assert(abs(int(plain[y*w*4+i])-pixels[(h-1-y)*w*4+i]) <= 1);
    for (int aa : {1,2,3,4,5}) {
        auto result = draw(aa, 0);
        assert(result != plain);
        assert(abs(int(result[0])-177) <= 2 && abs(int(result[4*w*(h-1)])-54) <= 2);
        assert(eyes.history[0].valid == (aa >= 3) && !eyes.history[1].valid);
    }
    auto prev = eyes.history[0].at;
    draw(5, 1);
    assert(eyes.history[1].valid && eyes.history[0].at == prev);
    draw(5, 0);
    assert(eyes.history[0].at != prev);
    float motion[32]{};
    eyes.history[0].Constants(motion, pose, fov, true);
    assert(motion[17] == 1 && motion[0] == 1 && motion[5] == 1 && motion[10] == 1);
    pose[5] = 2.f;
    eyes.history[0].Constants(motion, pose, fov, false);
    assert(motion[17] == 0);
    pose[5] = 0;

    float window[12]{0,0,0,1, 1,0,0,0, 0,1,0,0};
    for (int aa : {0,5}) {
        auto portal = draw(aa, 0, window);
        assert(!eyes.history[0].valid && eyes.history[1].valid);
        assert(!portal[0] && !portal[3]);
        assert(abs(int(portal[4*(w*16+w/2)])-177) <= 2);
        assert(abs(int(portal[4*(w*32+w/2)])-54) <= 2);
    }
    g_low = .1f;
    auto tone = draw(0, 0);
    assert(abs(int(tone[0])-185) <= 1);
    g_low = 0;
    g_sharp = .6f;
    assert(draw(0, 0) != plain);
    auto reduced = draw(4, 1, nullptr, w/2, h/2);
    assert(reduced.size() == w*h && abs(int(reduced[0])-177) <= 2);
    puts("D3D12 WARP eye shading, spatial AA, temporal history, tone, scaling and portal passed.");
}
