#pragma once
// Shader sources, settings and per-eye reprojection shared by D3D11 and D3D12.
#include "../../third_party/smaa/AreaTex.h"
#include "../../third_party/smaa/SearchTex.h"
static std::atomic<int> g_aa{0}; static std::atomic<float> g_sharp{0}, g_low{0}; static std::atomic<int> g_postState{0};   // 0 not compiled, 1 compiling, 2 ready, 3 failed
static HINSTANCE g_module;

static const char* kHlsl =
"Texture2D t:register(t0); SamplerState s:register(s0);"
"struct V{float4 p:SV_Position;float2 u:TEXCOORD0;};"
"V vs(uint i:SV_VertexID){V o;float2 q=float2((i<<1)&2,i&2);o.p=float4(q*float2(2,-2)+float2(-1,1),0,1);o.u=float2(q.x,1-q.y);return o;}" // v flipped: Unity stores render textures bottom-up
"float4 ps0(V i):SV_Target{return t.Sample(s,i.u);}"
"float3 lin(float3 c){return c<=0.04045?c/12.92:pow(abs(c+0.055)/1.055,2.4);}"
"float4 ps1(V i):SV_Target{float4 c=t.Sample(s,i.u);return float4(lin(saturate(c.rgb)),c.a);}"
"float4 ps3(V i):SV_Target{float4 c=t.Sample(s,i.u);return float4(lin(saturate(c.rgb))*c.a,c.a);}"   // the settings menu: half transparent
"float4 ps2(V i):SV_Target{float m=0,a=1,o=0;[loop]for(int y=0;y<20;y++)[loop]for(int x=0;x<20;x++){float2 q=(floor(i.p.xy)+(float2(x,y)+.5)/20)/float2(32,18);float4 c=t.SampleLevel(s,float2(q.x,1-q.y),0);m=max(m,max(c.r,max(c.g,c.b)));a=min(a,c.a);o=max(o,c.a);}return float4(m>.004?1:0,a<.97?1:0,o>.08?1:0,1);}";   // brightest and most transparent spot of a cell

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

static const std::string& SmaaSource() {
    static const std::string source = [] {
        HRSRC rs = FindResourceW(g_module, L"SMAA_HLSL", MAKEINTRESOURCEW(10));
        std::string text = kSmaaHead;
        if (rs) {
            const auto* body = static_cast<const char*>(LockResource(LoadResource(g_module, rs)));
            if (body) text.append(body, SizeofResource(g_module, rs));
        }
        text += kSmaaTail;
        return text;
    }();
    return source;
}

// b1 layout is R0,R1,R2,F,A,C,X,Y, matching kPost. Reproject the
// current direction into the last eye. Reject large turns and teleports.
struct TemporalPose {
    bool valid = false;
    float rotation[4]{}, position[3]{};

    void Constants(float (&cb)[32], const float* e, const float* fov, bool light) const {
        bool ok = valid && e[0] > .5f;
        float move = 0, turn = 1;
        if (ok) {
            // conj(previous) * current
            const float* q = e + 1;
            const float a[] = {-rotation[0], -rotation[1], -rotation[2], rotation[3]};
            const float x = a[3]*q[0] + a[0]*q[3] + a[1]*q[2] - a[2]*q[1];
            const float y = a[3]*q[1] - a[0]*q[2] + a[1]*q[3] + a[2]*q[0];
            const float z = a[3]*q[2] + a[0]*q[1] - a[1]*q[0] + a[2]*q[3];
            const float s = a[3]*q[3] - a[0]*q[0] - a[1]*q[1] - a[2]*q[2];
            const float r[] = {
                1-2*(y*y+z*z), 2*(x*y-z*s), 2*(x*z+y*s), 0,
                2*(x*y+z*s), 1-2*(x*x+z*z), 2*(y*z-x*s), 0,
                2*(x*z-y*s), 2*(y*z+x*s), 1-2*(x*x+y*y), 0
            };
            memcpy(cb, r, sizeof r);
            for (int i = 0; i < 3; ++i) {
                const float delta = e[5+i]-position[i];
                move += delta*delta;
            }
            move = sqrtf(move);
            turn = fabsf(s);
            if (move > 1 || turn < .97f) ok = false;
        }
        memcpy(cb+12, fov, 4*sizeof(float));
        const bool still = move < .002f && turn > .999995f;
        cb[16] = (light ? .22f : .06f) + (move*4 < .2f ? move*4 : .2f);
        cb[17] = ok ? 1.f : 0.f;
        cb[18] = light ? (still ? 1.2f : 1.f) : (still ? 2.2f : 1.4f);
    }

    void Remember(const float* e) {
        valid = e[0] > .5f;
        memcpy(rotation, e+1, sizeof rotation);
        memcpy(position, e+5, sizeof position);
    }
};

// Look for an empty ring around the middle of the 32 x 32 alpha probe.
static inline void IconCells(const BYTE* bytes, UINT pitch, int& seen, float& hole) {
    bool ring[16] = {};
    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) if (bytes[y * pitch + x] > 20) {
        int a = x > 15 ? x - 16 : 15 - x, b = y > 15 ? y - 16 : 15 - y;
        ring[max(a, b)] = true;
    }
    int best = -1; bool lit = false;
    for (int k = 0; k < 13; k++) { lit |= ring[k]; if (lit && !ring[k + 1] && !ring[k + 2]) best = k; }
    if (best < 0) { if (--seen <= 0) { seen = 0; hole = 0; } return; }
    if (seen < 4) seen++;
    if (seen < 2) return;
    static bool told = false;
    if (!told) { told = true; Log("the middle of the panel goes into the world, size %d", best + 1); }
    hole = (best + 2) / 64.f;
}
