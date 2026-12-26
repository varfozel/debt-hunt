// geo.cpp : own geometry kernel for the people of Debt Hunt.
// BVH (nearest point, rays, occlusion), distance fields, cloth (small step XPBD with isometric bending), UV raster, noise.
#include <cmath>
#include <cstdint>
#include <cstring>
#include <cstdlib>
#include <vector>
#include <algorithm>
#include <numeric>
#include <omp.h>
#define EX extern "C" __declspec(dllexport)
struct v3{ float x,y,z; };
static inline v3 V(const float*p){ return {p[0],p[1],p[2]}; }
static inline v3 operator+(v3 a,v3 b){ return {a.x+b.x,a.y+b.y,a.z+b.z}; }
static inline v3 operator-(v3 a,v3 b){ return {a.x-b.x,a.y-b.y,a.z-b.z}; }
static inline v3 operator*(v3 a,float s){ return {a.x*s,a.y*s,a.z*s}; }
static inline float dot(v3 a,v3 b){ return a.x*b.x+a.y*b.y+a.z*b.z; }
static inline v3 cross(v3 a,v3 b){ return {a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x}; }
static inline float len(v3 a){ return sqrtf(dot(a,a)); }
static inline v3 nrm(v3 a){ float l=len(a); return l>1e-20f?a*(1/l):v3{0,0,0}; }
// ---------------------------------------------------------------- BVH
struct Bvh{ struct N{ float lo[3],hi[3]; int l,r,a,n; }; std::vector<N> nd; std::vector<int> id; std::vector<v3> tv; std::vector<v3> fn,en,vn; };
static void grow(Bvh::N&n,v3 p){ float q[3]={p.x,p.y,p.z}; for(int k=0;k<3;k++){ if(q[k]<n.lo[k])n.lo[k]=q[k]; if(q[k]>n.hi[k])n.hi[k]=q[k]; } }
EX void* bvh_new(const float*Vt,const int*F,int nt){ Bvh*b=new Bvh; b->id.resize(nt); std::iota(b->id.begin(),b->id.end(),0); std::vector<v3> c(nt),q(3*(size_t)nt);
  for(int i=0;i<nt;i++){ for(int k=0;k<3;k++)q[3*i+k]=V(Vt+3*(size_t)F[3*i+k]); c[i]=(q[3*i]+q[3*i+1]+q[3*i+2])*(1/3.f); }
  b->nd.reserve(nt); struct J{int n,a,e;}; std::vector<J> st; b->nd.push_back({}); st.push_back({0,0,nt});
  while(!st.empty()){ J j=st.back(); st.pop_back(); Bvh::N n; for(int k=0;k<3;k++){n.lo[k]=1e30f;n.hi[k]=-1e30f;} Bvh::N cb=n; for(int i=j.a;i<j.e;i++){ int t=b->id[i]; for(int k=0;k<3;k++)grow(n,q[3*t+k]); grow(cb,c[t]); }
    n.l=n.r=-1; n.a=j.a; n.n=j.e-j.a; if(n.n>4){ int ax=0; float ex=0; for(int k=0;k<3;k++)if(cb.hi[k]-cb.lo[k]>ex){ex=cb.hi[k]-cb.lo[k];ax=k;} float m=(cb.lo[ax]+cb.hi[ax])*.5f; auto g=[&](int t){ return (&c[t].x)[ax]; }; auto it=std::partition(b->id.begin()+j.a,b->id.begin()+j.e,[&](int t){return g(t)<m;}); int s=(int)(it-b->id.begin());
      if(s<=j.a+n.n/16||s>=j.e-n.n/16){ s=j.a+n.n/2; std::nth_element(b->id.begin()+j.a,b->id.begin()+s,b->id.begin()+j.e,[&](int x,int y){return g(x)<g(y);}); }
      n.l=(int)b->nd.size(); n.r=n.l+1; b->nd.push_back({}); b->nd.push_back({}); st.push_back({n.l,j.a,s}); st.push_back({n.r,s,j.e}); } b->nd[j.n]=n; }
  b->tv.resize(3*(size_t)nt); for(int i=0;i<nt;i++)for(int k=0;k<3;k++)b->tv[3*i+k]=q[3*b->id[i]+k]; return b; }
EX void bvh_del(void*b){ delete (Bvh*)b; }
// closest point on a triangle; feat: 0 face, 1..3 vertex, 4..6 edge ab bc ca
static float ptri(v3 p,v3 a,v3 b,v3 c,float*w,int*feat){ v3 ab=b-a,ac=c-a,ap=p-a; float d1=dot(ab,ap),d2=dot(ac,ap); auto R=[&](float u,float v,float t,int f){ w[0]=u;w[1]=v;w[2]=t;*feat=f; v3 q=a*u+b*v+c*t-p; return dot(q,q); };
  if(d1<=0&&d2<=0)return R(1,0,0,1); v3 bp=p-b; float d3=dot(ab,bp),d4=dot(ac,bp); if(d3>=0&&d4<=d3)return R(0,1,0,2); float vc=d1*d4-d3*d2; if(vc<=0&&d1>=0&&d3<=0){ float v=d1/(d1-d3); return R(1-v,v,0,4); }
  v3 cp=p-c; float d5=dot(ab,cp),d6=dot(ac,cp); if(d6>=0&&d5<=d6)return R(0,0,1,3); float vb=d5*d2-d1*d6; if(vb<=0&&d2>=0&&d6<=0){ float v=d2/(d2-d6); return R(1-v,0,v,6); }
  float va=d3*d6-d5*d4; if(va<=0&&(d4-d3)>=0&&(d5-d6)>=0){ float v=(d4-d3)/((d4-d3)+(d5-d6)); return R(0,1-v,v,5); } float t=1/(va+vb+vc); return R(1-vb*t-vc*t,vb*t,vc*t,0); }
static inline float bdist(const Bvh::N&n,v3 p){ float q[3]={p.x,p.y,p.z},d=0; for(int k=0;k<3;k++){ float e=std::max(std::max(n.lo[k]-q[k],q[k]-n.hi[k]),0.f); d+=e*e; } return d; }
static float nearest(const Bvh*b,v3 p,float best,int*tri,float*w,int*feat){ int st[96],sp=0; float sd[96]; st[0]=0; sd[0]=bdist(b->nd[0],p); sp=1; *tri=-1; while(sp){ sp--; if(sd[sp]>=best)continue; const auto&n=b->nd[st[sp]]; if(n.l<0){ for(int i=n.a;i<n.a+n.n;i++){ float u[3];int f; float d=ptri(p,b->tv[3*i],b->tv[3*i+1],b->tv[3*i+2],u,&f); if(d<best){best=d;*tri=b->id[i];w[0]=u[0];w[1]=u[1];w[2]=u[2];*feat=f;} } } else { float dl=bdist(b->nd[n.l],p),dr=bdist(b->nd[n.r],p); int a=n.l,c=n.r; if(dl<dr){std::swap(dl,dr);std::swap(a,c);} if(dl<best){st[sp]=a;sd[sp++]=dl;} if(dr<best){st[sp]=c;sd[sp++]=dr;} } } return best; }
EX void bvh_near(void*h,const float*P,int n,float maxd,int*tri,float*bary,float*dist){ Bvh*b=(Bvh*)h;
#pragma omp parallel for schedule(dynamic,512)
  for(int i=0;i<n;i++){ int f; float d=nearest(b,V(P+3*(size_t)i),maxd*maxd,tri+i,bary+3*(size_t)i,&f); dist[i]=sqrtf(d); } }
static bool slab(const Bvh::N&n,const float*o,const float*iv,float tm,float*t0){ float a=0,z=tm; for(int k=0;k<3;k++){ float x=(n.lo[k]-o[k])*iv[k],y=(n.hi[k]-o[k])*iv[k]; if(x>y)std::swap(x,y); a=std::max(a,x); z=std::min(z,y); } *t0=a; return a<=z*1.00001f+1e-7f; }
static float shoot(const Bvh*b,v3 o,v3 d,float tmin,float best,int*tri,float*bu,float*bv,bool any){ float oo[3]={o.x,o.y,o.z},iv[3]={1/(fabsf(d.x)<1e-9f?1e-9f:d.x),1/(fabsf(d.y)<1e-9f?1e-9f:d.y),1/(fabsf(d.z)<1e-9f?1e-9f:d.z)}; int st[96],sp=1; st[0]=0; float t0; while(sp){ const auto&n=b->nd[st[--sp]]; if(!slab(n,oo,iv,best,&t0))continue; if(n.l<0){ for(int i=n.a;i<n.a+n.n;i++){ v3 a=b->tv[3*i],e1=b->tv[3*i+1]-a,e2=b->tv[3*i+2]-a,h=cross(d,e2); float D=dot(e1,h); if(fabsf(D)<1e-16f)continue; float f=1/D; v3 s=o-a; float u=f*dot(s,h); if(u<0||u>1)continue; v3 q=cross(s,e1); float v=f*dot(d,q); if(v<0||u+v>1)continue; float t=f*dot(e2,q); if(t>tmin&&t<best){ best=t; if(tri){*tri=b->id[i];*bu=u;*bv=v;} if(any)return best; } } } else { float ta,tb; bool A=slab(b->nd[n.l],oo,iv,best,&ta),B=slab(b->nd[n.r],oo,iv,best,&tb); if(A&&B){ if(ta<tb){st[sp++]=n.r;st[sp++]=n.l;}else{st[sp++]=n.l;st[sp++]=n.r;} } else if(A)st[sp++]=n.l; else if(B)st[sp++]=n.r; } } return best; }
EX void bvh_ray(void*h,const float*O,const float*D,int n,float tmin,float tmax,float*t,int*tri,float*bary){ Bvh*b=(Bvh*)h;
#pragma omp parallel for schedule(dynamic,512)
  for(int i=0;i<n;i++){ tri[i]=-1; float u=0,v=0; t[i]=shoot(b,V(O+3*(size_t)i),V(D+3*(size_t)i),tmin,tmax,tri+i,&u,&v,false); bary[3*(size_t)i]=1-u-v; bary[3*(size_t)i+1]=u; bary[3*(size_t)i+2]=v; } }
static inline uint32_t hsh(uint32_t a){ a^=a>>16; a*=0x7feb352d; a^=a>>15; a*=0x846ca68b; a^=a>>16; return a; }
// cosine weighted occlusion with soft distance falloff: 1 open, 0 closed
EX void bvh_ao(void*h,const float*P,const float*N,int n,int R,float dist,float bias,float*out){ Bvh*b=(Bvh*)h;
#pragma omp parallel for schedule(dynamic,256)
  for(int i=0;i<n;i++){ v3 nn=nrm(V(N+3*(size_t)i)),p=V(P+3*(size_t)i)+nn*bias; v3 t=fabsf(nn.z)<.9f?v3{0,0,1}:v3{1,0,0}; t=nrm(cross(t,nn)); v3 u=cross(nn,t); float rot=(hsh(i)&0xffff)/65536.f*6.2831853f,o=0; for(int r=0;r<R;r++){ float z=(r+.5f)/R,ph=r*2.3999632f+rot,s=sqrtf(z),c=sqrtf(1-z); v3 d=t*(cosf(ph)*s)+u*(sinf(ph)*s)+nn*c; float q=shoot(b,p,d,1e-5f,dist,0,0,0,false); o+=q>=dist?1:sqrtf(q/dist); } out[i]=o/R; } }
// signed distance on a grid (closed outward meshes): sign from angle weighted pseudo normals
EX void mesh_sdf(const float*Vt,int nv,const int*F,int nt,const float*org,float h,const int*dim,float*out){ Bvh*b=(Bvh*)bvh_new(Vt,F,nt); std::vector<v3> fn(nt),vn(nv,v3{0,0,0}); struct E{int a,b,t;}; std::vector<E> es(3*(size_t)nt);
  for(int i=0;i<nt;i++){ v3 p[3]; for(int k=0;k<3;k++)p[k]=V(Vt+3*(size_t)F[3*i+k]); fn[i]=nrm(cross(p[1]-p[0],p[2]-p[0])); for(int k=0;k<3;k++){ v3 a=nrm(p[(k+1)%3]-p[k]),c=nrm(p[(k+2)%3]-p[k]); float an=acosf(std::min(1.f,std::max(-1.f,dot(a,c)))); int q=F[3*i+k]; vn[q]=vn[q]+fn[i]*an; int x=F[3*i+k],y=F[3*i+(k+1)%3]; es[3*(size_t)i+k]={std::min(x,y),std::max(x,y),3*i+k}; } }
  std::sort(es.begin(),es.end(),[](const E&x,const E&y){return x.a!=y.a?x.a<y.a:x.b<y.b;}); std::vector<v3> en(3*(size_t)nt); for(size_t i=0;i<es.size();){ size_t j=i; v3 s={0,0,0}; while(j<es.size()&&es[j].a==es[i].a&&es[j].b==es[i].b){ s=s+fn[es[j].t/3]; j++; } for(size_t k=i;k<j;k++)en[es[k].t]=s; i=j; }
  auto ev=[&](v3 p,float bd){ int t,f; float w[3]; float d=nearest(b,p,bd*bd,&t,w,&f); if(t<0)d=nearest(b,p,1e12f,&t,w,&f); v3 q={0,0,0}; for(int k=0;k<3;k++)q=q+V(Vt+3*(size_t)F[3*t+k])*w[k]; v3 nn=f==0?fn[t]:f<4?vn[F[3*t+f-1]]:en[3*t+f-4]; float r=sqrtf(d); return dot(p-q,nn)<0?-r:r; };
  const int K=4; int cd[3]; for(int k=0;k<3;k++)cd[k]=(dim[k]-1)/K+2; std::vector<float> cg((size_t)cd[0]*cd[1]*cd[2]); // coarse nodes exact, fine nodes only near the surface
#pragma omp parallel for schedule(dynamic,1)
  for(int z=0;z<cd[2];z++)for(int y=0;y<cd[1];y++){ float last=1e9f; for(int x=0;x<cd[0];x++){ v3 p={org[0]+x*h*K,org[1]+y*h*K,org[2]+z*h*K}; float d=ev(p,last<1e8f?last+h*K*1.01f:1e6f); last=fabsf(d); cg[((size_t)z*cd[1]+y)*cd[0]+x]=d; } }
#pragma omp parallel for schedule(dynamic,1)
  for(int z=0;z<dim[2];z++)for(int y=0;y<dim[1];y++){ float last=1e9f; int cz=z/K,cy=y/K; float fz=(z%K)/(float)K,fy=(y%K)/(float)K; for(int x=0;x<dim[0];x++){ int cx=x/K; float fx=(x%K)/(float)K; auto g=[&](int k,int j,int i){ return cg[((size_t)(cz+k)*cd[1]+cy+j)*cd[0]+cx+i]; };
    float d=((g(0,0,0)*(1-fx)+g(0,0,1)*fx)*(1-fy)+(g(0,1,0)*(1-fx)+g(0,1,1)*fx)*fy)*(1-fz)+((g(1,0,0)*(1-fx)+g(1,0,1)*fx)*(1-fy)+(g(1,1,0)*(1-fx)+g(1,1,1)*fx)*fy)*fz;
    if(fabsf(d)<h*K*2.2f){ v3 p={org[0]+x*h,org[1]+y*h,org[2]+z*h}; d=ev(p,last<1e8f?last+h*1.01f:1e6f); last=fabsf(d); } else last=1e9f; out[((size_t)z*dim[1]+y)*dim[0]+x]=d; } } bvh_del(b); }
// ---------------------------------------------------------------- noise
static float hf(int x,int y,int z,int s){ return (hsh((uint32_t)x*73856093u^(uint32_t)y*19349663u^(uint32_t)z*83492791u^(uint32_t)s*2654435761u)&0xffffff)/16777215.f; }
static float vnoise(const float*p,float f,int s){ float t[3];int i[3]; for(int k=0;k<3;k++){ float g=p[k]*f; i[k]=(int)floorf(g); t[k]=g-i[k]; } float r=0; float u[3]; for(int k=0;k<3;k++)u[k]=t[k]*t[k]*t[k]*(t[k]*(t[k]*6-15)+10); for(int a=0;a<2;a++)for(int b=0;b<2;b++)for(int c=0;c<2;c++){ float gx=hf(i[0]+a,i[1]+b,i[2]+c,s)*2-1,gy=hf(i[0]+a,i[1]+b,i[2]+c,s+101)*2-1,gz=hf(i[0]+a,i[1]+b,i[2]+c,s+202)*2-1; r+=(gx*(t[0]-a)+gy*(t[1]-b)+gz*(t[2]-c))*(a?u[0]:1-u[0])*(b?u[1]:1-u[1])*(c?u[2]:1-u[2]); } return r*1.6f; }
EX void fbm(const float*P,int n,float f,int oct,float gain,int seed,float*out){
#pragma omp parallel for schedule(static)
  for(int i=0;i<n;i++){ float a=1,r=0,s=0,g=f; for(int k=0;k<oct;k++){ r+=a*vnoise(P+3*(size_t)i,g,seed+7*k); s+=a; a*=gain; g*=2.03f; } out[i]=r/s; } }
// cellular: out 0 = distance to the nearest point, 1 = second minus first (cell borders), 2 = random value of the cell
EX void cells(const float*P,int n,float f,int seed,float jit,float*out){
#pragma omp parallel for schedule(static)
  for(int q=0;q<n;q++){ const float*p=P+3*(size_t)q; float g[3];int i[3]; for(int k=0;k<3;k++){g[k]=p[k]*f;i[k]=(int)floorf(g[k]);} float a=99,b=99,id=0; for(int x=-1;x<2;x++)for(int y=-1;y<2;y++)for(int z=-1;z<2;z++){ int X=i[0]+x,Y=i[1]+y,Z=i[2]+z; float dx=X+.5f+jit*(hf(X,Y,Z,seed)-.5f)-g[0],dy=Y+.5f+jit*(hf(X,Y,Z,seed+1)-.5f)-g[1],dz=Z+.5f+jit*(hf(X,Y,Z,seed+2)-.5f)-g[2],d=dx*dx+dy*dy+dz*dz; if(d<a){b=a;a=d;id=hf(X,Y,Z,seed+3);}else if(d<b)b=d; } a=sqrtf(a);b=sqrtf(b); out[3*(size_t)q]=a;out[3*(size_t)q+1]=b-a;out[3*(size_t)q+2]=id; } }
// ---------------------------------------------------------------- UV raster: per texel triangle and barycentrics (texel centres, v up = row 0 at the bottom)
EX void raster(const float*uv,int nt,int W,int H,int*tri,float*bary){ int S=(H+31)/32; std::vector<std::vector<int>> bin(S); for(int i=0;i<nt;i++){ const float*u=uv+6*(size_t)i; float a=std::min(u[1],std::min(u[3],u[5]))*H-1,z=std::max(u[1],std::max(u[3],u[5]))*H+1; int p=std::max(0,(int)a/32),q=std::min(S-1,(int)z/32); for(int k=p;k<=q;k++)bin[k].push_back(i); }
#pragma omp parallel for schedule(dynamic,1)
  for(int s=0;s<S;s++)for(int i:bin[s]){ const float*u=uv+6*(size_t)i; double ax=u[0]*W,ay=u[1]*H,bx=u[2]*W,by=u[3]*H,cx=u[4]*W,cy=u[5]*H,A=(bx-ax)*(cy-ay)-(cx-ax)*(by-ay); if(fabs(A)<1e-12)continue; int x0=std::max(0,(int)floor(std::min(ax,std::min(bx,cx))-.5)),x1=std::min(W-1,(int)ceil(std::max(ax,std::max(bx,cx))-.5)),y0=std::max(32*s,(int)floor(std::min(ay,std::min(by,cy))-.5)),y1=std::min(std::min(H,32*s+32)-1,(int)ceil(std::max(ay,std::max(by,cy))-.5));
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){ double X=x+.5,Y=y+.5,w1=((X-ax)*(cy-ay)-(cx-ax)*(Y-ay))/A,w2=((bx-ax)*(Y-ay)-(X-ax)*(by-ay))/A,w0=1-w1-w2; if(w0<-1e-7||w1<-1e-7||w2<-1e-7)continue; size_t q=(size_t)y*W+x; tri[q]=i; bary[3*q]=(float)w0; bary[3*q+1]=(float)w1; bary[3*q+2]=(float)w2; } } }
// ---------------------------------------------------------------- greedy colouring of constraints with k vertices each
EX int colour(int nc,int k,const int*ix,int nv,int*col){ std::vector<uint64_t> a(nv,0),b(nv,0); int mx=0; for(int i=0;i<nc;i++){ uint64_t u=0,w=0; for(int j=0;j<k;j++){u|=a[ix[(size_t)i*k+j]];w|=b[ix[(size_t)i*k+j]];} int c=0; while(c<64&&(u>>c&1))c++; if(c==64){ while(c<128&&(w>>(c-64)&1))c++; } for(int j=0;j<k;j++){ if(c<64)a[ix[(size_t)i*k+j]]|=1ull<<c; else b[ix[(size_t)i*k+j]]|=1ull<<(c-64); } col[i]=c; mx=std::max(mx,c+1); } return mx; }
// ---------------------------------------------------------------- cloth
struct Sdf{ const float*d; int nx,ny,nz; float ox,oy,oz,h; };
static inline float samp(const Sdf&s,v3 p,v3*g){ float x=(p.x-s.ox)/s.h,y=(p.y-s.oy)/s.h,z=(p.z-s.oz)/s.h; if(!(x>=0&&y>=0&&z>=0&&x<s.nx-1.001f&&y<s.ny-1.001f&&z<s.nz-1.001f)){ *g={0,0,0}; return 1e3f; } int i=(int)x,j=(int)y,k=(int)z; float fx=x-i,fy=y-j,fz=z-k; const float*q=s.d+((size_t)k*s.ny+j)*s.nx+i; size_t Y=s.nx,Z=(size_t)s.nx*s.ny; float a=q[0],b=q[1],c=q[Y],d=q[Y+1],e=q[Z],f=q[Z+1],u=q[Z+Y],w=q[Z+Y+1];
  float x00=a+(b-a)*fx,x10=c+(d-c)*fx,x01=e+(f-e)*fx,x11=u+(w-u)*fx,y0=x00+(x10-x00)*fy,y1=x01+(x11-x01)*fy; g->z=y1-y0; g->y=(x10-x00)*(1-fz)+(x11-x01)*fz; g->x=((b-a)*(1-fy)+(d-c)*fy)*(1-fz)+((f-e)*(1-fy)+(w-u)*fy)*fz; return y0+(y1-y0)*fz; }
struct Cloth{ int nv; float*x; float*v; const float*w; int ne; const int*e; const float*el,*ec; int nec; const int*eco; int nb; const int*b; const float*bk,*bc,*b0; int nbc; const int*bco;
  int ns; const float*sd[4]; int sdim[12]; float sorg[12]; float sh[4]; const float*thick,*band; float mu; int blend; /* 1: sd[0] -> sd[1] over the run */
  float dself; const int*exs,*ex; int every; float gz,damp,dt; int sub,frames; const float*tgt,*tk; const float*press; int nf; const int*f; float vmax; const float*el2; /* second rest length: blended over the run */ float mus; const float*xf0,*xf1; /* per vertex 3x4 world -> field space, blended over the run: the body moves, the field does not */ };
EX int cloth_size(){ return (int)sizeof(Cloth); }
EX float cloth(Cloth*c){ int N=c->nv; struct P4{float x,y,z,w;}; std::vector<P4> x(N),p(N),v(N); for(int i=0;i<N;i++){ x[i]={c->x[3*i],c->x[3*i+1],c->x[3*i+2],c->w[i]}; v[i]={c->v[3*i],c->v[3*i+1],c->v[3*i+2],0}; } Sdf S[4]; for(int i=0;i<c->ns;i++)S[i]={c->sd[i],c->sdim[3*i],c->sdim[3*i+1],c->sdim[3*i+2],c->sorg[3*i],c->sorg[3*i+1],c->sorg[3*i+2],c->sh[i]};
  const int K=24; std::vector<int> nb,nn; std::vector<P4> dx; bool self=c->dself>0; if(self){ nb.resize((size_t)N*K); nn.assign(N,0); dx.resize(N); } int HB=1; while(HB<2*N)HB<<=1; std::vector<int> hs(HB+1),hc(N),hi(N); std::vector<v3> an(N,v3{0,0,0}); float dt=c->dt,dt2=1/(dt*dt),keep=expf(-c->damp*dt),D=c->dself; float moved=0; int T=0,TT=c->frames*c->sub;
  for(int fr=0;fr<c->frames;fr++){
    if(c->press){ std::fill(an.begin(),an.end(),v3{0,0,0}); for(int i=0;i<c->nf;i++){ int a=c->f[3*i],b=c->f[3*i+1],d=c->f[3*i+2]; v3 A={x[a].x,x[a].y,x[a].z},B={x[b].x,x[b].y,x[b].z},C={x[d].x,x[d].y,x[d].z}; v3 n=cross(B-A,C-A)*(1/6.f); an[a]=an[a]+n; an[b]=an[b]+n; an[d]=an[d]+n; } }
    for(int s=0;s<c->sub;s++,T++){ float tt=TT>1?(float)T/(TT-1):1;
      if(self&&T%c->every==0){ float cs=1/(D*1.5f); auto hk=[&](int a,int b,int d){ return hsh((uint32_t)a*73856093u^(uint32_t)b*19349663u^(uint32_t)d*83492791u)&(HB-1); }; std::fill(hs.begin(),hs.end(),0); for(int i=0;i<N;i++){ int h=hk((int)floorf(x[i].x*cs),(int)floorf(x[i].y*cs),(int)floorf(x[i].z*cs)); hc[i]=h; hs[h+1]++; } for(int i=0;i<HB;i++)hs[i+1]+=hs[i]; std::vector<int> cur(hs.begin(),hs.end()-1); for(int i=0;i<N;i++)hi[cur[hc[i]]++]=i; float R2=D*1.5f; R2*=R2;
#pragma omp parallel for schedule(dynamic,1024)
        for(int i=0;i<N;i++){ int m=0; P4 q=x[i]; int a=(int)floorf(q.x*cs),b=(int)floorf(q.y*cs),d=(int)floorf(q.z*cs); uint32_t seen[27]; int ns=0; for(int A=-1;A<2;A++)for(int B=-1;B<2;B++)for(int C=-1;C<2;C++){ uint32_t h=hk(a+A,b+B,d+C); bool dup=false; for(int k=0;k<ns;k++)if(seen[k]==h)dup=true; if(dup)continue; seen[ns++]=h; for(int k=hs[h];k<hs[h+1];k++){ int j=hi[k]; if(j==i)continue; float ux=x[j].x-q.x,uy=x[j].y-q.y,uz=x[j].z-q.z; if(ux*ux+uy*uy+uz*uz>R2)continue; bool z=false; for(int l=c->exs[i];l<c->exs[i+1];l++)if(c->ex[l]==j){z=true;break;} if(z)continue; if(m<K)nb[(size_t)i*K+m++]=j; } } nn[i]=m; } }
#pragma omp parallel
      {
#pragma omp for schedule(static)
      for(int i=0;i<N;i++){ p[i]=x[i]; if(x[i].w==0)continue; v3 a={v[i].x,v[i].y,v[i].z+c->gz*dt}; if(c->press)a=a+an[i]*(c->press[i]*x[i].w*dt); float l=len(a); if(l>c->vmax)a=a*(c->vmax/l); x[i].x+=a.x*dt; x[i].y+=a.y*dt; x[i].z+=a.z*dt; }
      if(c->tgt){
#pragma omp for schedule(static)
        for(int i=0;i<N;i++){ float k=c->tk[i]; if(k<=0||x[i].w==0)continue; x[i].x+=(c->tgt[3*i]-x[i].x)*k; x[i].y+=(c->tgt[3*i+1]-x[i].y)*k; x[i].z+=(c->tgt[3*i+2]-x[i].z)*k; } }
      for(int q=0;q<c->nec;q++){
#pragma omp for schedule(static)
        for(int i=c->eco[q];i<c->eco[q+1];i++){ P4&a=x[c->e[2*i]],&b=x[c->e[2*i+1]]; float sw=a.w+b.w; if(sw==0)continue; float ux=a.x-b.x,uy=a.y-b.y,uz=a.z-b.z,l=sqrtf(ux*ux+uy*uy+uz*uz)+1e-12f; float L=c->el2?c->el[i]+(c->el2[i]-c->el[i])*tt:c->el[i]; float la=-(l-L)/(sw+c->ec[i]*dt2)/l; float A=la*a.w,B=la*b.w; a.x+=ux*A;a.y+=uy*A;a.z+=uz*A; b.x-=ux*B;b.y-=uy*B;b.z-=uz*B; } }
      for(int q=0;q<c->nbc;q++){
#pragma omp for schedule(static)
        for(int i=c->bco[q];i<c->bco[q+1];i++){ const int*I=c->b+4*(size_t)i; const float*k=c->bk+4*(size_t)i; P4&a=x[I[0]],&b=x[I[1]],&d=x[I[2]],&e=x[I[3]]; float bx=k[0]*a.x+k[1]*b.x+k[2]*d.x+k[3]*e.x,by=k[0]*a.y+k[1]*b.y+k[2]*d.y+k[3]*e.y,bz=k[0]*a.z+k[1]*b.z+k[2]*d.z+k[3]*e.z; if(c->b0&&c->b0[i]!=0){ v3 A={a.x,a.y,a.z},B={b.x,b.y,b.z},C={d.x,d.y,d.z},E={e.x,e.y,e.z}; v3 n=nrm(cross(B-A,C-A)+cross(E-A,B-A)); bx-=n.x*c->b0[i];by-=n.y*c->b0[i];bz-=n.z*c->b0[i]; }
          float sw=a.w*k[0]*k[0]+b.w*k[1]*k[1]+d.w*k[2]*k[2]+e.w*k[3]*k[3]; if(sw==0)continue; float la=-1/(sw+c->bc[i]*dt2); float s0=la*a.w*k[0],s1=la*b.w*k[1],s2=la*d.w*k[2],s3=la*e.w*k[3]; a.x+=bx*s0;a.y+=by*s0;a.z+=bz*s0; b.x+=bx*s1;b.y+=by*s1;b.z+=bz*s1; d.x+=bx*s2;d.y+=by*s2;d.z+=bz*s2; e.x+=bx*s3;e.y+=by*s3;e.z+=bz*s3; } }
      if(self){
#pragma omp for schedule(static)
        for(int i=0;i<N;i++){ float cx=0,cy=0,cz=0; int m=0; for(int k=0;k<nn[i];k++){ int j=nb[(size_t)i*K+k]; float ux=x[i].x-x[j].x,uy=x[i].y-x[j].y,uz=x[i].z-x[j].z,l2=ux*ux+uy*uy+uz*uz; if(l2>=D*D)continue; float l=sqrtf(l2)+1e-9f,sw=x[i].w+x[j].w; if(sw==0)continue; float q=(D-l)/l*x[i].w/sw; cx+=ux*q;cy+=uy*q;cz+=uz*q; if(c->mus>0){ float rx=(x[i].x-p[i].x)-(x[j].x-p[j].x),ry=(x[i].y-p[i].y)-(x[j].y-p[j].y),rz=(x[i].z-p[i].z)-(x[j].z-p[j].z); float g=c->mus*x[i].w/sw; cx-=rx*g;cy-=ry*g;cz-=rz*g; } m++; } float g=m?1.3f/(m+.3f):0; dx[i]={cx*g,cy*g,cz*g,0}; }
#pragma omp for schedule(static)
        for(int i=0;i<N;i++){ x[i].x+=dx[i].x;x[i].y+=dx[i].y;x[i].z+=dx[i].z; } }
#pragma omp for schedule(static)
      for(int i=0;i<N;i++){ if(x[i].w==0)continue; float M[12]; bool mv=c->xf0!=0; if(mv)for(int k=0;k<12;k++)M[k]=c->xf0[12*(size_t)i+k]+(c->xf1[12*(size_t)i+k]-c->xf0[12*(size_t)i+k])*tt;
        for(int q=0;q<(c->blend?1:c->ns);q++){ v3 g,P={x[i].x,x[i].y,x[i].z},Y=P; if(mv)Y={M[0]*P.x+M[1]*P.y+M[2]*P.z+M[3],M[4]*P.x+M[5]*P.y+M[6]*P.z+M[7],M[8]*P.x+M[9]*P.y+M[10]*P.z+M[11]}; float d=samp(S[q],Y,&g); if(c->blend){ v3 g2; float d2=samp(S[1],Y,&g2); d+=(d2-d)*tt; g=g+(g2-g)*tt; } float th=c->thick[i],bd=c->band?c->band[i]:-1; if(q>0){bd=-1;} if(d>=th&&!(bd>=0&&d>bd))continue; if(mv)g={M[0]*g.x+M[4]*g.y+M[8]*g.z,M[1]*g.x+M[5]*g.y+M[9]*g.z,M[2]*g.x+M[6]*g.y+M[10]*g.z}; g=nrm(g); float pen=d<th?th-d:(bd-d)*.35f; P=P+g*pen; if(d<th){ v3 m={P.x-p[i].x,P.y-p[i].y,P.z-p[i].z}; if(mv){ /* friction against the moving skin: where the same body point was one step ago */ float dtt=TT>1?1.f/(TT-1):0; v3 U={0,0,0}; for(int k=0;k<3;k++){ float e=0; const float*A=c->xf0+12*(size_t)i,*B=c->xf1+12*(size_t)i; e=((B[4*k]-A[4*k])*P.x+(B[4*k+1]-A[4*k+1])*P.y+(B[4*k+2]-A[4*k+2])*P.z+(B[4*k+3]-A[4*k+3]))*dtt; (&U.x)[k]=e; } v3 w={M[0]*U.x+M[4]*U.y+M[8]*U.z,M[1]*U.x+M[5]*U.y+M[9]*U.z,M[2]*U.x+M[6]*U.y+M[10]*U.z}; m=m+w; } v3 t=m-g*dot(m,g); float l=len(t),mx=c->mu*pen; if(l>1e-12f)P=P-t*(l<=mx?1.f:mx/l); } x[i].x=P.x;x[i].y=P.y;x[i].z=P.z; } }
#pragma omp for schedule(static)
      for(int i=0;i<N;i++){ v[i].x=(x[i].x-p[i].x)/dt*keep; v[i].y=(x[i].y-p[i].y)/dt*keep; v[i].z=(x[i].z-p[i].z)/dt*keep; }
      } } }
  double m=0; for(int i=0;i<N;i++){ c->x[3*i]=x[i].x;c->x[3*i+1]=x[i].y;c->x[3*i+2]=x[i].z; c->v[3*i]=v[i].x;c->v[3*i+1]=v[i].y;c->v[3*i+2]=v[i].z; m+=v[i].x*v[i].x+v[i].y*v[i].y+v[i].z*v[i].z; } return (float)sqrt(m/N); }
