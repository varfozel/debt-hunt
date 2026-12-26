// view.cpp : small software renderer for looking at motion (no GPU, nothing shared with other jobs)
#include <cmath>
#include <cstdint>
#include <cstring>
#include <vector>
#include <algorithm>
#include <omp.h>
#define EX extern "C" __declspec(dllexport)
struct v3{ float x,y,z; };
static inline v3 V(const float*p){ return {p[0],p[1],p[2]}; }
static inline v3 operator+(v3 a,v3 b){ return {a.x+b.x,a.y+b.y,a.z+b.z}; }
static inline v3 operator-(v3 a,v3 b){ return {a.x-b.x,a.y-b.y,a.z-b.z}; }
static inline v3 operator*(v3 a,float s){ return {a.x*s,a.y*s,a.z*s}; }
static inline float dot(v3 a,v3 b){ return a.x*b.x+a.y*b.y+a.z*b.z; }
static inline v3 cross(v3 a,v3 b){ return {a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x}; }
static inline v3 nrm(v3 a){ float l=sqrtf(dot(a,a)); return l>1e-20f?a*(1/l):v3{0,0,0}; }
// cam: 9 rotation rows (right, down, forward), 3 position, focal length in pixels, ortho flag (then focal = pixels per metre), cx, cy
struct Cam{ v3 r,d,f,p; float s; bool o; float cx,cy; };
static Cam cam_(const float*c){ return {V(c),V(c+3),V(c+6),V(c+9),c[12],c[13]>.5f,c[14],c[15]}; }
static inline v3 proj(const Cam&c,v3 q){ q=q-c.p; float x=dot(q,c.r),y=dot(q,c.d),z=dot(q,c.f); float k=c.o?c.s:c.s/std::max(z,.05f); return {c.cx+x*k,c.cy+y*k,z}; }
template<class T> static void fill(v3 a,v3 b,v3 c,int W,int H,T put){
  float A=(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x); if(fabsf(A)<1e-9f) return; float iA=1/A;
  int x0=std::max(0,(int)ceilf(std::min({a.x,b.x,c.x})-.5f)),x1=std::min(W-1,(int)floorf(std::max({a.x,b.x,c.x})-.5f)),y0=std::max(0,(int)ceilf(std::min({a.y,b.y,c.y})-.5f)),y1=std::min(H-1,(int)floorf(std::max({a.y,b.y,c.y})-.5f));
  for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){ float px=x+.5f,py=y+.5f; float w1=((px-a.x)*(c.y-a.y)-(py-a.y)*(c.x-a.x))*iA,w2=((b.x-a.x)*(py-a.y)-(b.y-a.y)*(px-a.x))*iA,w0=1-w1-w2; if(w0>=0&&w1>=0&&w2>=0)put(x,y,w0,w1,w2); } }
// V: m*nv*3, C: nv*3 colours, cams m*16, ground: m*3 (offset x, y, height), out m*H*W*3 bytes. night: lamp instead of daylight
EX void shots(int m,const float*Vt,int nv,const int*F,int nf,const float*C,const float*cams,int W,int H,int S,const float*ground,const float*bg,int threads,uint8_t*out){
  int w=W*S,h=H*S; v3 key=nrm({-.45f,-.6f,.75f}),fil=nrm({.8f,.5f,.35f}),sun=nrm({.25f,.30f,-1.f});
  #pragma omp parallel for schedule(dynamic) num_threads(threads)
  for(int k=0;k<m;k++){ const float*P=Vt+(size_t)k*nv*3; Cam c=cam_(cams+16*k); c.s*=S; c.cx*=S; c.cy*=S; std::vector<v3> q(nv),n(nv,{0,0,0}); std::vector<float> zb((size_t)w*h,1e9f); std::vector<v3> im((size_t)w*h); std::vector<uint8_t> sh((size_t)w*h,0);
    float gz=ground[3*k+2];
    for(int i=0;i<nv;i++)q[i]=proj(c,V(P+3*i));
    for(int i=0;i<nf;i++){ const int*f=F+3*i; v3 a=V(P+3*f[0]),b=V(P+3*f[1]),d=V(P+3*f[2]); v3 g=cross(b-a,d-a); for(int j=0;j<3;j++)n[f[j]]=n[f[j]]+g; }
    for(auto&x:n)x=nrm(x);
    if(gz>-50){ // shadow of the body on the ground
      std::vector<v3> s(nv); for(int i=0;i<nv;i++){ v3 p=V(P+3*i); float t=std::max(0.f,(p.z-gz))/-sun.z; s[i]=proj(c,{p.x+sun.x*t,p.y+sun.y*t,gz}); }
      for(int i=0;i<nf;i++){ const int*f=F+3*i; fill(s[f[0]],s[f[1]],s[f[2]],w,h,[&](int x,int y,float,float,float){ sh[(size_t)y*w+x]=1; }); } }
    for(int y=0;y<h;y++)for(int x=0;x<w;x++){ size_t o=(size_t)y*w+x; float g=(float)y/h; v3 col={bg[0]*(1.08f-.2f*g),bg[1]*(1.08f-.2f*g),bg[2]*(1.08f-.2f*g)}; float u=(x+.5f-c.cx)/c.s,v=(y+.5f-c.cy)/c.s; v3 d=c.o?c.f:nrm(c.f+c.r*u+c.d*v),p0=c.o?c.p+c.r*u+c.d*v:c.p;
      if(gz>-50&&d.z<-1e-4f){ float t=(gz-p0.z)/d.z; if(t>0){ v3 p=p0+d*t; float gx=p.x-ground[3*k],gy=p.y-ground[3*k+1]; float lw=.006f; auto ln=[&](float a,float s){ float r=a/s-floorf(a/s+.5f); return fabsf(r*s)<lw; }; float e=((int)floorf(gx/.5f)+(int)floorf(gy/.5f))&1?1.f:.93f; col=v3{bg[0]*.80f,bg[1]*.80f,bg[2]*.78f}*e; if(ln(gx,.5f)||ln(gy,.5f))col=col*.72f; if(sh[o])col=col*.55f; zb[o]=c.o?dot(p-c.p,c.f):dot(p-c.p,c.f); } }
      im[o]=col; }
    for(int i=0;i<nf;i++){ const int*f=F+3*i; v3 a=q[f[0]],b=q[f[1]],d=q[f[2]]; if(a.z<.05f||b.z<.05f||d.z<.05f)continue;
      fill(a,b,d,w,h,[&](int x,int y,float w0,float w1,float w2){ size_t o=(size_t)y*w+x; float z=w0*a.z+w1*b.z+w2*d.z; if(z>=zb[o])return; zb[o]=z; v3 N=nrm(n[f[0]]*w0+n[f[1]]*w1+n[f[2]]*w2); if(dot(N,c.f)>0)N=N*-1.f; v3 col=V(C+3*f[0])*w0+V(C+3*f[1])*w1+V(C+3*f[2])*w2;
        float l=.30f+.16f*(N.z*.5f+.5f)+.62f*std::max(0.f,dot(N,key))+.20f*std::max(0.f,dot(N,fil)); float rim=1+dot(N,c.f); l+=.10f*rim*rim; im[o]=col*l; }); }
    uint8_t*O=out+(size_t)k*W*H*3; for(int y=0;y<H;y++)for(int x=0;x<W;x++){ v3 s={0,0,0}; for(int j=0;j<S;j++)for(int i=0;i<S;i++)s=s+im[(size_t)(y*S+j)*w+x*S+i]; s=s*(1.f/(S*S)); float g[3]={s.x,s.y,s.z}; for(int j=0;j<3;j++)O[((size_t)y*W+x)*3+j]=(uint8_t)std::min(255.f,255.f*powf(std::max(0.f,std::min(1.f,g[j])),1/2.2f)+.5f); }
  } }
