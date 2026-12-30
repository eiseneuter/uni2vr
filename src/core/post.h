// Post-process anti-aliasing (FXAA, SMAA 1x) and sharpening, done in GUVR's own D3D11 pass: works with every game and render path. Included by core.cpp.
#include "../../third_party/smaa/AreaTex.h"
#include "../../third_party/smaa/SearchTex.h"
static std::atomic<int> g_aa{0}; static std::atomic<float> g_sharp{0}, g_low{0}; static std::atomic<int> g_postState{0};   // 0 not compiled, 1 compiling, 2 ready, 3 failed
static HINSTANCE g_module;
static ComPtr<ID3D11PixelShader> p_copy, p_fxaa, p_sharp, p_edge, p_weight, p_blend; static ComPtr<ID3D11VertexShader> v_plain; static ComPtr<ID3D11SamplerState> s_point; static ComPtr<ID3D11Buffer> g_cb; static ComPtr<ID3D11ShaderResourceView> t_area, t_search;
struct Tmp { ComPtr<ID3D11Texture2D> t; ComPtr<ID3D11RenderTargetView> rtv, rtvS; ComPtr<ID3D11ShaderResourceView> srv, srvS; };   // S = sRGB view
static ComPtr<ID3D11PixelShader> p_down, p_shrink, p_crisp, p_taa, p_merge, p_panel, p_probe, p_icon, p_tone, p_mirror; static ComPtr<ID3D11VertexShader> v_icon; static ComPtr<ID3D11Buffer> g_cb2; static ComPtr<ID3D11BlendState> b_over;
struct Hist { Tmp t[2]; int at = 0, w = 0, h = 0; bool valid = false; float q[4], p[3]; }; static Hist g_hist[2];
static Tmp g_ui; static int g_uiW, g_uiH; static bool g_uiOk, g_uiMip; static float g_hole, g_holeX, g_holeY;   // the panel with its true transparency; half size of the middle part that is shown in the world (1 = panel height)
static Tmp g_tmp[4]; static int g_tmpW, g_tmpH;   // 0, 1 colour, 2 edges, 3 weights

static const char* kPost =
"cbuffer C:register(b0){float4 M;float4 K;} SamplerState LS:register(s0); SamplerState PS:register(s1); Texture2D t0:register(t0); Texture2D t1:register(t1); Texture2D t2:register(t2);\n"
"struct V{float4 p:SV_Position;float2 u:TEXCOORD0;};\n"
"V vs(uint i:SV_VertexID){V o;float2 q=float2((i<<1)&2,i&2);o.p=float4(q*float2(2,-2)+float2(-1,1),0,1);o.u=q;return o;}\n"
"float L(float3 c){return dot(c,float3(.299,.587,.114));}\n"
// FXAA, compact variant of Timothy Lottes' algorithm with an edge search
"float4 fxaa(V i):SV_Target{float2 r=M.xy,u=i.u;float4 cm=t0.SampleLevel(LS,u,0);float m=L(cm.rgb),n=L(t0.SampleLevel(LS,u,0,int2(0,-1)).rgb),s=L(t0.SampleLevel(LS,u,0,int2(0,1)).rgb),w=L(t0.SampleLevel(LS,u,0,int2(-1,0)).rgb),e=L(t0.SampleLevel(LS,u,0,int2(1,0)).rgb);\n"
" float hi=max(m,max(max(n,s),max(w,e))),lo=min(m,min(min(n,s),min(w,e))),d=hi-lo; if(d<max(.04,hi*.125))return cm;\n"
" float nw=L(t0.SampleLevel(LS,u,0,int2(-1,-1)).rgb),ne=L(t0.SampleLevel(LS,u,0,int2(1,-1)).rgb),sw=L(t0.SampleLevel(LS,u,0,int2(-1,1)).rgb),se=L(t0.SampleLevel(LS,u,0,int2(1,1)).rgb);\n"
" float eh=abs(nw+sw-2*w)+2*abs(n+s-2*m)+abs(ne+se-2*e),ev=abs(nw+ne-2*n)+2*abs(w+e-2*m)+abs(sw+se-2*s);bool h=eh>=ev;float a=h?n:w,b=h?s:e,ga=abs(a-m),gb=abs(b-m);float st=h?r.y:r.x,la;if(ga>=gb){st=-st;la=.5*(a+m);}else la=.5*(b+m);float g=.25*max(ga,gb);\n"
" float2 c=u;if(h)c.y+=st*.5;else c.x+=st*.5;float2 o=h?float2(r.x,0):float2(0,r.y),p0=c-o,p1=c+o;float e0=0,e1=0;bool d0=false,d1=false;static const float q[8]={1,1,1.5,2,2,2,4,8};\n"
" [loop]for(int k=0;k<8;k++){if(!d0){e0=L(t0.SampleLevel(LS,p0,0).rgb)-la;d0=abs(e0)>=g;if(!d0)p0-=o*q[k];}if(!d1){e1=L(t0.SampleLevel(LS,p1,0).rgb)-la;d1=abs(e1)>=g;if(!d1)p1+=o*q[k];}if(d0&&d1)break;}\n"
" float x0=h?u.x-p0.x:u.y-p0.y,x1=h?p1.x-u.x:p1.y-u.y;bool f=x0<x1;float ee=f?e0:e1;float off=((m-la<0)!=(ee<0))?.5-min(x0,x1)/(x0+x1):0;\n"
" float av=(2*(n+s+w+e)+nw+ne+sw+se)/12,sp=saturate(abs(av-m)/d);sp=smoothstep(0,1,sp);off=max(off,sp*sp*.75);if(h)u.y+=off*st;else u.x+=off*st;return float4(t0.SampleLevel(LS,u,0).rgb,cm.a);}\n"
// contrast adaptive sharpening (after AMD CAS) written as its amount, so it can go past CAS's limit: K.x = 0..1, 0.6 is the strongest CAS, 1 a good deal more
"float4 sharp(V i):SV_Target{float4 c=t0.SampleLevel(PS,i.u,0);float3 n=t0.SampleLevel(PS,i.u,0,int2(0,-1)).rgb,s=t0.SampleLevel(PS,i.u,0,int2(0,1)).rgb,w=t0.SampleLevel(PS,i.u,0,int2(-1,0)).rgb,e=t0.SampleLevel(PS,i.u,0,int2(1,0)).rgb;\n"
" float3 lo=min(c.rgb,min(min(n,s),min(w,e))),hi=max(c.rgb,max(max(n,s),max(w,e)));float3 a=sqrt(saturate(min(lo,1-hi)/max(hi,.0001)));float t=K.x/.6;float3 q=a*lerp(.03,.2,saturate(t)),g=4*q/(1-4*q)*max(1,t)*1.15;return float4(saturate(c.rgb+g*(c.rgb-(n+s+w+e)*.25)),c.a);}\n"
"float4 copy(V i):SV_Target{return t0.SampleLevel(LS,i.u,0);}\n"
// Contrast: where black lies, like r.Color.Min of the Unreal Engine. Below 0 dark tones sink into black, above 0 they are lifted; white stays.
"float4 tone(V i):SV_Target{float4 c=t0.SampleLevel(PS,i.u,0);return float4(saturate(M.x+c.rgb*(1-M.x)),c.a);}\n"
// Large picture -> headset picture: every pixel of the source counts, M.xy = size of one target pixel. Letting the headset shrink it would skip pixels, and edges would crawl again.
"float4 down(V i):SV_Target{float4 s=0;float a=0;[loop]for(int y=-2;y<3;y++)[loop]for(int x=-2;x<3;x++){float2 o=float2(x,y)*.42;float w=(1.1-abs(o.x))*(1.1-abs(o.y));s+=t0.SampleLevel(LS,i.u+o*M.xy,0)*w;a+=w;}return s/a;}\n"
// Panel -> headset: cubic filter as wide as the shrinking needs, so letters stay crisp and nothing is skipped. M.zw = size of the source at mip K.x, K.y = its pixels per target pixel (1 to 2).
"float cw(float x){x=abs(x);return x<1?1+x*x*(1.5*x-2.5):x<2?2+x*(-4+x*(2.5-.5*x)):0;}\n"
"float4 shrink(V i):SV_Target{float2 p=i.u*M.zw,c=floor(p)+.5;float4 s=0;float a=0;[loop]for(int y=-4;y<5;y++){float2 q;q.y=c.y+y;float v=cw((q.y-p.y)/K.y);[loop]for(int x=-4;x<5;x++){q.x=c.x+x;float w=v*cw((q.x-p.x)/K.y);s+=t0.SampleLevel(PS,q/M.zw,K.x)*w;a+=w;}}return saturate(s/a);}\n"
// The headset samples the panel once more, between its pixels, and that takes contrast from thin lines and letters. Given back beforehand, K.x = how much; colour and transparency alike, and never far beyond what stands next to it, so no halos.
"float4 rt(int2 p,int x,int y){return sqrt(saturate(t0.Load(int3(p+int2(x,y),0))));}\n"
"float4 crisp(V i):SV_Target{int2 p=int2(i.p.xy);float4 c=rt(p,0,0),n=rt(p,0,-1),s=rt(p,0,1),w=rt(p,-1,0),e=rt(p,1,0),lo=min(c,min(min(n,s),min(w,e))),hi=max(c,max(max(n,s),max(w,e))),q=.3*(hi-lo);c=saturate(clamp(c+K.x*(c-(n+s+w+e)*.25),lo-q,hi+q));return c*c;}\n"
// Temporal anti-aliasing per eye. The picture shifts by a fraction of a pixel every frame, the last pictures are turned to where the head looks now and mixed in. No depth needed: what moves otherwise is limited to the colours around it.
"cbuffer D:register(b1){float4 R0,R1,R2,F,A,C,X,Y;}\n"
"float3 yc(float3 c){return float3(dot(c,float3(.25,.5,.25)),dot(c,float3(.5,0,-.5)),dot(c,float3(-.25,.5,-.25)));} float3 rgb(float3 c){return float3(c.x+c.y-c.z,c.x+c.z,c.x-c.y-c.z);}\n"
"float3 cub(float2 u){float2 p=u*M.zw,c=floor(p-.5)+.5,f=p-c,w0=f*(-.5+f*(1-.5*f)),w1=1+f*f*(-2.5+1.5*f),w2=f*(.5+f*(2-1.5*f)),w3=f*f*(-.5+.5*f),w=w1+w2;float2 a=(c-1)*M.xy,b=(c+w2/w)*M.xy,d=(c+2)*M.xy;\n"
" float3 s=t1.SampleLevel(LS,float2(b.x,a.y),0).rgb*w.x*w0.y+t1.SampleLevel(LS,float2(a.x,b.y),0).rgb*w0.x*w.y+t1.SampleLevel(LS,b,0).rgb*w.x*w.y+t1.SampleLevel(LS,float2(d.x,b.y),0).rgb*w3.x*w.y+t1.SampleLevel(LS,float2(b.x,d.y),0).rgb*w.x*w3.y;return s/(w.x*w0.y+w0.x*w.y+w.x*w.y+w3.x*w.y+w.x*w3.y);}\n"
"float4 taa(V i):SV_Target{float3 c=t0.SampleLevel(PS,i.u,0).rgb;float3 d=float3(lerp(F.x,F.y,i.u.x),lerp(F.z,F.w,i.u.y),1),q=float3(dot(R0.xyz,d),dot(R1.xyz,d),dot(R2.xyz,d));if(A.y<.5||q.z<.05)return float4(c,1);\n"
" float2 u=float2((q.x/q.z-F.x)/(F.y-F.x),(q.y/q.z-F.z)/(F.w-F.z));if(any(u<0)||any(u>1))return float4(c,1);float3 y=yc(c),m=0,v=0;[unroll]for(int a=-1;a<2;a++)[unroll]for(int b=-1;b<2;b++){float3 n=yc(t0.SampleLevel(PS,i.u+float2(a,b)*M.xy,0).rgb);m+=n;v+=n*n;}m/=9;v=sqrt(abs(v/9-m*m));\n"
" float3 h=yc(cub(u)),o=h-m,k=abs(o/(v*A.z+.002));float z=max(k.x,max(k.y,k.z));if(z>1)h=m+o/z;return float4(rgb(lerp(h,y,A.x)),1);}\n"
// The panel is drawn twice, on black and on white. What differs is transparent: right for every way of blending, also glowing pictures and cameras that leave an opaque black ground.
"float3 lin(float3 c){return c<=0.04045?c/12.92:pow(abs(c+0.055)/1.055,2.4);}\n"
"float4 merge(V i):SV_Target{float4 b=t0.SampleLevel(LS,i.u,0);float a=b.a;if(K.y>.5){float3 w=t1.SampleLevel(LS,i.u,0).rgb;a=1-dot(saturate(w-b.rgb),.33334);a=a<.012?0:a;}if(K.z>.5){float4 g=t2.SampleLevel(LS,i.u,0);float q=saturate(max(g.a,max(g.r,max(g.g,g.b))));b.rgb=b.rgb*(a>0)*(1-q)+g.rgb;a=1-(1-a)*(1-q);}float3 c=K.x>.5?lin(saturate(b.rgb)):b.rgb;return float4(c*(a>0),a);}\n"
// the window on the desktop: the left eye, cut to the shape of the window, with the panel laid over it
"float4 mirror(V i):SV_Target{float3 e=t0.SampleLevel(LS,float2(i.u.x,.5+(i.u.y-.5)*M.x),0).rgb;if(K.x>.5)e=lin(saturate(e));float4 p=K.z>.5?t1.SampleLevel(LS,i.u,0):0;float3 c=saturate(e)*(1-p.a)+p.rgb;if(K.w>.5){float2 q=(i.u-.5)/M.yz+.5;if(all(q>0)&&all(q<1)){float4 m=t2.SampleLevel(LS,q,0);c=lerp(c,lin(m.rgb),m.a);}}if(K.y>.5)c=c<=.0031308?c*12.92:1.055*pow(abs(c),1/2.4)-.055;return float4(c,1);}\n"
"float4 panel(V i):SV_Target{float2 c=abs(i.u-.5-M.xy)*float2(K.w,1);if(max(c.x,c.y)<K.z)return 0;return t0.SampleLevel(LS,float2(i.u.x,1-i.u.y),0);}\n"
"float4 probe(V i):SV_Target{float m=0;float2 q=floor(i.p.xy);[loop]for(int y=0;y<8;y++)[loop]for(int x=0;x<8;x++){float2 o=((q+(float2(x,y)+.5)/8)/32-.5)*.5;m=max(m,t0.SampleLevel(LS,.5+o/float2(K.w,1),0).a);}return m;}\n"
"V vicon(uint i:SV_VertexID){V o;float2 q=float2((i==1||i==2||i==4)?1:-1,(i==2||i==4||i==5)?1:-1);o.p=C+X*q.x*A.x+Y*q.y*A.x;o.p.z=o.p.w*.5;o.u=.5+A.zw+q*A.x/float2(A.y,1);return o;}\n"
"float4 icon(V i):SV_Target{return t0.Sample(LS,i.u);}\n";
static const char* kSmaaHead =
"#define SMAA_CUSTOM_SL\n#define SMAA_RT_METRICS M\n#define SMAA_PRESET_ULTRA\n#define SMAA_AREATEX_SELECT(s) s.rg\n#define SMAA_SEARCHTEX_SELECT(s) s.r\n"
"cbuffer C:register(b0){float4 M;float4 K;} SamplerState LS:register(s0); SamplerState PS:register(s1); Texture2D t0:register(t0); Texture2D t1:register(t1); Texture2D t2:register(t2);\n"
"#define SMAATexture2D(t) Texture2D t\n#define SMAATexturePass2D(t) t\n#define SMAASampleLevelZero(t,c) t.SampleLevel(LS,c,0)\n#define SMAASampleLevelZeroPoint(t,c) t.SampleLevel(PS,c,0)\n#define SMAASampleLevelZeroOffset(t,c,o) t.SampleLevel(LS,c,0,o)\n"
"#define SMAASample(t,c) t.Sample(LS,c)\n#define SMAASamplePoint(t,c) t.Sample(PS,c)\n#define SMAASampleOffset(t,c,o) t.Sample(LS,c,o)\n#define SMAA_FLATTEN [flatten]\n#define SMAA_BRANCH [branch]\n#define SMAATexture2DMS2(t) Texture2DMS<float4,2> t\n#define SMAALoad(t,p,s) t.Load(p,s)\n";
static const char* kSmaaTail =
"\nstruct V{float4 p:SV_Position;float2 u:TEXCOORD0;};\n"
// SMAA's own detection compares brightness with a fixed threshold: in dark games and between colours (red on black) it finds next to nothing. This one compares every colour channel, and dark tones count more.
"float3 T(float2 u){return pow(saturate(SMAASamplePoint(t0,u).rgb),.6);} float D(float3 a,float3 b){float3 d=abs(a-b);return max(max(d.r,d.g),d.b);}\n"
"float4 edge(V i):SV_Target{float4 o[3];SMAAEdgeDetectionVS(i.u,o);float3 c=T(i.u),l=T(o[0].xy),t=T(o[0].zw);float4 d;d.xy=float2(D(c,l),D(c,t));float2 e=step(.08,d.xy);if(dot(e,1)==0)discard;\n"
" d.zw=float2(D(c,T(o[1].xy)),D(c,T(o[1].zw)));float2 m=max(d.xy,d.zw);d.zw=float2(D(l,T(o[2].xy)),D(t,T(o[2].zw)));m=max(m,d.zw);e*=step(max(m.x,m.y),2*d.xy);return float4(e,0,0);}\n"
"float4 weight(V i):SV_Target{float2 pc;float4 o[3];SMAABlendingWeightCalculationVS(i.u,pc,o);return SMAABlendingWeightCalculationPS(i.u,pc,o,t0,t1,t2,0);}\n"
"float4 blend(V i):SV_Target{float4 o;SMAANeighborhoodBlendingVS(i.u,o);return SMAANeighborhoodBlendingPS(i.u,o,t0,t1);}\n";

static void CompilePost(ComPtr<ID3D11Device> dev) {
    ULONGLONG t = GetTickCount64(); bool ok = true;
    HRSRC rs = FindResourceW(g_module, L"SMAA_HLSL", MAKEINTRESOURCEW(10)); std::string smaa = kSmaaHead; if (rs) smaa.append((const char*)LockResource(LoadResource(g_module, rs)), SizeofResource(g_module, rs)); smaa += kSmaaTail;
    auto comp = [&](const std::string& src, const char* e, const char* p) { ComPtr<ID3DBlob> b, err; if (FAILED(D3DCompile(src.data(), src.size(), 0, 0, 0, e, p, D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &b, &err))) { ok = false; Log("shader %s: %.600s", e, err ? (char*)err->GetBufferPointer() : "?"); } return b; };
    auto ps = [&](const std::string& src, const char* e, ComPtr<ID3D11PixelShader>& o) { auto b = comp(src, e, "ps_4_0"); if (b && FAILED(dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), 0, &o))) ok = false; };
    auto v = comp(kPost, "vs", "vs_4_0"); if (v) dev->CreateVertexShader(v->GetBufferPointer(), v->GetBufferSize(), 0, &v_plain);
    ps(kPost, "copy", p_copy); ps(kPost, "down", p_down); ps(kPost, "shrink", p_shrink); ps(kPost, "crisp", p_crisp); ps(kPost, "fxaa", p_fxaa); ps(kPost, "sharp", p_sharp); ps(kPost, "taa", p_taa); ps(kPost, "merge", p_merge); ps(kPost, "panel", p_panel); ps(kPost, "probe", p_probe); ps(kPost, "icon", p_icon); ps(kPost, "tone", p_tone); ps(kPost, "mirror", p_mirror); { auto x = comp(kPost, "vicon", "vs_4_0"); if (x) dev->CreateVertexShader(x->GetBufferPointer(), x->GetBufferSize(), 0, &v_icon); CD3D11_BUFFER_DESC d(128, D3D11_BIND_CONSTANT_BUFFER); dev->CreateBuffer(&d, nullptr, &g_cb2); D3D11_BLEND_DESC bs = {}; auto& r = bs.RenderTarget[0]; r.BlendEnable = TRUE; r.SrcBlend = r.SrcBlendAlpha = D3D11_BLEND_ONE; r.DestBlend = r.DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA; r.BlendOp = r.BlendOpAlpha = D3D11_BLEND_OP_ADD; r.RenderTargetWriteMask = 15; dev->CreateBlendState(&bs, &b_over); } ps(smaa, "edge", p_edge); ps(smaa, "weight", p_weight); ps(smaa, "blend", p_blend);
    D3D11_SAMPLER_DESC sd = {}; sd.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT; sd.AddressU = sd.AddressV = sd.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; sd.MaxLOD = D3D11_FLOAT32_MAX; dev->CreateSamplerState(&sd, &s_point);
    CD3D11_BUFFER_DESC bd(32, D3D11_BIND_CONSTANT_BUFFER); dev->CreateBuffer(&bd, nullptr, &g_cb);
    auto tex = [&](int w, int h, DXGI_FORMAT f, const void* p, int pitch, ComPtr<ID3D11ShaderResourceView>& o) { CD3D11_TEXTURE2D_DESC d(f, w, h, 1, 1, D3D11_BIND_SHADER_RESOURCE, D3D11_USAGE_IMMUTABLE); D3D11_SUBRESOURCE_DATA s = {p, (UINT)pitch, 0}; ComPtr<ID3D11Texture2D> t; if (FAILED(dev->CreateTexture2D(&d, &s, &t)) || FAILED(dev->CreateShaderResourceView(t.Get(), nullptr, &o))) ok = false; };
    tex(AREATEX_WIDTH, AREATEX_HEIGHT, DXGI_FORMAT_R8G8_UNORM, areaTexBytes, AREATEX_PITCH, t_area); tex(SEARCHTEX_WIDTH, SEARCHTEX_HEIGHT, DXGI_FORMAT_R8_UNORM, searchTexBytes, SEARCHTEX_PITCH, t_search);
    Log("anti-aliasing shaders %s (%llu ms)", ok ? "ready" : "failed", GetTickCount64() - t); g_postState = ok ? 2 : 3;
}
static void ResetPost() { for (auto& t : g_tmp) t = Tmp(); g_tmpW = 0; for (auto& h : g_hist) h = Hist(); }
static bool MakeTmp(int w, int h) {
    if (g_tmpW == w && g_tmpH == h) return true; ResetPost();
    for (int i = 0; i < 4; i++) {
        bool col = i < 2; Tmp& t = g_tmp[i]; CD3D11_TEXTURE2D_DESC d(col ? DXGI_FORMAT_R8G8B8A8_TYPELESS : DXGI_FORMAT_R8G8B8A8_UNORM, w, h, 1, 1, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE); if (FAILED(g_dev->CreateTexture2D(&d, 0, &t.t))) return false;
        for (int s = 0; s < (col ? 2 : 1); s++) { DXGI_FORMAT f = s ? DXGI_FORMAT_R8G8B8A8_UNORM_SRGB : DXGI_FORMAT_R8G8B8A8_UNORM; CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); CD3D11_SHADER_RESOURCE_VIEW_DESC vd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, 1);
            if (FAILED(g_dev->CreateRenderTargetView(t.t.Get(), &rd, s ? &t.rtvS : &t.rtv)) || FAILED(g_dev->CreateShaderResourceView(t.t.Get(), &vd, s ? &t.srvS : &t.srv))) return false; }
    }
    g_tmpW = w; g_tmpH = h; return true;
}
static void Pass(ID3D11PixelShader* ps, std::initializer_list<ID3D11ShaderResourceView*> in, ID3D11RenderTargetView* out, int w, int h, bool clear = false) {
    ID3D11ShaderResourceView* sr[3] = {}; ID3D11RenderTargetView* none = nullptr; int n = 0; g_ctx->OMSetRenderTargets(1, &none, nullptr); g_ctx->PSSetShaderResources(0, 3, sr); for (auto x : in) sr[n++] = x;
    float z[4] = {}; if (clear) g_ctx->ClearRenderTargetView(out, z); D3D11_VIEWPORT vp = {(float)g_off, (float)g_off, (float)w, (float)h, 0, 1}; ID3D11SamplerState* sm[2] = {g_smp.Get(), s_point.Get()};
    g_ctx->OMSetRenderTargets(1, &out, nullptr); g_ctx->OMSetBlendState(nullptr, nullptr, ~0u); g_ctx->OMSetDepthStencilState(nullptr, 0); g_ctx->RSSetState(g_rs.Get()); g_ctx->RSSetViewports(1, &vp); g_ctx->IASetInputLayout(nullptr); g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->VSSetShader(v_plain.Get(), 0, 0); g_ctx->PSSetShader(ps, 0, 0); g_ctx->PSSetSamplers(0, 2, sm); { ID3D11Buffer* cb[2] = {g_cb.Get(), g_cb2.Get()}; g_ctx->PSSetConstantBuffers(0, 2, cb); } g_ctx->PSSetShaderResources(0, 3, sr); g_ctx->Draw(3, 0);
    ID3D11ShaderResourceView* nul[3] = {}; g_ctx->PSSetShaderResources(0, 3, nul); g_ctx->OMSetRenderTargets(1, &none, nullptr);
}
static bool MakeTex(Tmp& t, int w, int h, DXGI_FORMAT tex, DXGI_FORMAT view, DXGI_FORMAT srgb = DXGI_FORMAT_UNKNOWN, int mips = 1) {
    t = Tmp(); CD3D11_TEXTURE2D_DESC d(tex, w, h, 1, mips, D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE); if (mips > 1) d.MiscFlags = D3D11_RESOURCE_MISC_GENERATE_MIPS; if (FAILED(g_dev->CreateTexture2D(&d, 0, &t.t))) return false;
    for (int s = 0; s < (srgb ? 2 : 1); s++) { DXGI_FORMAT f = s ? srgb : view; CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); CD3D11_SHADER_RESOURCE_VIEW_DESC vd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, mips); if (FAILED(g_dev->CreateRenderTargetView(t.t.Get(), &rd, s ? &t.rtvS : &t.rtv)) || FAILED(g_dev->CreateShaderResourceView(t.t.Get(), &vd, s ? &t.srvS : &t.srv))) return false; }
    return true;
}
static ComPtr<ID3D11ShaderResourceView> ViewOf(ID3D11Texture2D* src, bool& gamma) {
    D3D11_TEXTURE2D_DESC d; src->GetDesc(&d); DXGI_FORMAT f = d.Format; gamma = f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM; if (f == DXGI_FORMAT_R8G8B8A8_TYPELESS) f = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; else if (f == DXGI_FORMAT_B8G8R8A8_TYPELESS) f = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    CD3D11_SHADER_RESOURCE_VIEW_DESC sd(D3D11_SRV_DIMENSION_TEXTURE2D, f, 0, 1); ComPtr<ID3D11ShaderResourceView> v; g_dev->CreateShaderResourceView(src, &sd, &v); return v;
}
// Black and white picture of the panel -> colour and real transparency
// g: what the old GUI (OnGUI) drew. Its colours carry their transparency already, and the transparency itself is squared there; laid over the usual way soft writing came out far too dark.
static bool MergeUi(ID3D11Texture2D* b, ID3D11Texture2D* w, ID3D11Texture2D* g) {
    g_uiOk = false; if (!b || g_postState != 2) return false; D3D11_TEXTURE2D_DESC d; b->GetDesc(&d); if (g_uiW != (int)d.Width || g_uiH != (int)d.Height || !g_ui.t) { g_uiW = d.Width; g_uiH = d.Height; if (!MakeTex(g_ui, g_uiW, g_uiH, DXGI_FORMAT_R8G8B8A8_TYPELESS, DXGI_FORMAT_R8G8B8A8_UNORM, DXGI_FORMAT_R8G8B8A8_UNORM_SRGB, 5)) { g_uiW = 0; return false; } }
    bool gm, g2; auto vb = ViewOf(b, gm); ComPtr<ID3D11ShaderResourceView> vw; if (w) vw = ViewOf(w, g2); ComPtr<ID3D11ShaderResourceView> vg; if (g) vg = ViewOf(g, g2); if (!vb) return false; float cb[8] = {1.f / g_uiW, 1.f / g_uiH, (float)g_uiW, (float)g_uiH, gm ? 1.f : 0.f, vw ? 1.f : 0.f, vg ? 1.f : 0.f, (float)g_uiW / g_uiH}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0);
    Pass(p_merge.Get(), {vb.Get(), vw.Get(), vg.Get()}, g_ui.rtvS.Get(), g_uiW, g_uiH); g_uiMip = true; return g_uiOk = true;
}
static void MenuDot(ID3D11RenderTargetView* v, int w, int h, int ox, int oy, bool up);
// menu: our own menu, as large as the window allows, in its middle
static void DrawMirror(ID3D11Texture2D* to, ID3D11Texture2D* eye, bool ui, ID3D11Texture2D* menu, bool portal) {
    if (!to || !eye || g_postState != 2) return; D3D11_TEXTURE2D_DESC d, e; to->GetDesc(&d); eye->GetDesc(&e); DXGI_FORMAT f = d.Format; bool enc = f == DXGI_FORMAT_R8G8B8A8_UNORM || f == DXGI_FORMAT_B8G8R8A8_UNORM, gm; if (f == DXGI_FORMAT_R8G8B8A8_TYPELESS) f = DXGI_FORMAT_R8G8B8A8_UNORM_SRGB; else if (f == DXGI_FORMAT_B8G8R8A8_TYPELESS) f = DXGI_FORMAT_B8G8R8A8_UNORM_SRGB;
    CD3D11_RENDER_TARGET_VIEW_DESC rd(D3D11_RTV_DIMENSION_TEXTURE2D, f); ComPtr<ID3D11RenderTargetView> v; auto s = ViewOf(eye, gm); if (!s || FAILED(g_dev->CreateRenderTargetView(to, &rd, &v))) return; ui = ui && g_uiOk;
    float cut = portal ? 1.f : (float)d.Height / d.Width * e.Width / e.Height, mh = min(d.Height * .86f, d.Width * .86f * .75f), mw = mh / .75f; bool mg; ComPtr<ID3D11ShaderResourceView> ms; if (menu) ms = ViewOf(menu, mg);
    float cb[8] = {cut < 1 ? cut : 1, mw / d.Width, mh / d.Height, 0, gm ? 1.f : 0.f, enc ? 1.f : 0.f, ui ? 1.f : 0.f, ms ? 1.f : 0.f}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); Pass(p_mirror.Get(), {s.Get(), ui ? g_ui.srvS.Get() : nullptr, ms.Get()}, v.Get(), d.Width, d.Height);
    if (ms) MenuDot(v.Get(), (int)mw, (int)mh, (int)((d.Width - mw) / 2), (int)((d.Height - mh) / 2), true);
}
// Crosshairs, hands, frames around a held thing: whatever stands by itself in the very middle of the panel. Looks for an empty ring around it, so a line of text that merely crosses the middle stays whole.
static Tmp g_pr; static ComPtr<ID3D11Texture2D> g_prS[3]; static unsigned g_prN; static int g_prSeen;
static void FindIcon(bool want) {
    if (!want || !g_uiOk) { g_hole = 0; g_prSeen = 0; return; }
    if (!g_pr.t) { if (!MakeTex(g_pr, 32, 32, DXGI_FORMAT_R8_UNORM, DXGI_FORMAT_R8_UNORM)) return; CD3D11_TEXTURE2D_DESC d(DXGI_FORMAT_R8_UNORM, 32, 32, 1, 1, 0, D3D11_USAGE_STAGING, D3D11_CPU_ACCESS_READ); for (auto& s : g_prS) g_dev->CreateTexture2D(&d, 0, &s); g_prN = 0; }
    if (!g_prS[2]) return; Pass(p_probe.Get(), {g_ui.srv.Get()}, g_pr.rtv.Get(), 32, 32); g_ctx->CopyResource(g_prS[g_prN % 3].Get(), g_pr.t.Get()); if (++g_prN < 3) return;
    D3D11_MAPPED_SUBRESOURCE m; auto s = g_prS[g_prN % 3].Get(); if (FAILED(g_ctx->Map(s, 0, D3D11_MAP_READ, D3D11_MAP_FLAG_DO_NOT_WAIT, &m))) return; bool ring[16] = {};
    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) if (((BYTE*)m.pData)[y * m.RowPitch + x] > 20) { int a = x > 15 ? x - 16 : 15 - x, b = y > 15 ? y - 16 : 15 - y; ring[max(a, b)] = true; } g_ctx->Unmap(s, 0);
    int best = -1; bool lit = false; for (int k = 0; k < 13; k++) { lit |= ring[k]; if (lit && !ring[k + 1] && !ring[k + 2]) best = k; } if (best < 0) { if (--g_prSeen <= 0) { g_prSeen = 0; g_hole = 0; } return; }
    if (g_prSeen < 4) g_prSeen++; if (g_prSeen < 2) return; static bool told = false; if (!told) { told = true; Log("the middle of the panel goes into the world, size %d", best + 1); } g_hole = (best + 2) / 64.f;
}
static void DrawPanel(ID3D11RenderTargetView* dst, int W, int H) { float cb[8] = {g_holeX, g_holeY, 0, 0, 0, 0, g_hole, (float)g_uiW / g_uiH}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); Pass(p_panel.Get(), {g_ui.srvS.Get()}, dst, W, H, true); }
// c: middle of the panel, x and y: one panel height to the right and up, all as clip coordinates of this eye
static void DrawIcon(ID3D11RenderTargetView* dst, int W, int H, const float* c) {
    if (g_hole <= 0 || !g_uiOk) return; if (g_uiMip) { g_uiMip = false; g_ctx->GenerateMips(g_ui.srvS.Get()); } float cb[32] = {}; cb[16] = g_hole; cb[17] = (float)g_uiW / g_uiH; cb[18] = g_holeX; cb[19] = -g_holeY; memcpy(cb + 20, c, 48); g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
    D3D11_VIEWPORT vp = {0, 0, (float)W, (float)H, 0, 1}; g_ctx->OMSetRenderTargets(1, &dst, nullptr); g_ctx->OMSetBlendState(b_over.Get(), nullptr, ~0u); g_ctx->OMSetDepthStencilState(nullptr, 0); g_ctx->RSSetState(g_rs.Get()); g_ctx->RSSetViewports(1, &vp); g_ctx->IASetInputLayout(nullptr); g_ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
    g_ctx->VSSetConstantBuffers(1, 1, g_cb2.GetAddressOf()); g_ctx->VSSetShader(v_icon.Get(), 0, 0); g_ctx->PSSetShader(p_icon.Get(), 0, 0); g_ctx->PSSetSamplers(0, 1, g_smp.GetAddressOf()); g_ctx->PSSetShaderResources(0, 1, g_ui.srvS.GetAddressOf()); g_ctx->Draw(6, 0);
    ID3D11ShaderResourceView* nul = nullptr; ID3D11RenderTargetView* none = nullptr; g_ctx->PSSetShaderResources(0, 1, &nul); g_ctx->OMSetRenderTargets(1, &none, nullptr); g_ctx->OMSetBlendState(nullptr, nullptr, ~0u);
}
// g_tmp[in] -> g_tmp[1 - in]. e: valid, rotation of the eye in the world xyzw, position xyz (in metres of the player), fov: tangents left right up down
static bool Temporal(int in, int eye, const float* e, const float* fov, int w, int h) {
    Hist& t = g_hist[eye]; if (t.w != w || t.h != h) { t = Hist(); for (auto& x : t.t) if (!MakeTex(x, w, h, DXGI_FORMAT_R16G16B16A16_FLOAT, DXGI_FORMAT_R16G16B16A16_FLOAT)) return false; t.w = w; t.h = h; }
    bool ok = t.valid && e[0] > .5f; float cb[32] = {}; const float* q = e + 1; float move = 0, turn = 1;
    if (ok) {
        // now -> before: conj(old) * new
        float a[4] = {-t.q[0], -t.q[1], -t.q[2], t.q[3]}, x = a[3] * q[0] + a[0] * q[3] + a[1] * q[2] - a[2] * q[1], y = a[3] * q[1] - a[0] * q[2] + a[1] * q[3] + a[2] * q[0], z = a[3] * q[2] + a[0] * q[1] - a[1] * q[0] + a[2] * q[3], s = a[3] * q[3] - a[0] * q[0] - a[1] * q[1] - a[2] * q[2];
        float r[12] = {1 - 2 * (y * y + z * z), 2 * (x * y - z * s), 2 * (x * z + y * s), 0, 2 * (x * y + z * s), 1 - 2 * (x * x + z * z), 2 * (y * z - x * s), 0, 2 * (x * z - y * s), 2 * (y * z + x * s), 1 - 2 * (x * x + y * y), 0}; memcpy(cb, r, sizeof r);
        for (int i = 0; i < 3; i++) move += (e[5 + i] - t.p[i]) * (e[5 + i] - t.p[i]); move = sqrtf(move); turn = fabsf(s); if (move > 1 || turn < .97f) ok = false;
    }
    memcpy(cb + 12, fov, 16); bool light = g_aa == 5; /* "calm, sharper": more of the new picture, a tight colour limit, between SMAA and calm */ cb[16] = (light ? .22f : .06f) + min(.2f, move * 4); cb[17] = ok ? 1.f : 0.f; cb[18] = light ? (move < .002f && turn > .999995f ? 1.2f : 1.f) : move < .002f && turn > .999995f ? 2.2f : 1.4f; g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
    int n = 1 - t.at; Pass(p_taa.Get(), {g_tmp[in].srv.Get(), t.t[t.at].srv.Get()}, t.t[n].rtv.Get(), w, h); t.at = n; t.valid = e[0] > .5f; memcpy(t.q, q, 16); memcpy(t.p, e + 5, 12); Pass(p_copy.Get(), {t.t[n].srv.Get()}, g_tmp[1 - in].rtv.Get(), w, h); return true;
}
// Smooths edges at the rendered size (or the output size if that is smaller), sharpens, scales. dst is the sRGB view of the headset picture.
static bool BlitEye(ID3D11Texture2D* src, ID3D11RenderTargetView* dst, int W, int H, int eye, const float* e, const float* fov, const float* window) {
    // vicon draws C + (X*x + Y*y)/2. With aspect 1 it maps the full
    // Unity texture, bottom left (0,0) to top right (1,1). Blit clears
    // the surround and samples it once, before the usual eye filters.
    ID3D11VertexShader* quad = nullptr;
    int aa = g_aa;
    if (window) {
        float cb[32] = {};
        cb[16] = .5f; cb[17] = 1.f;
        memcpy(cb + 20, window, 12 * sizeof(float));
        g_ctx->UpdateSubresource(g_cb2.Get(), 0, nullptr, cb, 0, 0);
        g_ctx->VSSetConstantBuffers(1, 1, g_cb2.GetAddressOf());
        quad = v_icon.Get();
        g_hist[eye].valid = false;
        if (aa >= 3) aa = 2;  // no temporal reprojection across the window edge
    }
    float sh = g_sharp, bl = g_low; bool tone = fabsf(bl) > .001f; D3D11_TEXTURE2D_DESC d = {}; if (src) src->GetDesc(&d); int w = d.Width, h = d.Height; bool big = w > W + W / 50 || h > H + H / 50; if (aa >= 3) sh = max(sh, aa == 5 ? .16f : .11f); /* mixing pictures costs a little sharpness */ if ((aa == 0 && sh <= 0 && !big && !tone) || !src || g_postState != 2) return Blit(src, dst, W, H, -1, quad);
    if (!MakeTmp(w, h)) return Blit(src, dst, W, H, -1, quad);
    float cb[8] = {1.f / w, 1.f / h, (float)w, (float)h, sh, 0, 0, 0}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, cb, 0, 0); if (!Blit(src, g_tmp[0].rtvS.Get(), w, h, -1, quad)) return false; int cur = 0;
    if (aa == 2 || aa == 4 || aa == 5) {
        Pass(p_edge.Get(), {g_tmp[0].srv.Get()}, g_tmp[2].rtv.Get(), w, h, true); Pass(p_weight.Get(), {g_tmp[2].srv.Get(), t_area.Get(), t_search.Get()}, g_tmp[3].rtv.Get(), w, h, true);
        bool last = aa == 2 && sh <= 0 && !tone && w == W && h == H; Pass(p_blend.Get(), {g_tmp[0].srvS.Get(), g_tmp[3].srv.Get()}, last ? dst : g_tmp[1].rtvS.Get(), w, h); if (last) return true; cur = 1;
    } else if (aa == 1) { Pass(p_fxaa.Get(), {g_tmp[0].srv.Get()}, g_tmp[1].rtv.Get(), w, h); cur = 1; }
    if (aa >= 3 && Temporal(cur, eye, e, fov, w, h)) cur = 1 - cur;
    if (sh > 0) { Pass(p_sharp.Get(), {g_tmp[cur].srv.Get()}, g_tmp[1 - cur].rtv.Get(), w, h); cur = 1 - cur; }
    if (tone) { float c3[8] = {bl}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, c3, 0, 0); Pass(p_tone.Get(), {g_tmp[cur].srv.Get()}, g_tmp[1 - cur].rtv.Get(), w, h); cur = 1 - cur; }
    if (big) { float c2[8] = {1.f / W, 1.f / H}; g_ctx->UpdateSubresource(g_cb.Get(), 0, nullptr, c2, 0, 0); } Pass(big ? p_down.Get() : p_copy.Get(), {g_tmp[cur].srvS.Get()}, dst, W, H); return true;
}
// aa: 0 none, 1 FXAA, 2 SMAA, 3 temporal, 4 both
API void guvr_tone(float black) { g_low = black < -.3f ? -.3f : black > .3f ? .3f : black; }
API void guvr_post(int aa, float sharpness) { g_aa = aa; g_sharp = sharpness < 0 ? 0 : sharpness > 1 ? 1 : sharpness; }
