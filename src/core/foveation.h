#pragma once
#include <cmath>
#include <cstdint>
#include <vector>
#include "lifecycle.h"

namespace foveation {
using uni2vr::Gaze;
using uni2vr::Visibility;
constexpr int64_t MaxAge = 50000000; // ns on the predicted display clock

struct Frustum {
    float left, right, up, down; // tangents
    bool Valid() const {
        return left > -100 && right < 100 && down > -100 && up < 100 &&
            right - left > .2f && up - down > .2f;
    }
    bool operator==(const Frustum& f) const {
        return left == f.left && right == f.right && up == f.up && down == f.down;
    }
};
inline Frustum Tangents(uni2vr::Fov f) {
    return {std::tan(f.left), std::tan(f.right), std::tan(f.up), std::tan(f.down)};
}
struct Rotation {
    float x, y, z, w;
    bool Valid() const { return std::fabs(x*x + y*y + z*z + w*w - 1) < .001f; }
};

// The tracker gives one direction with no fixation distance. Rotate it into each
// predicted view (including cant), without inventing a depth or translating it.
inline void Project(uni2vr::EyeExtras& e, const uni2vr::View& eye, Rotation gaze, int64_t sample) {
    const auto& pose = eye.pose;
    Rotation view{pose.qx, pose.qy, pose.qz, pose.qw};
    const Frustum f = Tangents(eye.fov);
    e.valid &= ~Gaze;
    if (!f.Valid() || !view.Valid() || !gaze.Valid()) return;
    const auto& a = view;
    const auto& b = gaze;
    Rotation q{a.w*b.x - a.x*b.w - a.y*b.z + a.z*b.y,
               a.w*b.y - a.y*b.w - a.z*b.x + a.x*b.z,
               a.w*b.z - a.z*b.w - a.x*b.y + a.y*b.x,
               a.w*b.w + a.x*b.x + a.y*b.y + a.z*b.z};
    float forward = 1 - 2*(q.x*q.x + q.y*q.y);
    if (forward <= .001f) return;
    float x = -2*(q.x*q.z + q.w*q.y) / forward, y = 2*(q.w*q.x - q.y*q.z) / forward;
    if (x < f.left || x > f.right || y < f.down || y > f.up) return;
    e.u = (x - f.left) / (f.right - f.left);
    e.v = (y - f.down) / (f.up - f.down);
    e.sampleTime = sample;
    e.maxAge = MaxAge;
    e.valid |= Gaze;
}

struct Point { float x, y; };
inline float Cross(Point a, Point b, Point p) {
    return (b.x-a.x)*(p.y-a.y) - (b.y-a.y)*(p.x-a.x);
}
struct Mask {
    std::vector<Point> vertices;
    std::vector<uint32_t> indices;
    uint64_t revision = 0;
    bool Valid() const {
        if (vertices.size() < 3 || indices.empty() || indices.size() % 3) return false;
        for (Point p : vertices) if (!(std::fabs(p.x) < 100 && std::fabs(p.y) < 100)) return false;
        for (uint32_t i : indices) if (i >= vertices.size()) return false;
        for (size_t i = 0; i < indices.size(); i += 3)
            if (Cross(vertices[indices[i]], vertices[indices[i+1]], vertices[indices[i+2]]) <= 0) return false;
        return true;
    }
};

// Owned by one graphics device and eye. The mask and rectangular overscan
// change much less often than gaze. A new gaze tile only updates rate bytes.
struct RateMap {
    int w = 0, h = 0, gx = -1, gy = -1, tile = 16;
    Frustum real{}, drawn{};
    uint64_t revision = 0;
    std::vector<uint8_t> hidden, rates;

    // Each hidden triangle is CCW on the z=-1 plane. Test its three half
    // planes against the whole tile plus a guard pixel for temporal jitter.
    bool Rasterize(const Mask& mesh, int cols, int rows) {
        const float dx = (drawn.right-drawn.left)/w, dy = (drawn.up-drawn.down)/h;
        // Bound work even for a malformed mesh with many overlapping faces.
        int budget = 16*cols*rows + 65536;
        auto bound = [](float p, int limit) { return p <= 0 ? 0 : p >= limit ? limit : (int)p; };
        for (size_t i = 0; i < mesh.indices.size(); i += 3) {
            Point p[3];
            int x0 = cols, y0 = rows, x1 = 0, y1 = 0;
            for (int j = 0; j < 3; ++j) {
                p[j] = mesh.vertices[mesh.indices[i+j]];
                int x = bound((p[j].x-drawn.left)/(tile*dx), cols-1);
                int y = bound((p[j].y-drawn.down)/(tile*dy), rows-1);
                if (x < x0) x0 = x;
                if (x > x1) x1 = x;
                if (y < y0) y0 = y;
                if (y > y1) y1 = y;
            }
            budget -= (x1-x0+1)*(y1-y0+1);
            if (budget < 0) return false;
            for (int y = y0; y <= y1; ++y) for (int x = x0; x <= x1; ++x) {
                Point center{drawn.left + (tile*x+tile/2)*dx, drawn.down + (tile*y+tile/2)*dy};
                bool inside = true;
                for (int j = 0; j < 3; ++j) {
                    Point a = p[j], b = p[(j+1)%3];
                    float margin = (tile/2+1)*(std::fabs(b.x-a.x)*dy + std::fabs(b.y-a.y)*dx);
                    if (Cross(a,b,center) <= margin) { inside = false; break; }
                }
                if (inside) hidden[y*cols+x] = 1;
            }
        }
        return true;
    }

    // Returns true only when the graphics adapter needs to upload.
    bool Update(const uni2vr::Ticket& ticket, uint32_t index, const Mask& mesh, bool mirror, int width, int height, int tileSize = 16) {
        const auto& view = ticket.prediction.eye[index];
        const auto& eye = ticket.extras[index]; // already intersected and validated by the coordinator
        const Frustum visible = Tangents(view.realFov), projection = Tangents(view.fov);
        const bool gaze = (eye.valid & Gaze) != 0;
        const int xTile = gaze ? (int)(eye.u*(width-1))/tileSize : -1;
        const int yTile = gaze ? (int)(eye.v*(height-1))/tileSize : -1;
        const uint64_t mask = !mirror && (eye.valid & Visibility) &&
            eye.visibility.resource == mesh.revision ? eye.visibility.resource : 0;
        bool rebuild = tile != tileSize || w != width || h != height || !(real == visible) || !(drawn == projection) || mask != revision;
        if (!rebuild && gx == xTile && gy == yTile) return false;
        tile = tileSize; w = width; h = height; real = visible; drawn = projection;
        gx = xTile; gy = yTile; revision = mask;
        const int cols = (w+tile-1)/tile, rows = (h+tile-1)/tile;
        if (rebuild) {
            hidden.assign(cols*rows, 0);
            rates.resize(cols*rows);
            if (mask && !Rasterize(mesh, cols, rows)) hidden.assign(cols*rows, 0);
        }
        float cx = gaze ? drawn.left + eye.u*(drawn.right-drawn.left) : 0;
        float cy = gaze ? drawn.down + eye.v*(drawn.up-drawn.down) : 0;
        // Unity's first row is the bottom. Keep the original fixed centre and
        // overscan rates on missing input. 4x4 is unsafe on visible surfaces.
        for (int y = 0; y < rows; ++y) for (int x = 0; x < cols; ++x) {
            float a = drawn.left + (drawn.right-drawn.left)*(tile*x+tile/2)/w;
            float b = drawn.down + (drawn.up-drawn.down)*(tile*y+tile/2)/h;
            bool outside = a < real.left-.04f || a > real.right+.04f || b > real.up+.04f || b < real.down-.04f;
            rates[y*cols+x] = outside || hidden[y*cols+x] ? 2 : (a-cx)*(a-cx)+(b-cy)*(b-cy) > .36f ? 1 : 0;
        }
        return true;
    }
};
} // namespace foveation
