// Included by core.cpp. Both APIs share prediction, acquisition and layer submission.
static bool Bind12(void* texture, XrGraphicsBindingD3D12KHR& binding) {
    XrGraphicsRequirementsD3D12KHR gr{XR_TYPE_GRAPHICS_REQUIREMENTS_D3D12_KHR};
    gr.minFeatureLevel = D3D_FEATURE_LEVEL_11_0;
    if (!g_sim && !g_useOpenVR) {
        PFN_xrGetD3D12GraphicsRequirementsKHR req = nullptr;
        if (XRC(xrGetInstanceProcAddr(g_inst, "xrGetD3D12GraphicsRequirementsKHR",
                reinterpret_cast<PFN_xrVoidFunction*>(&req))) != XR_SUCCESS || !req ||
                XRC(req(g_inst, g_sys, &gr)) != XR_SUCCESS) return false;
    }
    if (g_useOpenVR && !g_steam.Adapter(gr.adapterLuid)) return false;
    auto b = g_d3d12.BindExternal(static_cast<IUnknown*>(texture), g_deviceGeneration,
        g_sim ? nullptr : &gr.adapterLuid, gr.minFeatureLevel);
    if (!b.device) {
        Log("D3D12 device or direct queue unavailable. Check the headset adapter and feature level 0x%x", gr.minFeatureLevel);
        return false;
    }
    g_binding12 = b;
    binding.device = b.device;
    binding.queue = b.queue;
    Log("D3D12 using a dedicated direct queue on the Unity device");
    return true;
}

API void guvr_submit12(int token, int complete) {
    auto t = g_frames.PreparingFrame(token);
    if (!g_dx12 || !t) return;
    if (complete > 0 && (g_surfaces12.token != token || !(g_surfaces12.ready & 3))) complete = -1;
    g_surfaces12.finished = complete > 0;
    if (complete <= 0) g_surfaces12.ready = 0;
    if (complete < 0) {
        g_runtime->Result().Issue("D3D12 Unity handoff failed", E_FAIL);
        g_runtime->Result().restart = true;
    }
    if (!g_frames.Publish(token) || !g_frames.Consume(token)) return;
    ReportFrame();
    SetEvent(g_done);
    if (complete < 0) {
        DropSession();
        g_state = Failed;
        guvr_status("D3D12 texture handoff failed. Disable Direct3D 12 and restart the game.");
    }
}
