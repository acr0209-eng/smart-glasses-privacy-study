#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfreadwrite.h>
#include <mferror.h>
#include <algorithm>
#include <new>

// One export at a time, on Unity's main thread. Input is bottom-up RGBA.
namespace {
constexpr int W = 1280, H = 720, FPS = 30;
IMFSinkWriter* writer = nullptr;
DWORD streamId = 0;
int frame = 0;
bool started = false;
template<class T> void release(T*& p) { if (p) { p->Release(); p = nullptr; } }

HRESULT mediaType(IMFMediaType** result, bool compressed) {
    IMFMediaType* type = nullptr;
    HRESULT hr = MFCreateMediaType(&type);
    if (SUCCEEDED(hr)) hr = type->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video);
    if (SUCCEEDED(hr)) hr = type->SetGUID(MF_MT_SUBTYPE, compressed ? MFVideoFormat_H264 : MFVideoFormat_NV12);
    if (SUCCEEDED(hr)) hr = type->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive);
    if (SUCCEEDED(hr)) hr = MFSetAttributeSize(type, MF_MT_FRAME_SIZE, W, H);
    if (SUCCEEDED(hr)) hr = MFSetAttributeRatio(type, MF_MT_FRAME_RATE, FPS, 1);
    if (SUCCEEDED(hr)) hr = MFSetAttributeRatio(type, MF_MT_PIXEL_ASPECT_RATIO, 1, 1);
    if (SUCCEEDED(hr) && compressed) hr = type->SetUINT32(MF_MT_AVG_BITRATE, 2500000);
    if (FAILED(hr)) release(type);
    *result = type;
    return hr;
}

void nv12(const BYTE* src, BYTE* dst) {
    BYTE* chroma = dst + W*H;
    for (int y = 0; y < H; y += 2) {
        for (int x = 0; x < W; x += 2) {
            int rs=0, gs=0, bs=0;
            for (int dy=0; dy<2; ++dy) for (int dx=0; dx<2; ++dx) {
                const BYTE* p = src + ((H-1-y-dy)*W + x+dx)*4;
                int r=p[0], g=p[1], b=p[2];
                dst[(y+dy)*W + x+dx] = 16 + ((66*r + 129*g + 25*b + 128)>>8);
                rs+=r; gs+=g; bs+=b;
            }
            chroma[(y/2)*W+x] = 128 + ((-38*rs-74*gs+112*bs+512)>>10);
            chroma[(y/2)*W+x+1] = 128 + ((112*rs-94*gs-18*bs+512)>>10);
        }
    }
}
}

extern "C" __declspec(dllexport) HRESULT close_movie(int finalize) {
    HRESULT hr = (writer && finalize) ? writer->Finalize() : S_OK;
    release(writer);
    if (started) { MFShutdown(); started = false; }
    return hr;
}

extern "C" __declspec(dllexport) HRESULT open_movie(const wchar_t* path) {
    if (writer) return MF_E_INVALIDREQUEST;
    HRESULT hr = MFStartup(MF_VERSION);
    if (FAILED(hr)) return hr;
    started = true;
    IMFAttributes* attr = nullptr;
    IMFMediaType *out = nullptr, *in = nullptr;
    hr = MFCreateAttributes(&attr, 1);
    if (SUCCEEDED(hr)) hr = attr->SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING, TRUE);
    if (SUCCEEDED(hr)) hr = MFCreateSinkWriterFromURL(path, nullptr, attr, &writer);
    if (SUCCEEDED(hr)) hr = mediaType(&out, true);
    if (SUCCEEDED(hr)) hr = mediaType(&in, false);
    if (SUCCEEDED(hr)) hr = writer->AddStream(out, &streamId);
    if (SUCCEEDED(hr)) hr = writer->SetInputMediaType(streamId, in, nullptr);
    if (SUCCEEDED(hr)) hr = writer->BeginWriting();
    release(in); release(out); release(attr);
    if (FAILED(hr)) close_movie(0);
    frame = 0;
    return hr;
}

extern "C" __declspec(dllexport) HRESULT write_frame(const BYTE* pixels) {
    if (!writer || !pixels) return E_POINTER;
    IMFMediaBuffer* buffer = nullptr;
    IMFSample* sample = nullptr;
    const DWORD size = W*H*3/2;
    HRESULT hr = MFCreateMemoryBuffer(size, &buffer);
    BYTE* bytes = nullptr;
    if (SUCCEEDED(hr)) hr = buffer->Lock(&bytes, nullptr, nullptr);
    if (SUCCEEDED(hr)) { nv12(pixels, bytes); hr = buffer->Unlock(); }
    if (SUCCEEDED(hr)) hr = buffer->SetCurrentLength(size);
    if (SUCCEEDED(hr)) hr = MFCreateSample(&sample);
    if (SUCCEEDED(hr)) hr = sample->AddBuffer(buffer);
    auto time = [](int n) { return n * 10000000LL / FPS; };
    if (SUCCEEDED(hr)) hr = sample->SetSampleTime(time(frame));
    if (SUCCEEDED(hr)) hr = sample->SetSampleDuration(time(frame+1)-time(frame));
    if (SUCCEEDED(hr)) hr = writer->WriteSample(streamId, sample);
    if (SUCCEEDED(hr)) ++frame;
    release(sample); release(buffer);
    return hr;
}
