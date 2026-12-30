#pragma once
// Included by core.cpp after the common target and input declarations.
#include "openvr_provider.h"

void NeutralizePad();

namespace uni2vr::steam {
struct Session {
    HMODULE module = nullptr;
    decltype(&vr::VR_ShutdownInternal) shutdown = nullptr;
    vr::IVRSystem* system = nullptr;
    vr::IVRCompositor* compositor = nullptr;
    vr::IVROverlay* overlays = nullptr;
    vr::VROverlayHandle_t panel[3]{};
    bool shown[3]{}, quitting = false, hadFocus = false;
    int64_t periodNs = 0;
    float* input = g_in;

    bool Open() {
        wchar_t path[MAX_PATH];
        DWORD n = GetModuleFileNameW(g_module, path, MAX_PATH);
        if (!n || n >= MAX_PATH || !wcsrchr(path, L'\\')) return false;
        // Use only the SDK packaged beside this core. Do not resolve the
        // game's own openvr_api.dll or add any process-wide search paths.
        std::wstring file(path, wcsrchr(path, L'\\') + 1);
        file += L"uni2vr_openvr.dll";
        module = LoadLibraryExW(file.c_str(), nullptr, LOAD_LIBRARY_SEARCH_DLL_LOAD_DIR | LOAD_LIBRARY_SEARCH_SYSTEM32);
        if (!module) {
            Log("OpenVR loader unavailable (%lu)", GetLastError());
            guvr_status("OpenVR loader unavailable. Use an OpenVR package or clear UNI2VR_RUNTIME and restart.");
            return false;
        }
        auto init = reinterpret_cast<decltype(&vr::VR_InitInternal2)>(GetProcAddress(module, "VR_InitInternal2"));
        auto get = reinterpret_cast<decltype(&vr::VR_GetGenericInterface)>(GetProcAddress(module, "VR_GetGenericInterface"));
        auto stop = reinterpret_cast<decltype(shutdown)>(GetProcAddress(module, "VR_ShutdownInternal"));
        if (!init || !get || !stop) { Log("incomplete OpenVR loader"); Close(); return false; }
        vr::EVRInitError error = vr::VRInitError_None;
        init(&error, vr::VRApplication_Scene, nullptr);
        shutdown = stop;
        if (!error) system = static_cast<vr::IVRSystem*>(get(vr::IVRSystem_Version, &error));
        if (!error && system) error = system->SetSDKVersion(vr::k_nSteamVRVersionMajor,
            vr::k_nSteamVRVersionMinor, vr::k_nSteamVRVersionBuild);
        if (!error && system) compositor = static_cast<vr::IVRCompositor*>(get(vr::IVRCompositor_Version, &error));
        if (error || !system || !compositor) { Log("OpenVR scene initialization failed (%d)", error); Close(); return false; }
        compositor->SetTrackingSpace(vr::TrackingUniverseSeated);
        overlays = static_cast<vr::IVROverlay*>(get(vr::IVROverlay_Version, &error));
        if (error || !overlays) { overlays = nullptr; Log("OpenVR overlays unavailable (%d)", error); }
        Log("OpenVR scene connected");
        return true;
    }

    bool Adapter(LUID& luid) {
        int32_t index = -1;
        system->GetDXGIOutputInfo(&index);
        ComPtr<IDXGIFactory1> factory;
        ComPtr<IDXGIAdapter1> adapter;
        DXGI_ADAPTER_DESC1 desc{};
        if (index < 0 || FAILED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))) ||
            FAILED(factory->EnumAdapters1(index, &adapter)) || FAILED(adapter->GetDesc1(&desc))) return false;
        luid = desc.AdapterLuid;
        return true;
    }

    bool Configure(float scale) {
        LUID expected{};
        ComPtr<IDXGIDevice> device;
        ComPtr<IDXGIAdapter> adapter;
        DXGI_ADAPTER_DESC desc{};
        // BindExternal has already checked the D3D12 device against the headset LUID.
        if (!g_dx12 && Adapter(expected) && SUCCEEDED(g_dev.As(&device)) && SUCCEEDED(device->GetAdapter(&adapter)) &&
            SUCCEEDED(adapter->GetDesc(&desc)) && memcmp(&expected, &desc.AdapterLuid, sizeof expected)) {
            Log("OpenVR headset and game are on different GPUs");
            guvr_status("NEED_GPU");
            return false;
        }
        uint32_t w = 0, h = 0;
        system->GetRecommendedRenderTargetSize(&w, &h);
        if (!w || !h || w > 16384 || h > 16384 || !(scale > 0 && scale <= 8)) return false;
        g_recW = int(w);
        g_w = min(8192, int(w * scale)) & ~3;
        g_h = min(8192, int(h * scale)) & ~3;
        float hz = system->GetFloatTrackedDeviceProperty(vr::k_unTrackedDeviceIndex_Hmd, vr::Prop_DisplayFrequency_Float);
        if (!(hz >= 20 && hz <= 1000)) { Log("OpenVR display frequency unavailable"); return false; }
        periodNs = int64_t(1e9 / hz + .5);
        SetPeriod(1.f / hz);
        return g_w && g_h;
    }

    void ClearInput() { memset(input, 0, sizeof g_in); }
    void Focus(bool focused) {
        // Unity skips Controls.Update entirely on an empty prediction.
        // Release only Uni2VR's synthetic inputs, once on interruption.
        if (hadFocus && !focused) {
            for (int i = 0; i < 512; ++i) if (g_key[i]) guvr_key(i, 0);
            for (int i = 0; i < 5; ++i) if (g_btn[i]) guvr_mouse_button(i, 0);
            NeutralizePad();
            for (auto& pulse : g_pulse) pulse = 0;
        }
        hadFocus = focused;
    }
    void DiscardPulse(int hand) { g_pulse[hand] = 0; }
    void Haptic(int i, vr::TrackedDeviceIndex_t id) {
        int pulse = g_pulse[i].exchange(0);
        int strength = max(int(g_rumble[i]), pulse);
        if (strength > 8) system->TriggerHapticPulse(id, 0, (unsigned short)(min(255, strength) * 3999 / 255));
    }
    void Views(const Identity&, Prediction&, int);
    vr::Texture_t Texture(int i, vr::D3D12TextureData_t& data) {
        if (g_dx12) return Texture12(data, SteamEye12(i), SteamQueue12());
        return {g_tgt[i].simTex.Get(), vr::TextureType_DirectX, vr::ColorSpace_Gamma};
    }
    void Panels(const Ticket&, const Layers&, Status&);
    void Hide(int i) {
        if (panel[i] && shown[i]) {
            overlays->HideOverlay(panel[i]);
            overlays->ClearOverlayTexture(panel[i]);
            shown[i] = false;
        }
    }
    void HidePanels() { for (int i = 0; i < 3; ++i) Hide(i); }
    void Quit() { quitting = true; system->AcknowledgeQuit_Exiting(); }
    void Close() {
        Focus(false);
        HidePanels();
        for (auto& handle : panel) if (handle) {
            overlays->DestroyOverlay(handle);
            handle = 0;
        }
        if (compositor) compositor->ClearLastSubmittedFrame();
        overlays = nullptr;
        compositor = nullptr;
        system = nullptr;
        if (shutdown) { shutdown(); shutdown = nullptr; }
        if (module) { FreeLibrary(module); module = nullptr; }
    }
};
} // namespace uni2vr::steam

static uni2vr::steam::Session g_steam;
static uni2vr::steam::Provider<uni2vr::steam::Session, TargetRuntime> g_openvr(g_steam);
