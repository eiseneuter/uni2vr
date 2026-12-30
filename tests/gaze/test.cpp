#include <cassert>
#include <cstdio>
#include <limits>
#include <thread>
#include "../../src/core/xr_foveation.h"
#include "../../src/core/scene_rates12.h"

using namespace foveation;
static const XrInstance instance = (XrInstance)(uintptr_t)1;
static const XrSession session = (XrSession)(uintptr_t)2;
static const XrActionSet controllers = (XrActionSet)(uintptr_t)3;
static const XrAction action = (XrAction)(uintptr_t)4;
static const XrSpace base = (XrSpace)(uintptr_t)5;
static const XrSpace space = (XrSpace)(uintptr_t)6;
static const XrActionSet gazeSet = (XrActionSet)(uintptr_t)7;
static constexpr XrTime predicted = 1000000000;
static XrTime sample = predicted - MaxAge;
static bool supported, active;
static int actions, located, destroyed, fetched[2];
static int attachments, syncs, poseReads, setsCreated, setsDestroyed;
static uint32_t attachedSets, syncedSets;
static bool rejectGaze, rejectSpace, spaceLive;
static XrResult syncResult = XR_SUCCESS;
static XrSpaceLocationFlags flags = 15;
static XrResult locateResult = XR_SUCCESS;
static XrQuaternionf direction{0,0,0,1};
static constexpr Frustum unit{-1,1,1,-1};
static uni2vr::Fov Angles(Frustum f) {
    return {atanf(f.left), atanf(f.right), atanf(f.up), atanf(f.down)};
}
static uni2vr::Prediction Views() {
    uni2vr::Prediction p{};
    p.render = p.focused = p.tracked = true;
    p.time = predicted;
    for (auto& v : p.eye) {
        v.valid = true;
        v.realFov = v.fov = Angles(unit);
        v.image = {256, 256, 0, 0, 256, 256};
    }
    return p;
}
static uni2vr::Ticket Frame() {
    return {{1,1,1,257}, Views(), Gaze | Visibility, {}};
}

XRAPI_ATTR XrResult XRAPI_CALL xrGetSystemProperties(XrInstance i, XrSystemId, XrSystemProperties* p) {
    assert(i == instance);
    auto ext = (XrSystemEyeGazeInteractionPropertiesEXT*)p->next;
    assert(ext->type == XR_TYPE_SYSTEM_EYE_GAZE_INTERACTION_PROPERTIES_EXT);
    ext->supportsEyeGazeInteraction = supported;
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrStringToPath(XrInstance, const char* path, XrPath* out) {
    if (!strcmp(path, "/interaction_profiles/ext/eye_gaze_interaction")) *out = 11;
    else { assert(!strcmp(path, "/user/eyes_ext/input/gaze_ext/pose")); *out = 12; }
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrCreateActionSet(XrInstance i, const XrActionSetCreateInfo* info, XrActionSet* out) {
    assert(i == instance && strcmp(info->actionSetName, "guvr") && setsCreated == setsDestroyed);
    ++setsCreated; *out = gazeSet; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrDestroyActionSet(XrActionSet set) {
    assert(set == gazeSet && !spaceLive && setsCreated == setsDestroyed + 1);
    ++setsDestroyed; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrCreateAction(XrActionSet set, const XrActionCreateInfo* info, XrAction* out) {
    assert(set == gazeSet && info->actionType == XR_ACTION_TYPE_POSE_INPUT && !info->countSubactionPaths);
    ++actions; *out = action; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrSuggestInteractionProfileBindings(XrInstance, const XrInteractionProfileSuggestedBinding* b) {
    assert(b->interactionProfile == 11 && b->countSuggestedBindings == 1 &&
        b->suggestedBindings->action == action && b->suggestedBindings->binding == 12);
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrAttachSessionActionSets(XrSession s, const XrSessionActionSetsAttachInfo* info) {
    ++attachments;
    assert(s == session && info->actionSets[0] == controllers);
    if (info->countActionSets == 2) {
        assert(info->actionSets[1] == gazeSet);
        if (rejectGaze) return XR_ERROR_RUNTIME_FAILURE;
    } else assert(info->countActionSets == 1);
    attachedSets = info->countActionSets;
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrSyncActions(XrSession s, const XrActionsSyncInfo* info) {
    ++syncs;
    syncedSets = info->countActiveActionSets;
    assert(s == session && syncedSets <= attachedSets);
    assert(info->activeActionSets[0].actionSet == controllers && !info->activeActionSets[0].subactionPath);
    if (syncedSets == 2)
        assert(spaceLive && info->activeActionSets[1].actionSet == gazeSet && !info->activeActionSets[1].subactionPath);
    else assert(syncedSets == 1);
    return syncResult;
}
XRAPI_ATTR XrResult XRAPI_CALL xrCreateActionSpace(XrSession s, const XrActionSpaceCreateInfo* info, XrSpace* out) {
    assert(s == session && info->action == action && !info->subactionPath && info->poseInActionSpace.orientation.w == 1);
    assert(attachedSets == 2 && !spaceLive);
    if (rejectSpace) return XR_ERROR_RUNTIME_FAILURE;
    spaceLive = true;
    *out = space; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrDestroySpace(XrSpace s) {
    assert(s == space && spaceLive); spaceLive = false; ++destroyed; return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrGetActionStatePose(XrSession s, const XrActionStateGetInfo* info, XrActionStatePose* state) {
    ++poseReads;
    assert(s == session && info->action == action && !info->subactionPath && syncedSets == 2 && syncResult == XR_SUCCESS);
    state->isActive = active;
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrLocateSpace(XrSpace s, XrSpace b, XrTime time, XrSpaceLocation* l) {
    ++located;
    assert(s == space && b == base && time == predicted);
    auto stamp = (XrEyeGazeSampleTimeEXT*)l->next;
    assert(stamp->type == XR_TYPE_EYE_GAZE_SAMPLE_TIME_EXT);
    stamp->time = sample;
    l->locationFlags = flags;
    l->pose.orientation = direction;
    return locateResult;
}

enum Fault { Good, Empty, Oversized, BadCount, Shrunk, BadIndex, Nonfinite, Degenerate, Reversed, Error, FillError };
static Fault fault;
static XrResult XRAPI_CALL Fetch(XrSession s, XrViewConfigurationType type, uint32_t eye, XrVisibilityMaskTypeKHR kind, XrVisibilityMaskKHR* m) {
    assert(s == session && type == XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO &&
        eye < 2 && kind == XR_VISIBILITY_MASK_TYPE_HIDDEN_TRIANGLE_MESH_KHR);
    ++fetched[eye];
    if (fault == Error) return XR_ERROR_RUNTIME_FAILURE;
    m->vertexCountOutput = fault == Empty ? 0 : fault == Oversized ? UINT32_MAX : 3;
    m->indexCountOutput = fault == BadCount ? 4 : 3;
    if (m->vertexCapacityInput) {
        if (fault == FillError) return XR_ERROR_SIZE_INSUFFICIENT;
        assert(m->vertexCapacityInput == 3 && m->indexCapacityInput == 3);
        m->vertices[0] = {-1,-1}; m->vertices[1] = {0,-1}; m->vertices[2] = {-1,0};
        m->indices[0] = 0; m->indices[1] = 1; m->indices[2] = 2;
        if (fault == Shrunk) m->vertexCountOutput = 2;
        if (fault == BadIndex) m->indices[2] = 3;
        if (fault == Nonfinite) m->vertices[0].x = std::numeric_limits<float>::quiet_NaN();
        if (fault == Degenerate) m->indices[2] = 1;
        if (fault == Reversed) { m->indices[1] = 2; m->indices[2] = 1; }
    }
    return XR_SUCCESS;
}
XRAPI_ATTR XrResult XRAPI_CALL xrGetInstanceProcAddr(XrInstance i, const char* name, PFN_xrVoidFunction* fn) {
    assert(i == instance && !strcmp(name, "xrGetVisibilityMaskKHR"));
    *fn = reinterpret_cast<PFN_xrVoidFunction>(Fetch);
    return XR_SUCCESS;
}

static void GazeCases(OpenXRFoveation& xr) {
    xr.Bind(instance, 1);
    assert(!actions && !setsCreated); // unsupported system
    supported = true;
    xr.Bind(instance, 1);
    assert(actions == 1);
    assert(xr.Attach(session, controllers) == XR_SUCCESS && attachedSets == 2 && attachments == 1);
    assert(xr.Capabilities() == Gaze);
    auto ticket = Frame();
    auto& p = ticket.prediction;
    p.eye[1].pose.qy = sinf(.1f);
    p.eye[1].pose.qw = cosf(.1f);
    p.eye[0].realFov.left = atanf(-.5f);
    p.eye[1].fov.right = atanf(2);
    auto& eyes = ticket.extras;
    auto read = [&](uint32_t expectedSets = 2, uint32_t features = Gaze, XrSpace reference = base) {
        const int before = syncs, poses = poseReads;
        bool ok = xr.Sync(session, controllers, reference, features, p, eyes);
        assert(ok == (expectedSets > 0 && syncResult == XR_SUCCESS));
        assert(syncs == before + (expectedSets > 0) && (!expectedSets || syncedSets == expectedSets));
        assert(poseReads == poses + (ok && expectedSets == 2));
        uni2vr::Validate(ticket, 0);
        assert(!!(eyes[0].valid & Gaze) == !!(eyes[1].valid & Gaze));
        return !!(eyes[0].valid & Gaze);
    };
    assert(!read() && !located);
    active = true;
    p.focused = false; assert(!read(0) && !located); p.focused = true;
    p.tracked = false; assert(!read(1) && !located); p.tracked = true;
    p.render = false; assert(!read(1) && !located); p.render = true;
    p.eye[1].valid = false; assert(!read(1) && !located); p.eye[1].valid = true;
    assert(!read(1, Gaze, XR_NULL_HANDLE) && !read(1, Visibility) && !read(1, 0) && !located);
    syncResult = XR_SESSION_NOT_FOCUSED; assert(!read() && !located); syncResult = XR_SUCCESS;
    assert(read() && located == 1);
    assert(eyes[0].u == .5f && eyes[0].v == .5f && eyes[0].sampleTime == sample);
    assert(std::fabs(eyes[1].u - (1+tanf(.2f))/3) < .00001f);
    sample--; assert(!read());
    sample = 0; assert(!read());
    sample = predicted+1; assert(!read());
    sample = predicted; flags = 3; assert(!read());
    flags = 15; locateResult = XR_ERROR_RUNTIME_FAILURE; assert(!read());
    locateResult = XR_SUCCESS; direction = {0,1,0,0}; assert(!read());
    direction = {0,0,0,0}; assert(!read());
    direction = {sinf(.45f),0,0,cosf(.45f)}; assert(!read());
    direction = {sinf(.35f),0,0,cosf(.35f)}; assert(read() && eyes[0].v > .9f);

    RateMap rates;
    Mask none;
    assert(rates.Update(ticket, 0, none, false, 256, 256));
    assert(rates.rates[14*16+8] == 0 && rates.rates[8*16+8] == 1);
    auto storage = rates.rates.data();
    assert(!rates.Update(ticket, 0, none, false, 256, 256));
    p.time += MaxAge+1;
    uni2vr::Validate(ticket, 0);
    assert(rates.Update(ticket, 0, none, false, 256, 256));
    assert(rates.rates[14*16+8] == 1 && rates.rates[8*16+8] == 0);
    assert(rates.rates.data() == storage);
    p.time = predicted;
    assert(read());
    assert(rates.Update(ticket, 0, none, false, 256, 256));
    active = false;
    eyes[0].valid |= Visibility;
    assert(xr.Sync(session, controllers, base, Gaze, p, eyes));
    assert(eyes[0].valid == Visibility && eyes[0].sampleTime == 0 && !eyes[1].valid);
    assert(!read());
    assert(rates.Update(ticket, 0, none, false, 256, 256));
    assert(rates.rates[8*16+8] == 0);
}

static void ControllerFallback() {
    enum Failure { Unsupported, Attach, Space, Sync };
    for (Failure failure : {Unsupported, Attach, Space, Sync}) {
        OpenXRFoveation xr;
        xr.enabled = Gaze;
        supported = failure != Unsupported;
        rejectGaze = failure == Attach;
        rejectSpace = failure == Space;
        int attempts = attachments, before = syncs, poses = poseReads;
        xr.Bind(instance, 1);
        assert(xr.Attach(session, controllers) == XR_SUCCESS);
        assert(attachments == attempts + 1 + rejectGaze && attachedSets == (failure >= Space ? 2u : 1u));
        auto t = Frame();
        if (failure == Sync) {
            syncResult = XR_ERROR_RUNTIME_FAILURE;
            assert(!xr.Sync(session, controllers, base, Gaze, t.prediction, t.extras));
            syncResult = XR_SUCCESS;
            ++before;
            assert(syncs == before && syncedSets == 2);
        }
        assert(!xr.Capabilities());
        assert(xr.Sync(session, controllers, base, Gaze, t.prediction, t.extras));
        assert(syncs == before+1 && syncedSets == 1 && poseReads == poses);
        xr.Drop();
        assert(!xr.gazeSet && !xr.action && !xr.space && setsCreated == setsDestroyed);
    }
    rejectGaze = rejectSpace = false;
}

static void MaskCases(OpenXRFoveation& xr) {
    xr.InitMasks(instance);
    auto& cache = xr.masks[1];
    assert(xr.Capabilities() == (Gaze | Visibility));
    auto ticket = Frame();
    auto& e = ticket.extras[1];
    auto& view = ticket.prediction.eye[1];
    auto read = [&](Frustum real, Frustum drawn) {
        e = {};
        view.realFov = Angles(real);
        view.fov = Angles(drawn);
        cache.Read(xr.getMask, session, ticket.id, 1, view, e);
        uni2vr::Validate(ticket, 0);
        return !!(e.valid & Visibility);
    };
    assert(read(unit, unit) && fetched[1] == 2);
    auto first = e.visibility.resource;
    auto& other = ticket.extras[0];
    xr.masks[0].Read(xr.getMask, session, ticket.id, 0, ticket.prediction.eye[0], other);
    assert(fetched[0] == 2 && other.visibility.resource && other.visibility.resource != first);
    assert(read(unit, unit) && fetched[1] == 2 && e.visibility.resource == first);
    RateMap rates;
    auto update = [&](bool mirror) { return rates.Update(ticket, 1, cache.mesh, mirror, 256, 256); };
    assert(update(false));
    assert(rates.rates[17] == 2 && rates.rates[0] == 1 && rates.rates[3*16+4] == 1);
    assert(update(true) && rates.rates[17] == 1);
    assert(update(false) && rates.rates[17] == 2);
    assert(read(unit, {-1.5f,1.5f,1.5f,-1.5f}) && fetched[1] == 4 && e.visibility.resource != first);
    assert(update(false) && rates.hidden[3*16+3] && !rates.hidden[17]);
    assert(read({-.9f,1,1,-1}, unit) && fetched[1] == 6);
    assert(!read(unit, {0,0,1,-1}) && fetched[1] == 6);
    assert(read(unit, unit) && fetched[1] == 8);
    XrEventDataVisibilityMaskChangedKHR changed{XR_TYPE_EVENT_DATA_VISIBILITY_MASK_CHANGED_KHR};
    changed.session = session; changed.viewConfigurationType = XR_VIEW_CONFIGURATION_TYPE_PRIMARY_STEREO;
    xr.Changed(session, changed);
    assert(read(unit, unit) && fetched[1] == 8);
    changed.viewIndex = 1; xr.Changed(session, changed);
    assert(update(false) && rates.rates[17] == 1); // stale attachment
    assert(read(unit, unit) && fetched[1] == 10);
    for (Fault bad : {Empty, Oversized, BadCount, Shrunk, BadIndex, Nonfinite, Degenerate, Reversed}) {
        fault = bad; xr.Changed(session, changed); assert(!read(unit, unit));
        int calls = fetched[1];
        fault = Good;
        for (int i = 0; i < 100; ++i) assert(!read(unit, unit) && fetched[1] == calls);
    }
    for (Fault transient : {Error, FillError}) {
        fault = transient;
        xr.Changed(session, changed);
        int calls = fetched[1];
        for (int skip : {1, 2, 4, 8, 16, 32, 64, 64}) {
            calls += transient == Error ? 1 : 2;
            assert(!read(unit, unit) && !e.visibility.resource && fetched[1] == calls);
            for (int i = 0; i < skip; ++i) assert(!read(unit, unit) && fetched[1] == calls);
        }
        fault = Good;
        assert(read(unit, unit) && fetched[1] == calls+2 && e.visibility.resource);
        assert(read(unit, unit) && fetched[1] == calls+2);
    }
    fault = Error; xr.Changed(session, changed); assert(!read(unit, unit));
    fault = Good; xr.Changed(session, changed); assert(read(unit, unit));
    xr.ResetMasks(); assert(read(unit, unit));
    auto previous = e.visibility.resource;
    xr.Drop(); assert(!xr.Capabilities()); assert(destroyed == 1 && !xr.space && !xr.action && !xr.getMask && !cache.mesh.revision);
    e.valid |= Gaze;
    cache.Read(xr.getMask, session, ticket.id, 1, view, e);
    assert(e.valid == Gaze && !e.visibility.resource);
    assert(!read(unit, unit));
    xr.enabled = Visibility; xr.InitMasks(instance);
    assert(read(unit, unit) && e.visibility.resource != previous);
    assert(rates.Update(ticket, 1, cache.mesh, false, 321, 257) && rates.rates.size() == 21*17);
}

// Exercise the actual ticket, mask cache and map together, including the Unity
// render-thread window between prediction and texture publication.
struct Source final : uni2vr::Runtime {
    OpenXRFoveation xr;
    uni2vr::Status status;
    int predictions = 0;
    uint32_t Capabilities() const override { return xr.Capabilities(); }
    uni2vr::Status& Result() override { return status; }
    bool Predict(const uni2vr::Identity& id, uni2vr::Prediction& p, uni2vr::EyeExtras (&eyes)[2], uint32_t features) override {
        ++predictions;
        p = Views();
        if (features & Visibility)
            for (uint32_t i = 0; i < 2; ++i)
                xr.masks[i].Read(xr.getMask, session, id, i, p.eye[i], eyes[i]);
        xr.Sync(session, controllers, base, features, p, eyes);
        return true;
    }
    bool Begin(const uni2vr::Ticket&) override { return true; }
    bool Image(const uni2vr::Ticket&, int, uni2vr::Graphics&) override { return true; }
    bool End(const uni2vr::Ticket&, const uni2vr::Layers&) override { return true; }
    void Cancel(const uni2vr::Ticket&) noexcept override {}
};
struct Renderer final : uni2vr::Graphics {
    uint32_t features = Gaze | Visibility;
    int releases = 0;
    uint32_t Capabilities() const override { return features; }
    uni2vr::Layers Prepare(const uni2vr::Ticket&, uni2vr::Status&) override { return {{true,true}}; }
    bool Write(const uni2vr::Ticket&, int, uint32_t, uni2vr::Status&) override { return true; }
    void Finish(const uni2vr::Ticket&, uni2vr::Layers&, uni2vr::Status&) override {}
    void Release(const uni2vr::Ticket&) noexcept override { ++releases; }
};
static void EarlyDraws() {
    uni2vr::Coordinator frames;
    Source source;
    Renderer graphics;
    auto& xr = source.xr;
    xr.enabled = Gaze | Visibility;
    xr.Bind(instance, 1);
    assert(xr.Attach(session, controllers) == XR_SUCCESS);
    xr.InitMasks(instance);
    active = true;
    const int before = located;
    assert(frames.Start(source, graphics, 42));
    const auto* ticket = frames.Predict();
    assert(ticket && ticket->capabilities == (Gaze | Visibility));
    const int token = ticket->id.token;
    assert(frames.PreparingFrame(token) == ticket && located == before+1);
    SceneRates12 scene;
    std::vector<uint8_t> upload(1024);
    auto render = [&](int id, int eye, int tile, int count, uint32_t palette = 0x0a0500u, bool refresh = false) {
        return scene.Read(frames, id, eye, xr.masks[eye].mesh, 256, 256, tile, palette, upload.data(), count, refresh);
    };
    assert(!render(token-4, 1, 16, 256) && !render(token, 1, 0, 256) && !render(token, 1, 8, 256));
    assert(render(token, 0, 16, 256) == 2 && upload[17] == 5); // mirror
    assert(render(token, 1, 16, 256) == 2 && upload[17] == 10 && upload[14*16+8] == 0);
    assert(render(token, 1, 16, 256) == 1);
    assert(render(token, 1, 16, 256, 0x050500u) == 2 && upload[17] == 5);
    assert(render(token, 1, 16, 256, 0x050500u, true) == 2);
    assert(render(token, 1, 8, 1024) == 2 && upload[2*32+2] == 10 && upload[28*32+16] == 0);
    assert(render(token, 1, 32, 64) == 2 && upload[7*8+4] == 0);
    assert(scene.Read(frames, token, 1, xr.masks[1].mesh, 321, 257, 32, 0x0a0500u, upload.data(), 11*9, false) == 2);
    RateMap maps[2];
    auto draw = [&](const uni2vr::Ticket& t) {
        assert(&t == ticket && !graphics.releases);
        for (uint32_t i = 0; i < 2; ++i) {
            assert(t.extras[i].valid == (Gaze | Visibility));
            assert(uni2vr::Matches(t.extras[i].visibility, t, i));
            maps[i].Update(t, i, xr.masks[i].mesh, i == 0, 256, 256);
            assert(maps[i].rates[14*16+8] == 0 && maps[i].rates[17] == (i ? 2 : 1));
        }
    };
    std::thread early([&] {
        assert(!frames.WithFrame(token-4, draw));
        assert(frames.WithFrame(token, draw));
    });
    early.join();
    assert(frames.Publish(token) && frames.WithFrame(token, draw));
    assert(!render(token, 1, 16, 256));
    assert(frames.Consume(token) && !frames.WithFrame(token, draw));
    assert(source.predictions == 1 && graphics.releases == 1 && located == before+1);

    ticket = frames.Predict();
    assert(ticket);
    uni2vr::EyeExtras late[] = {ticket->extras[0], ticket->extras[1]};
    late[1].visibility.id.graphics++;
    late[1].sampleTime -= MaxAge+1;
    const int next = ticket->id.token;
    assert(frames.Publish(next, late));
    assert(!frames.WithFrame(token, draw));
    assert(frames.WithFrame(next, [&](const uni2vr::Ticket& t) {
        assert(t.extras[0].valid == (Gaze | Visibility) && !t.extras[1].valid);
        assert(maps[1].Update(t, 1, xr.masks[1].mesh, false, 256, 256));
        assert(maps[1].rates[17] == 1 && maps[1].rates[8*16+8] == 0);
    }));
    assert(frames.Consume(next));

    graphics.features = Visibility;
    ticket = frames.Predict();
    assert(ticket && ticket->extras[1].valid == Visibility && located == before+2 && syncedSets == 1);
    const int cancelled = ticket->id.token;
    assert(frames.Invalidate() && !frames.WithFrame(cancelled, draw) && graphics.releases == 3);
    xr.Drop();
    assert(frames.Start(source, graphics, 43));
    ticket = frames.Predict();
    assert(ticket && !ticket->capabilities && !ticket->extras[1].valid);
    assert(!frames.WithFrame(cancelled, draw) && frames.Invalidate());
}

int main() {
    OpenXRFoveation xr;
    const char* names[4]{};
    uint32_t count = 2;
    std::vector<XrExtensionProperties> extensions(2);
    strcpy_s(extensions[0].extensionName, XR_KHR_VISIBILITY_MASK_EXTENSION_NAME);
    xr.Extensions(0, extensions, names, count); assert(count == 2 && !xr.enabled);
    xr.Extensions(Gaze, extensions, names, count); assert(count == 2 && !xr.enabled);
    xr.Extensions(Visibility, extensions, names, count); assert(count == 3 && xr.enabled == Visibility);
    strcpy_s(extensions[1].extensionName, XR_EXT_EYE_GAZE_INTERACTION_EXTENSION_NAME);
    count = 2; xr.Extensions(Gaze | Visibility, extensions, names, count);
    assert(count == 4 && xr.enabled == (Gaze | Visibility));
    GazeCases(xr);
    MaskCases(xr);
    ControllerFallback();
    EarlyDraws();
    assert(setsCreated == setsDestroyed && !spaceLive);
    puts("Gaze, visibility and VRS map tests passed.");
}
