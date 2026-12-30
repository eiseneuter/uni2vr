#pragma once
// Uses the same fitted, padded panel pictures and poses as OpenXR.
namespace uni2vr::steam {
inline Matrix Transform(const XrPosef& pose) {
    const auto& p = pose.position;
    const auto& q = pose.orientation;
    float x = q.x, y = q.y, z = q.z, w = q.w;
    return {{{1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w), p.x},
             {2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w), p.y},
             {2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y), p.z}}};
}

void Session::Panels(const Ticket& ticket, const Layers& layers, Status& status) {
    if (!overlays) return;
    if (!layers.Eyes()) { HidePanels(); return; }
    const auto& f = g_panels[ticket.id.Slot()];
    XrCompositionLayerQuad quad[3]{};
    PanelQuads(ticket, quad);
    FpsLayer(quad[2]);
    for (int i = 0; i < 3; ++i) {
        int target = Hud + i;
        auto& q = quad[i];
        const auto& t = target == Fps ? g_fpsT : g_tgt[target];
        if (!layers.ready[target] || (g_dx12 ? !t.Local12() : !t.simTex) || !(q.size.width > 0 && q.size.height > 0)) {
            Hide(i);
            continue;
        }
        auto& handle = panel[i];
        auto ok = [&](vr::EVROverlayError error) {
            if (!error) return true;
            status.Issue("OpenVR overlay", error, target);
            if (error == vr::VROverlayError_InvalidHandle || error == vr::VROverlayError_UnknownOverlay) {
                handle = 0;
                shown[i] = false;
            } else Hide(i);
            return false;
        };
        if (!handle) {
            char key[80];
            sprintf_s(key, "uni2vr.%lu.%d", GetCurrentProcessId(), i);
            if (!ok(overlays->CreateOverlay(key, "Uni2VR", &handle))) continue;
        }
        auto matrix = Transform(q.pose);
        bool relative = target == Fps || (target == Hud && f.live && ticket.prediction.headValid);
        float aspect = q.size.width * t.sh / (q.size.height * t.sw);
        float curve = target == Hud && f.curve > .1f ? min(.923f, q.size.width / (6.2831853f * f.curve)) : 0;
        vr::D3D12TextureData_t data{};
        vr::Texture_t texture = g_dx12 ? Texture12(data, t.Local12(), SteamQueue12())
            : vr::Texture_t{t.simTex.Get(), vr::TextureType_DirectX, vr::ColorSpace_Gamma};
        shown[i] = true; // clear any partial update on failure
        if (!ok(overlays->SetOverlayFlag(handle, vr::VROverlayFlags_IsPremultiplied, true)) ||
            !ok(overlays->SetOverlaySortOrder(handle, i)) ||
            !ok(overlays->SetOverlayWidthInMeters(handle, q.size.width)) ||
            !ok(overlays->SetOverlayTexelAspect(handle, aspect)) ||
            !ok(overlays->SetOverlayCurvature(handle, curve)) ||
            !ok(relative ? overlays->SetOverlayTransformTrackedDeviceRelative(handle, vr::k_unTrackedDeviceIndex_Hmd, &matrix)
                         : overlays->SetOverlayTransformAbsolute(handle, vr::TrackingUniverseSeated, &matrix)) ||
            !ok(overlays->SetOverlayTexture(handle, &texture))) continue;
        ok(overlays->ShowOverlay(handle));
    }
}
} // namespace uni2vr::steam
