#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstddef>
#ifdef _WIN32
#define EXPORT extern "C" __declspec(dllexport)
#else
#define EXPORT extern "C"
#endif
// Attenuate only. Five milliseconds of ramp at either end of a take.
EXPORT int master(const float* in, int16_t* out, size_t n) {
    if (!in || !out || n < 3) return 1;
    float peak = 0;
    for (size_t i=0; i<n; ++i) {
        if (!std::isfinite(in[i])) return 2;
        peak = std::max(peak, std::abs(in[i]));
    }
    if (peak < 1e-7f) return 3;
    const double gain = 32767.0 * std::min(1.0f, 0.89f / peak);
    const size_t ramp = std::min<size_t>(240, n/2);
    for (size_t i=0; i<n; ++i) {
        auto edge = std::min({i,n-1-i,ramp});
        out[i] = static_cast<int16_t>(std::lround(in[i] * gain * edge / ramp));
    }
    return 0;
}
