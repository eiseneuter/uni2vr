#pragma once
#include <d3d9.h>

// One event fences all successful StretchRects. Never reuse an unconfirmed query.
template<class Status, class Device, class Query, class Clock>
static bool Wait9(Status& status, Device* device, Query& query, Clock tick) {
    auto fail = [&](const char* stage, HRESULT hr) {
        query = nullptr;
        return status.Issue(stage, hr);
    };
    if (!query) {
        HRESULT hr = device->CreateQuery(D3DQUERYTYPE_EVENT, &query);
        if (hr != S_OK || !query) return fail("D3D9 CreateQuery", hr == S_OK ? E_POINTER : hr);
    }
    HRESULT hr = query->Issue(D3DISSUE_END);
    if (hr != S_OK) return fail("D3D9 Issue", hr);
    auto start = tick();
    for (;;) {
        BOOL done = FALSE;
        hr = query->GetData(&done, sizeof done, D3DGETDATA_FLUSH);
        if (hr == S_OK && done) return true;
        if (hr != S_FALSE) return fail("D3D9 GetData", hr == S_OK ? E_FAIL : hr);
        if (tick() - start >= 100) return fail("D3D9 query timeout", HRESULT_FROM_WIN32(ERROR_TIMEOUT));
        YieldProcessor();
    }
}

struct Copies9 {
    unsigned ready = 0, shared = 0;
    template<class Status>
    void Record(Status& status, int i, bool gpu, HRESULT hr) {
        if (hr == S_OK) (gpu ? shared : ready) |= 1u << i;
        else status.Issue(gpu ? "D3D9 StretchRect" : "D3D9 readback", hr, i);
    }
    template<class Picture, class Texture, class Wait>
    void Publish(const Picture* pictures, Texture* out, Wait wait) const {
        unsigned valid = ready;
        if (shared && wait()) valid |= shared;
        if ((valid & 3) != 3) valid &= ~3u; // both eyes or neither
        for (int i = 0; i < 5; i++) out[i] = (valid & (1u << i)) ? pictures[i].t : Texture{};
    }
};
