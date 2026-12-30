#pragma once
#include "depth.h"
#include <vector>
#include <type_traits>
#include <wrl/client.h>
#include <d3d11.h>
#include <d3dcompiler.h>
#include "depth_submission.h"

namespace depth {

struct Format { DXGI_FORMAT family, sample; };
inline Format SourceFormat(const D3D11_TEXTURE2D_DESC& d, const Eye& e) {
    if (d.Width != UINT(e.width) || d.Height != UINT(e.height) || d.ArraySize != 1 ||
        d.MipLevels != 1 || d.SampleDesc.Count != 1 || !(d.BindFlags & D3D11_BIND_DEPTH_STENCIL)) return {};
    switch (d.Format) {
    case DXGI_FORMAT_D16_UNORM: case DXGI_FORMAT_R16_TYPELESS:
        return {DXGI_FORMAT_R16_TYPELESS, DXGI_FORMAT_R16_UNORM};
    case DXGI_FORMAT_D24_UNORM_S8_UINT: case DXGI_FORMAT_R24G8_TYPELESS:
        return {DXGI_FORMAT_R24G8_TYPELESS, DXGI_FORMAT_R24_UNORM_X8_TYPELESS};
    case DXGI_FORMAT_D32_FLOAT: case DXGI_FORMAT_R32_TYPELESS:
        return {DXGI_FORMAT_R32_TYPELESS, DXGI_FORMAT_R32_FLOAT};
    case DXGI_FORMAT_D32_FLOAT_S8X24_UINT: case DXGI_FORMAT_R32G8X24_TYPELESS:
        return {DXGI_FORMAT_R32G8X24_TYPELESS, DXGI_FORMAT_R32_FLOAT_X8X24_TYPELESS};
    default: return {};
    }
}

struct Capture {
    Eye eyes[2]{};
    ComPtr<ID3D11Texture2D> source[2];
    void Set(const uni2vr::Ticket& t, const Eye& e) {
        if (e.eye < 0 || e.eye > 1 || !Eligible(t) || !Fits(t, e, e.eye, e.color)) return;
        ComPtr<ID3D11Texture2D> texture;
        if (FAILED(reinterpret_cast<IUnknown*>(e.resource)->QueryInterface(IID_PPV_ARGS(&texture)))) return;
        eyes[e.eye] = e;
        source[e.eye] = texture;
    }
};

template<bool MotionTarget>
struct Views11 {
    using Device = ID3D11Device;
    using Image = XrSwapchainImageD3D11KHR;
    static constexpr auto type = XR_TYPE_SWAPCHAIN_IMAGE_D3D11_KHR;
    static constexpr bool color = MotionTarget;
    using View = std::conditional_t<MotionTarget, ID3D11RenderTargetView, ID3D11DepthStencilView>;
    static HRESULT Bind(Device* dev, const Image& image, DXGI_FORMAT format, ComPtr<View>& view, int, int) {
        if constexpr (MotionTarget) {
            CD3D11_RENDER_TARGET_VIEW_DESC desc(D3D11_RTV_DIMENSION_TEXTURE2D, format);
            return dev->CreateRenderTargetView(image.texture, &desc, &view);
        } else {
            CD3D11_DEPTH_STENCIL_VIEW_DESC desc(D3D11_DSV_DIMENSION_TEXTURE2D, format);
            return dev->CreateDepthStencilView(image.texture, &desc, &view);
        }
    }
};

template<bool MotionTarget>
using ImageChain = XrChain<Views11<MotionTarget>>;

using Chain = ImageChain<false>;

struct Adapter {
    ComPtr<ID3D11PixelShader> ps;
    ComPtr<ID3D11DepthStencilState> always;
    ComPtr<ID3D11Texture2D> copy;

    template<class Result>
    bool Init(Result& xr, ID3D11Device* device) {
        CD3D11_DEPTH_STENCIL_DESC ds(D3D11_DEFAULT);
        ds.DepthEnable = TRUE; ds.DepthWriteMask = D3D11_DEPTH_WRITE_MASK_ALL; ds.DepthFunc = D3D11_COMPARISON_ALWAYS;
        ComPtr<ID3DBlob> code;
        HRESULT hr = D3DCompile(shader, sizeof(shader)-1, nullptr, nullptr, nullptr, "main", "ps_4_0", 0, 0, &code, nullptr);
        if (SUCCEEDED(hr)) hr = device->CreatePixelShader(code->GetBufferPointer(), code->GetBufferSize(), nullptr, &ps);
        if (SUCCEEDED(hr)) hr = device->CreateDepthStencilState(&ds, &always);
        return SUCCEEDED(hr) || xr.Issue("depth shader", hr);
    }

    bool Read(ID3D11Device* device, ID3D11DeviceContext* ctx, const Eye& e, ID3D11Texture2D* src,
              ComPtr<ID3D11ShaderResourceView>& view) {
        D3D11_TEXTURE2D_DESC d{};
        src->GetDesc(&d);
        Format fmt = SourceFormat(d, e);
        if (!fmt.family) return false;
        // Many Unity depth attachments are DSV-only. A whole-resource copy
        // to the same typeless family preserves raw depth, including reversed Z.
        if (d.Format != fmt.family || !(d.BindFlags & D3D11_BIND_SHADER_RESOURCE)) {
            D3D11_TEXTURE2D_DESC old{};
            if (copy) copy->GetDesc(&old);
            if (old.Width != d.Width || old.Height != d.Height || old.Format != fmt.family) {
                CD3D11_TEXTURE2D_DESC tmp(fmt.family, d.Width, d.Height, 1, 1, D3D11_BIND_SHADER_RESOURCE);
                if (FAILED(device->CreateTexture2D(&tmp, nullptr, copy.ReleaseAndGetAddressOf()))) return false;
            }
            ctx->CopyResource(copy.Get(), src);
            src = copy.Get();
        }
        CD3D11_SHADER_RESOURCE_VIEW_DESC sd(D3D11_SRV_DIMENSION_TEXTURE2D, fmt.sample, 0, 1);
        return SUCCEEDED(device->CreateShaderResourceView(src, &sd, &view));
    }

    bool Draw(ID3D11Device* device, ID3D11DeviceContext* ctx, ID3D11VertexShader* vs,
              ID3D11RasterizerState* rs, const Eye& e, ID3D11Texture2D* src, ID3D11DepthStencilView* dst) {
        ComPtr<ID3D11ShaderResourceView> view;
        if (!rs || !vs || !Read(device, ctx, e, src, view)) return false;
        D3D11_VIEWPORT vp{0, 0, float(e.width), float(e.height), 0, 1};
        ctx->OMSetRenderTargets(0, nullptr, dst);
        ctx->OMSetDepthStencilState(always.Get(), 0);
        ctx->RSSetState(rs); ctx->RSSetViewports(1, &vp);
        ctx->IASetInputLayout(nullptr); ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs, nullptr, 0); ctx->PSSetShader(ps.Get(), nullptr, 0);
        ctx->PSSetShaderResources(0, 1, view.GetAddressOf());
        ctx->Draw(3, 0);
        ID3D11ShaderResourceView* empty = nullptr;
        ctx->PSSetShaderResources(0, 1, &empty);
        ctx->OMSetRenderTargets(0, nullptr, nullptr);
        ctx->OMSetDepthStencilState(nullptr, 0);
        return SUCCEEDED(device->GetDeviceRemovedReason());
    }

    bool Supports(ID3D11Device* device, const Capture& frame, ID3D11Texture2D* left, ID3D11Texture2D* right) const {
        if (!frame.source[0] || !frame.source[1] ||
            frame.source[0] == frame.source[1] || !left || !right) return false;
        ID3D11Texture2D* color[2] = {left, right};
        for (int i = 0; i < 2; ++i) {
            const auto& e = frame.eyes[i];
            ComPtr<ID3D11Device> a, b;
            frame.source[i]->GetDevice(&a); color[i]->GetDevice(&b);
            D3D11_TEXTURE2D_DESC d{}, c{};
            frame.source[i]->GetDesc(&d); color[i]->GetDesc(&c);
            if (a.Get() != device || b.Get() != device || !SourceFormat(d, e).family ||
                d.Width != c.Width || d.Height != c.Height || c.SampleDesc.Count != 1 || c.ArraySize != 1) return false;
        }
        return true;
    }
};

using Submission = StereoSubmission<Chain>;
} // namespace depth
