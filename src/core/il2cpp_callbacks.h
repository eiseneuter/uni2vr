#pragma once
#include <stdint.h>

// Reverse P/Invoke into Host. These are separate from Unity's generated methods.
using Moment = void (__cdecl*)();
using OfCamera = void (__cdecl*)(void* camera, int32_t render);
