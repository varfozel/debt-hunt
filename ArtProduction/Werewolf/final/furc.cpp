// Small threaded helpers for the coat: triangle rasteriser, streak noise traced along the hair, ray tests.
#define NOMINMAX
#include <cmath>
#include <cstdint>
#include <cstdlib>
#include <cstring>
#include <vector>
#include <algorithm>
#include <omp.h>
#define X extern "C" __declspec(dllexport)
typedef float f;
// tri: nt*3*2 uv in pixels, att: nt*3*k ; out S*S*k, id S*S (-1 empty). Texel centres at +.5
X void raster(int nt,const f*uv,const f*att,int k,int W,int H,f*out,int*id){
  for(int t=0;t<nt;t++){ const f*u=uv+6*t; f x0=std::min({u[0],u[2],u[4]}),x1=std::max({u[0],u[2],u[4]}),y0=std::min({u[1],u[3],u[5]}),y1=std::max({u[1],u[3],u[5]}); int a=std::max(0,(int)floorf(x0-.5f)),b=std::min(W-1,(int)ceilf(x1)),c=std::max(0,(int)floorf(y0-.5f)),d=std::min(H-1,(int)ceilf(y1)); f D=(u[2]-u[0])*(u[5]-u[1])-(u[4]-u[0])*(u[3]-u[1]); if(fabsf(D)<1e-12f)continue;
    for(int y=c;y<=d;y++)for(int x=a;x<=b;x++){ f px=x+.5f,py=y+.5f; f w1=((px-u[0])*(u[5]-u[1])-(u[4]-u[0])*(py-u[1]))/D,w2=((u[2]-u[0])*(py-u[1])-(px-u[0])*(u[3]-u[1]))/D,w0=1-w1-w2; if(w0<-1e-4f||w1<-1e-4f||w2<-1e-4f)continue; size_t o=(size_t)y*W+x; id[o]=t; const f*A=att+3*k*t; for(int i=0;i<k;i++)out[o*k+i]=w0*A[i]+w1*A[k+i]+w2*A[2*k+i]; } } }
static f T3[64][64][64]; static bool ini=false;
static void init(){ if(ini)return; uint32_t s=12345; for(auto&a:T3)for(auto&b:a)for(auto&c:b){ s^=s<<13;s^=s>>17;s^=s<<5; c=(s%200001)/100000.f-1; } ini=true; }
static inline f noise(f x,f y,f z){ int i=(int)floorf(x),j=(int)floorf(y),k=(int)floorf(z); f a=x-i,b=y-j,c=z-k; a=a*a*(3-2*a);b=b*b*(3-2*b);c=c*c*(3-2*c); int I=(i+1)&63,J=(j+1)&63,K=(k+1)&63; i&=63;j&=63;k&=63;
  f p=(T3[i][j][k]*(1-a)+T3[I][j][k]*a)*(1-b)+(T3[i][J][k]*(1-a)+T3[I][J][k]*a)*b,q=(T3[i][j][K]*(1-a)+T3[I][j][K]*a)*(1-b)+(T3[i][J][K]*(1-a)+T3[I][J][K]*a)*b; return p*(1-c)+q*c; }
struct Grid{ const f*g; int n[3]; f lo[3],h; inline bool at(const f*p,f*o)const{ f q[3]; int i[3]; for(int k=0;k<3;k++){ q[k]=(p[k]-lo[k])/h-.5f; if(q[k]<0)q[k]=0; if(q[k]>n[k]-1.001f)q[k]=n[k]-1.001f; i[k]=(int)q[k]; q[k]-=i[k]; } o[0]=o[1]=o[2]=0; for(int a=0;a<2;a++)for(int b=0;b<2;b++)for(int c=0;c<2;c++){ f w=(a?q[0]:1-q[0])*(b?q[1]:1-q[1])*(c?q[2]:1-q[2]); const f*v=g+3*(((size_t)(i[0]+a)*n[1]+i[1]+b)*n[2]+i[2]+c); o[0]+=w*v[0];o[1]+=w*v[1];o[2]+=w*v[2]; } f l=sqrtf(o[0]*o[0]+o[1]*o[1]+o[2]*o[2]); if(l<1e-6f)return false; o[0]/=l;o[1]/=l;o[2]/=l; return true; } };
// streaks: for every point walk the hair both ways and average solid noise. sc[k]: wave length across (m), ln[k]: half length (m). The window leans to the tip side by skew[k], which gives locks a soft start and a clearer end.
X void lic(int n,const f*P,const f*scale,const f*g,const int*gn,const f*lo,f h,int K,const f*sc,const f*ln,const f*skew,int steps,f*out){ init(); Grid G{g,{gn[0],gn[1],gn[2]},{lo[0],lo[1],lo[2]},h};
#pragma omp parallel for schedule(dynamic,2048)
  for(int i=0;i<n;i++){ f s=scale[i]; f mx=0; for(int k=0;k<K;k++)mx=std::max(mx,ln[k]); f dt=mx*s/steps; std::vector<f> A(K,0.f),W(K,0.f); f lv=log2f(s),l0=floorf(lv),fr=lv-l0,b0=powf(2.f,l0),nm=1/sqrtf((1-fr)*(1-fr)+fr*fr); for(int dir=-1;dir<=1;dir+=2){ f p[3]={P[3*i],P[3*i+1],P[3*i+2]}; for(int j=dir<0?0:1;j<=steps;j++){ if(j){ f v[3]; if(!G.at(p,v))break; f m[3]={p[0]+v[0]*dt*.5f*dir,p[1]+v[1]*dt*.5f*dir,p[2]+v[2]*dt*.5f*dir}; if(!G.at(m,v))break; p[0]+=v[0]*dt*dir;p[1]+=v[1]*dt*dir;p[2]+=v[2]*dt*dir; }
        for(int k=0;k<K;k++){ f r=j*dt/(ln[k]*s); if(r>1)continue; f w=.5f+.5f*cosf(3.14159f*r); w*=dir<0?1+skew[k]:1-skew[k]; f q=1/(sc[k]*b0); f v0=noise(p[0]*q+17.3f*k,p[1]*q+5.1f*k,p[2]*q+9.7f*k); q*=.5f; f v1=noise(p[0]*q+17.3f*k,p[1]*q+5.1f*k,p[2]*q+9.7f*k); A[k]+=w*(v0*(1-fr)+v1*fr)*nm; W[k]+=w; } } } for(int k=0;k<K;k++)out[(size_t)i*K+k]=A[k]/std::max(W[k],1e-6f); } }
X void noise3(int n,const f*P,f fr,f off,int oct,f*out){ init();
#pragma omp parallel for schedule(static)
  for(int i=0;i<n;i++){ f s=0,a=1,t=0,q=fr; for(int o=0;o<oct;o++){ s+=a*noise(P[3*i]*q+off,P[3*i+1]*q+off*1.7f,P[3*i+2]*q-off); t+=a; a*=.5f; q*=2.03f; } out[i]=s/t; } }
// fill empty texels from the nearest filled one (jump flooding). id: S*S*, -1 empty -> index of the source texel
X void flood(int W,int H,int*id){ std::vector<int> a(id,id+(size_t)W*H),b(a.size());
#pragma omp parallel for
  for(int64_t i=0;i<(int64_t)a.size();i++)a[i]=a[i]>=0?(int)i:-1;
  for(int st=256;st>=1;st>>=1){
#pragma omp parallel for
    for(int y=0;y<H;y++)for(int x=0;x<W;x++){ int be=-1; f bd=1e18f; for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){ int X_=x+i*st,Y_=y+j*st; if(X_<0||Y_<0||X_>=W||Y_>=H)continue; int s=a[(size_t)Y_*W+X_]; if(s<0)continue; f dx=(f)(s%W-x),dy=(f)(s/W-y),d=dx*dx+dy*dy; if(d<bd){bd=d;be=s;} } b[(size_t)y*W+x]=be; } a.swap(b); } std::copy(a.begin(),a.end(),id); }
// ---- rays against triangles (median split tree)
struct Node{ f lo[3],hi[3]; int a,b; }; struct Tree{ std::vector<Node> n; std::vector<int> id; std::vector<f> v; };
static int mk(Tree&T,std::vector<f>&c,int s,int e){ int k=(int)T.n.size(); T.n.push_back({}); Node N; for(int d=0;d<3;d++){N.lo[d]=1e9f;N.hi[d]=-1e9f;} f cl[3]={1e9f,1e9f,1e9f},ch[3]={-1e9f,-1e9f,-1e9f}; for(int i=s;i<e;i++){ int t=T.id[i]; for(int j=0;j<3;j++)for(int d=0;d<3;d++){ f x=T.v[9*t+3*j+d]; N.lo[d]=std::min(N.lo[d],x);N.hi[d]=std::max(N.hi[d],x);} for(int d=0;d<3;d++){cl[d]=std::min(cl[d],c[3*t+d]);ch[d]=std::max(ch[d],c[3*t+d]);} }
  if(e-s<=4){N.a=-s-1;N.b=e;T.n[k]=N;return k;} int d=0; if(ch[1]-cl[1]>ch[d]-cl[d])d=1; if(ch[2]-cl[2]>ch[d]-cl[d])d=2; int m=(s+e)/2; std::nth_element(T.id.begin()+s,T.id.begin()+m,T.id.begin()+e,[&](int a,int b){return c[3*a+d]<c[3*b+d];}); N.a=mk(T,c,s,m); N.b=mk(T,c,m,e); T.n[k]=N; return k; }
X void*tree(int nt,const f*tv){ Tree*T=new Tree; T->v.assign(tv,tv+9*(size_t)nt); T->id.resize(nt); std::vector<f> c(3*nt); for(int i=0;i<nt;i++){T->id[i]=i; for(int d=0;d<3;d++)c[3*i+d]=(tv[9*i+d]+tv[9*i+3+d]+tv[9*i+6+d])/3;} T->n.reserve(nt); mk(*T,c,0,nt); return T; }
X void tree_free(void*t){ delete (Tree*)t; }
X void rays(void*tp,int n,const f*O,const f*Dv,f tmin,f tmax,f*th,int*hit){ Tree&T=*(Tree*)tp;
#pragma omp parallel for schedule(dynamic,512)
  for(int i=0;i<n;i++){ const f*o=O+3*i,*d=Dv+3*i; f inv[3]={1/(fabsf(d[0])<1e-9f?1e-9f:d[0]),1/(fabsf(d[1])<1e-9f?1e-9f:d[1]),1/(fabsf(d[2])<1e-9f?1e-9f:d[2])}; f best=tmax; int h=-1; int st[64],sp=0; st[sp++]=0; while(sp){ const Node&N=T.n[st[--sp]]; f t0=tmin,t1=best; for(int k=0;k<3;k++){ f a=(N.lo[k]-o[k])*inv[k],b=(N.hi[k]-o[k])*inv[k]; if(a>b)std::swap(a,b); t0=std::max(t0,a);t1=std::min(t1,b);} if(t0>t1)continue;
      if(N.a<0){ for(int q=-N.a-1;q<N.b;q++){ int t=T.id[q]; const f*v=&T.v[9*(size_t)t]; f e1[3]={v[3]-v[0],v[4]-v[1],v[5]-v[2]},e2[3]={v[6]-v[0],v[7]-v[1],v[8]-v[2]},p[3]={d[1]*e2[2]-d[2]*e2[1],d[2]*e2[0]-d[0]*e2[2],d[0]*e2[1]-d[1]*e2[0]}; f D=e1[0]*p[0]+e1[1]*p[1]+e1[2]*p[2]; if(fabsf(D)<1e-14f)continue; f iD=1/D,s[3]={o[0]-v[0],o[1]-v[1],o[2]-v[2]},u=(s[0]*p[0]+s[1]*p[1]+s[2]*p[2])*iD; if(u<0||u>1)continue; f r[3]={s[1]*e1[2]-s[2]*e1[1],s[2]*e1[0]-s[0]*e1[2],s[0]*e1[1]-s[1]*e1[0]},w=(d[0]*r[0]+d[1]*r[1]+d[2]*r[2])*iD; if(w<0||u+w>1)continue; f tt=(e2[0]*r[0]+e2[1]*r[1]+e2[2]*r[2])*iD; if(tt>tmin&&tt<best){best=tt;h=t;} } }
      else { st[sp++]=N.a; st[sp++]=N.b; } } th[i]=best; hit[i]=h; } }
