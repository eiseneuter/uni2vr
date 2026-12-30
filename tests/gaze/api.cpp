// Only for the reflected Unity command-buffer fixture. test.cpp exercises the real map.
#define API extern "C" __declspec(dllexport)
static int requested;
API void guvr_scene_features12(int ready) { requested = ready; }
API int features() { return requested; }
API int guvr_scene_rates12(int token, int eye, int width, int height, int tile, unsigned palette,
                           unsigned char* data, int count, int refresh) {
    if (token != 300 || width != 321 || height != 257 || tile != 16 || palette != 0x050500 ||
        count != 21*17 || !data) return 0;
    if (!refresh) return 1;
    for (int i = 0; i < count; ++i) data[i] = eye ? 5 : 0;
    return 2;
}
