// Synthetic runtime only. No Unity, graphics objects or external process.
#include "../../src/core/il2cpp_callbacks.h"
#include <stddef.h>
#include <string.h>
#define API extern "C" __declspec(dllexport)

struct Class { const char* ns; const char* name; int32_t bytes; Class* parent = nullptr; };
static Class component{"UnityEngine","Component",0}, camera{"UnityEngine","Camera",0,&component},
    transform{"UnityEngine","Transform",0,&component}, texture{"UnityEngine","Texture",0},
    renderTexture{"UnityEngine","RenderTexture",0,&texture}, vector3{"UnityEngine","Vector3",12},
    quaternion{"UnityEngine","Quaternion",16}, matrix{"UnityEngine","Matrix4x4",64},
    single{"System","Single",4}, boolean{"System","Boolean",1}, integer{"System","Int32",4},
    pointer{"System","IntPtr",sizeof(void*)}, nothing{"System","Void",0};
static Class* classes[] = { &component, &camera, &transform, &texture, &renderTexture, &vector3,
    &quaternion, &matrix, &single, &boolean, &integer, &pointer, &nothing };

struct Object { Class* type; void* monitor; void* cached; };
struct Array { Class* type; void* monitor; void* bounds; uintptr_t length; Object* items[2]; };
struct Box { Class* type; void* monitor; unsigned char data[64]; };
static_assert(offsetof(Object, cached) == 2 * sizeof(void*));
static_assert(offsetof(Array, items) == 4 * sizeof(void*));
static_assert(offsetof(Box, data) == 2 * sizeof(void*));
static Object cam{&camera,nullptr,&cam}, tr{&transform,nullptr,&tr}, rt{&renderTexture,nullptr,&rt};
static Array cameras{&camera,nullptr,nullptr,2,{nullptr,&cam}};
static Box box{};
static Object* target = &rt;
static float fov, position[3], rotation[4], projection[16];
static uint8_t ortho;
static int32_t mask;
#ifdef _WIN64
static uintptr_t nativeTexture = 0xFEDCBA9876543210ull;
#else
static uintptr_t nativeTexture = 0xF1234567u;
#endif

struct Method {
    void* code; // Non-null sentinel for the existing x64 method lookup. Never called.
    Class* owner;
    const char* name;
    Class* value;
    void* storage;
    bool setter;
    Object* self;
};
#define PROPERTY(owner, name, type, data, self) \
    {&cam,&owner,"get_" #name,&type,&data,false,&self}, {&cam,&owner,"set_" #name,&type,&data,true,&self}
static Method methods[] = {
    {&cam,&camera,"get_main",&camera,&cam,false,nullptr},
    {&cam,&component,"get_transform",&transform,&tr,false,&cam},
    PROPERTY(camera,fieldOfView,single,fov,cam),
    PROPERTY(camera,orthographic,boolean,ortho,cam),
    PROPERTY(camera,cullingMask,integer,mask,cam),
    PROPERTY(camera,projectionMatrix,matrix,projection,cam),
    PROPERTY(camera,targetTexture,renderTexture,target,cam),
    PROPERTY(transform,position,vector3,position,tr),
    PROPERTY(transform,rotation,quaternion,rotation,tr),
    {&cam,&texture,"GetNativeTexturePtr",&pointer,&nativeTexture,false,&rt}
};
static int fault, invokes, handles;
API void __cdecl fixture_fault(int f) { fault = f; }
API int __cdecl fixture_invokes() { return invokes; }
API int __cdecl fixture_handles() { return handles; }
API Array* __cdecl fixture_array() { return &cameras; }
API void* __cdecl il2cpp_domain_get() { return &camera; }
API void** __cdecl il2cpp_domain_get_assemblies(void*, size_t* count) {
    static void* assembly = &camera;
    *count = 1; return &assembly;
}
API void* __cdecl il2cpp_assembly_get_image(void* a) { return a; }
API Class* __cdecl il2cpp_class_from_name(void*, const char* ns, const char* name) {
    for (auto c : classes) if (!strcmp(c->ns, ns) && !strcmp(c->name, name)) return c;
    return nullptr;
}
API const char* __cdecl il2cpp_class_get_name(Class* c) { return c->name; }
API const char* __cdecl il2cpp_class_get_namespace(Class* c) { return c->ns; }
API Class* __cdecl il2cpp_class_get_parent(Class* c) { return c->parent; }
API Class* __cdecl il2cpp_class_from_type(Class* c) { return c; }
API bool __cdecl il2cpp_class_is_valuetype(Class* c) { return c->bytes != 0; }
API bool __cdecl il2cpp_class_is_assignable_from(Class* c, Class* actual) {
    for (; actual; actual = actual->parent) if (actual == c) return true;
    return false;
}
API int32_t __cdecl il2cpp_class_value_size(Class* c, uint32_t*) { return fault == 1 ? 3 : c->bytes; }
API void __cdecl il2cpp_runtime_class_init(Class*) {}
API Method* __cdecl il2cpp_class_get_methods(Class* c, void** it) {
    auto p = *it ? static_cast<Method*>(*it) : methods;
    for (; p != methods + sizeof(methods)/sizeof(Method); ++p) {
        if (p->owner == c) { *it = p + 1; return p; }
    }
    return nullptr;
}
API const char* __cdecl il2cpp_method_get_name(Method* m) { return m->name; }
API bool __cdecl il2cpp_method_is_generic(Method*) { return false; }
API uint32_t __cdecl il2cpp_method_get_flags(Method* m, uint32_t*) { return (!m->self || fault == 2) ? 16 : 0; }
API uint32_t __cdecl il2cpp_method_get_param_count(Method* m) { return m->setter ? 1 : 0; }
API Class* __cdecl il2cpp_method_get_param(Method* m, uint32_t) { return fault == 3 ? &integer : m->value; }
API Class* __cdecl il2cpp_method_get_return_type(Method* m) { return m->setter ? &nothing : m->value; }
API int __cdecl il2cpp_type_get_type(Class* c) {
    if (c == &nothing) return 1;
    if (fault == 8) return 15; // a pointer instead of a by-value parameter
    if (c == &boolean) return 2;
    if (c == &integer) return 8;
    if (c == &single) return 12;
    if (c == &pointer) return 24;
    return c->bytes ? 17 : 18;
}
API bool __cdecl il2cpp_type_is_byref(Class* c) { return fault == 4 && c != &nothing; }
API Class* __cdecl il2cpp_object_get_class(Object* o) { return o->type; }
API void* __cdecl il2cpp_object_unbox(Box* b) { return b->data; }
API uint32_t __cdecl il2cpp_array_length(Array* a) { return uint32_t(a->length); }
API uintptr_t __cdecl il2cpp_gchandle_new(Object*, bool) { static uintptr_t id; ++handles; return ++id; }
API void __cdecl il2cpp_gchandle_free(uintptr_t) { --handles; }
API void __cdecl il2cpp_format_exception(void*, char* b, int n) { strcpy_s(b,n,"synthetic failure"); }
API void* __cdecl il2cpp_runtime_invoke(Method* m, Object* self, void** args, void** exception) {
    ++invokes;
    *exception = nullptr;
    if (fault == 5 || self != m->self || (m->setter && !args)) { *exception = &cam; return nullptr; }
    if (m->value == &renderTexture) {
        if (!m->setter) return target;
        if (*args && *args != &rt) *exception = &cam;
        else target = static_cast<Object*>(*args);
        return nullptr;
    }
    if (!m->value->bytes) return m->storage;
    if (m->setter) { memcpy(m->storage,*args,m->value->bytes); return nullptr; }
    box.type = fault == 6 ? &integer : m->value;
    memcpy(box.data,m->storage,m->value->bytes);
    return fault == 7 ? nullptr : &box;
}

#ifndef _WIN64
// These stand in for the six generated methods, including the final metadata
// argument. The test installs the production Win32 adapter on this DLL alone.
static volatile int engineEvents;
static Object coroutine{nullptr,nullptr,nullptr};
static void* entry[6];
#define TARGET __declspec(noinline) void __cdecl
static TARGET Move(void* it, intptr_t output, const void* m) {
    if (it && output && m == &entry[0]) *reinterpret_cast<uint8_t*>(output) = 1;
}
static TARGET Canvas(const void* m) { if (m == &entry[1]) engineEvents |= 1; }
static TARGET Force(const void* m) { if (m == &entry[2]) { engineEvents |= 2; Canvas(&entry[1]); } }
static TARGET Cull(void* c, const void* m) { if (m == &entry[3] && c == &cam) engineEvents |= 4; }
static TARGET Render(void* c, const void* m) { if (m == &entry[4] && c == &cam) engineEvents |= 8; }
static TARGET Quit(const void* m) { if (m == &entry[5]) engineEvents |= 16; }
API void* __cdecl fixture_methods(void** out) {
    entry[0] = (void*)Move; entry[1] = (void*)Canvas; entry[2] = (void*)Force;
    entry[3] = (void*)Cull; entry[4] = (void*)Render; entry[5] = (void*)Quit;
    for (int i = 0; i != 6; ++i) out[i] = &entry[i];
    return &coroutine;
}
API int __cdecl fixture_step(int quit) {
    uint8_t alive[2] = { 0, 0xAA };
    if (quit) Quit(&entry[5]);
    else {
        Move(&cam, (intptr_t)alive, &entry[0]);
        if (!alive[0]) return -1;
        alive[0] = 0;
        Move(&coroutine, (intptr_t)alive, &entry[0]);
        if (alive[1] != 0xAA) return -2;
        Canvas(&entry[1]);
        Force(&entry[2]);
        Cull(&cam, &entry[3]);
        Render(&cam, &entry[4]);
    }
    return engineEvents;
}
#endif

// The fixture dispatches synchronously on the calling thread. Clearing the two
// callbacks is sufficient here only because there are no worker threads.
static Moment endFrame;
static OfCamera onCamera;
API void __cdecl fixture_register(Moment end, OfCamera on) { endFrame = end; onCamera = on; }
API int __cdecl fixture_frame() {
    if (!endFrame || !onCamera) return 0;
    onCamera(&cam,0); onCamera(&cam,1); endFrame();
    return 1;
}
