#pragma once
#include "spacewarp.h"
#include "depth_d3d11.h"

namespace depth {
struct FlowImage {
    ComPtr<ID3D11RenderTargetView> write;
    ComPtr<ID3D11ShaderResourceView> read;
    bool Create(ID3D11Device* device, int w, int h) {
        CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_R32G32B32A32_FLOAT, w, h, 1, 1,
            D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE);
        ComPtr<ID3D11Texture2D> texture;
        return SUCCEEDED(device->CreateTexture2D(&d, nullptr, &texture)) &&
            SUCCEEDED(device->CreateRenderTargetView(texture.Get(), nullptr, &write)) &&
            SUCCEEDED(device->CreateShaderResourceView(texture.Get(), nullptr, &read));
    }
};

struct SceneFlow {
    ComPtr<ID3D11PixelShader> pack, depth, flow;
    ComPtr<ID3D11Buffer> params;
    FlowImage current[2], prior[2];

    bool Init(ID3D11Device* device, int w, int h) {
        auto compile = [&](const char* entry, ComPtr<ID3D11PixelShader>& target) {
            ComPtr<ID3DBlob> code;
            return SUCCEEDED(D3DCompile(flowShader, sizeof(flowShader)-1, nullptr, nullptr, nullptr,
                entry, "ps_4_0", 0, 0, &code, nullptr)) &&
                SUCCEEDED(device->CreatePixelShader(code->GetBufferPointer(), code->GetBufferSize(), nullptr, &target));
        };
        if (!compile("packEye", pack) || !compile("warpDepth", depth) || !compile("flow", flow)) return false;
        for (int i = 0; i < 2; ++i)
            if (!current[i].Create(device, w, h) || !prior[i].Create(device, w, h)) return false;
        CD3D11_BUFFER_DESC desc(sizeof(FlowParams), D3D11_BIND_CONSTANT_BUFFER);
        return SUCCEEDED(device->CreateBuffer(&desc, nullptr, &params));
    }

    bool Ready() const { return params != nullptr; }
    void Commit() { for (int i = 0; i < 2; ++i) std::swap(current[i], prior[i]); }

    bool Draw(ID3D11Device* dev, ID3D11DeviceContext* ctx, Adapter& adapter, ID3D11VertexShader* vs,
              ID3D11RasterizerState* rs, const Capture& frame, ID3D11Texture2D* color, int i,
              const SpaceWarp& warp, const Motion& motion, ID3D11RenderTargetView* mv, ID3D11DepthStencilView* z) {
        const Eye& e = frame.eyes[i];
        FlowParams constants = Constants(e, i, warp, motion);
        ID3D11ShaderResourceView* input[2] = {current[i].read.Get(), prior[i].read.Get()};
        ComPtr<ID3D11ShaderResourceView> rgb, raw;
        ID3D11PixelShader* pass = mv ? flow.Get() : depth.Get();
        if (!mv && !z) {
            D3D11_TEXTURE2D_DESC d{};
            color->GetDesc(&d);
            DXGI_FORMAT format = d.Format;
            if (format == DXGI_FORMAT_R8G8B8A8_TYPELESS) format = DXGI_FORMAT_R8G8B8A8_UNORM;
            if (format == DXGI_FORMAT_B8G8R8A8_TYPELESS) format = DXGI_FORMAT_B8G8R8A8_UNORM;
            if (format == DXGI_FORMAT_R16G16B16A16_TYPELESS) format = DXGI_FORMAT_R16G16B16A16_FLOAT;
            CD3D11_SHADER_RESOURCE_VIEW_DESC sd(D3D11_SRV_DIMENSION_TEXTURE2D, format, 0, 1);
            if (FAILED(dev->CreateShaderResourceView(color, &sd, &rgb)) ||
                !adapter.Read(dev, ctx, e, frame.source[i].Get(), raw)) return false;
            input[0] = rgb.Get(); input[1] = raw.Get();
            mv = current[i].write.Get(); pass = pack.Get();
        }
        D3D11_VIEWPORT vp{0,0,constants.w,constants.h,0,1};
        ctx->RSSetState(rs); ctx->RSSetViewports(1,&vp);
        ctx->OMSetRenderTargets(mv ? 1 : 0, mv ? &mv : nullptr, z);
        ctx->OMSetBlendState(nullptr, nullptr, ~0u);
        ctx->OMSetDepthStencilState(z ? adapter.always.Get() : nullptr, 0);
        ctx->IASetInputLayout(nullptr); ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs, nullptr, 0);
        ctx->UpdateSubresource(params.Get(), 0, nullptr, &constants, 0, 0);
        ctx->PSSetConstantBuffers(0, 1, params.GetAddressOf());
        ctx->PSSetShader(pass, nullptr, 0);
        ctx->PSSetShaderResources(0, 2, input);
        ctx->Draw(3,0);
        ID3D11ShaderResourceView* empty[2]{};
        ctx->PSSetShaderResources(0,2,empty);
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
        ctx->OMSetDepthStencilState(nullptr,0);
        return SUCCEEDED(dev->GetDeviceRemovedReason());
    }
};

struct WarpSubmission : StereoWarp<SceneFlow, Chain, ImageChain<true>> {
    template<class Result, class Retire>
    bool Submit(Result& xr, XrSession session, ID3D11Device* dev, ID3D11DeviceContext* ctx, Adapter& adapter,
                ID3D11VertexShader* vs, ID3D11RasterizerState* rs, const Capture& frame, ID3D11Texture2D* const (&colors)[2],
                const Submission& depth, const SpaceWarp& warp, Motion& motion, const uni2vr::Ticket& ticket,
                XrCompositionLayerProjectionView (&views)[2], XrCompositionLayerDepthInfoKHR (&info)[2],
                XrCompositionLayerSpaceWarpInfoFB (&out)[2], Retire retire) {
        auto draw = [&](int i, ID3D11RenderTargetView* mv, ID3D11DepthStencilView* z) {
            return gpu.Draw(dev,ctx,adapter,vs,rs,frame,colors[i],i,warp,motion,mv,z);
        };
        return SubmitPair(xr,session,dev,frame.eyes,depth,warp,motion,ticket,views,info,out,draw,retire);
    }
};
} // namespace depth
