#pragma once
#include "lifecycle.h"
#include <d3d12.h>
#include <memory>
#include <optional>

struct IUnityInterfaces;
struct IUnityGraphicsD3D12v7;

namespace uni2vr {
// Internal native boundary. One instance per Unity graphics generation.
class D3D12Graphics final : public Graphics {
public:
    // Managed scene drawing opts in independently of XR texture transfer.
    void SceneFeatures(uint32_t requested) { sceneFeatures = requested & (Gaze | Visibility); }
    uint32_t Capabilities() const override { return sceneFeatures.load(); }

    struct Source {
        ID3D12Resource* texture;
        // Exact producer state at handoff. COMMON is a real state, not "unknown".
        std::optional<D3D12_RESOURCE_STATES> state;
    };
    struct Chain {
        ID3D12Resource* const* images;
        uint32_t count;
        // Typed format negotiated at xrCreateSwapchain, even for typeless images.
        DXGI_FORMAT format = DXGI_FORMAT_UNKNOWN;
    };
    struct Binding {
        ID3D12Device* device;
        ID3D12CommandQueue* queue;
    };

    D3D12Graphics();
    ~D3D12Graphics() override;

    // No-install host. Only our own simultaneous-access textures can enter this path.
    Binding BindExternal(IUnknown* probe, uint64_t generation, const LUID* adapter, D3D_FEATURE_LEVEL minimum);
    bool CreateExternal();
    // Borrow the pair only after the XR queue has finished reading it.
    bool Borrow(const Coordinator&, const Ticket&, ID3D12Resource* (&textures)[2], Status&);
    // The producer must observe Unity's GraphicsFence.passed before returning the pair.
    bool Complete(const Coordinator&, const Ticket&);
    bool ConsumeExternal(int token, Coordinator&);
    bool Drain();
    // SteamVR consumes a shader-readable pair on our queue after both copies.
    bool SignalConsumer(Status&);
    // Only simulator-owned destinations may be read back.
    bool EnableSnapshots();
    void RequestSnapshot();
    using Snapshot = void (*)(int eye, const BYTE* rgba, UINT pitch);
    bool ReadSnapshots(Snapshot save);

    // Unity device initialization. Negative means unavailable, keep the D3D11 route.
    int Configure(IUnityInterfaces*);
    // Only from the configured queue-access callback. Pass the OpenXR requirements.
    Binding Bind(int eventId, uint64_t generation, LUID adapter, D3D_FEATURE_LEVEL minimum);
    bool Consume(int eventId, int token, Coordinator&);
    // Retry a failed queue signal only inside the same configured callback.
    bool RecoverSignal(int eventId);

    // Serialized by the host between tickets. Replace both chains or neither.
    bool Resize(const Chain (&)[2], Status* result = nullptr);
    // Pass the ticket returned by Predict itself, before Publish. Keep the Unity textures alive.
    bool Capture(const Coordinator&, const Ticket&, const Source (&)[2]);
    // After Invalidate. Keep the adapter and chains alive while this returns false.
    bool Retire();

private:
    Layers Prepare(const Ticket&, Status&) override;
    bool Write(const Ticket&, int, uint32_t, Status&) override;
    void Finish(const Ticket&, Layers&, Status&) override;
    void Release(const Ticket&) noexcept override;

    std::atomic<uint32_t> sceneFeatures{0};
    struct State;
    std::unique_ptr<State> gpu;
    IUnityGraphicsD3D12v7* unity = nullptr;
    int event = -1;
    Binding BindQueue(ID3D12Device*, ID3D12CommandQueue*, uint64_t, LUID, D3D_FEATURE_LEVEL);
    bool InEvent(int id) const;
};
} // namespace uni2vr
