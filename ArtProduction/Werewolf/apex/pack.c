// Free-form island packer on a bit grid: every island tries many rotations, takes the lowest free spot.
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <stdint.h>
#include <dispatch/dispatch.h>
typedef struct { int w,h,wd; uint64_t*b; float ox,oy; } Mask;
static void setb(Mask*m,int x,int y){ if(x<0||y<0||x>=m->w||y>=m->h)return; m->b[(size_t)y*m->wd+(x>>6)]|=1ull<<(x&63); }
// tri: n*3*2 in grid units before rotation
static Mask raster(const float*t,int n,float s,float a,int M){ float ca=cosf(a)*s,sa=sinf(a)*s,x0=1e9,y0=1e9,x1=-1e9,y1=-1e9; float*p=malloc(sizeof(float)*n*6); for(int i=0;i<n*3;i++){ float x=t[2*i]*ca-t[2*i+1]*sa,y=t[2*i]*sa+t[2*i+1]*ca; p[2*i]=x;p[2*i+1]=y; x0=fminf(x0,x);y0=fminf(y0,y);x1=fmaxf(x1,x);y1=fmaxf(y1,y); }
  Mask m; m.ox=x0-M;m.oy=y0-M; m.w=(int)ceilf(x1-x0)+2*M+1; m.h=(int)ceilf(y1-y0)+2*M+1; m.wd=(m.w+63)/64+1; Mask r=m; r.b=calloc((size_t)r.h*r.wd,8); m.b=calloc((size_t)m.h*m.wd,8);
  for(int i=0;i<n;i++){ float q[6]; for(int k=0;k<3;k++){q[2*k]=p[6*i+2*k]-m.ox;q[2*k+1]=p[6*i+2*k+1]-m.oy;} for(int k=0;k<3;k++){ float ax=q[2*k],ay=q[2*k+1],bx=q[(2*k+2)%6],by=q[(2*k+3)%6]; int c=(int)(hypotf(bx-ax,by-ay)*2)+1; for(int j=0;j<=c;j++){float u=(float)j/c; setb(&r,(int)(ax+(bx-ax)*u),(int)(ay+(by-ay)*u));} }
    int yy0=(int)floorf(fminf(q[1],fminf(q[3],q[5]))),yy1=(int)ceilf(fmaxf(q[1],fmaxf(q[3],q[5]))); for(int y=yy0;y<=yy1;y++){ float Y=y+.5f,l=1e9,h=-1e9; for(int k=0;k<3;k++){ float ax=q[2*k],ay=q[2*k+1],bx=q[(2*k+2)%6],by=q[(2*k+3)%6]; if((ay<=Y)!=(by<=Y)){float X=ax+(bx-ax)*(Y-ay)/(by-ay); l=fminf(l,X);h=fmaxf(h,X);} } for(int x=(int)l;x<=(int)h&&l<1e8;x++)setb(&r,x,y); } }
  for(int y=0;y<r.h;y++)for(int x=0;x<r.w;x++)if(r.b[(size_t)y*r.wd+(x>>6)]>>(x&63)&1)for(int j=-M;j<=M;j++)for(int i=-M;i<=M;i++)if(i*i+j*j<=M*M+1)setb(&m,x+i,y+j);
  free(r.b);free(p);return m; }
static int hit(const uint64_t*occ,int W,const Mask*m,int x,int y){ int s=x&63,o=x>>6; for(int j=0;j<m->h;j++){ const uint64_t*a=occ+(size_t)(y+j)*W+o,*b=m->b+(size_t)j*m->wd; if(s==0){for(int k=0;k<m->wd-1;k++)if(a[k]&b[k])return 1;} else for(int k=0;k<m->wd;k++){ uint64_t v=(b[k]<<s)|(k?b[k-1]>>(64-s):0); if(v&a[k])return 1; } } return 0; }
// returns 1 when everything fits. out per island: angle, tx, ty (grid units)
int pack(const float*tri,const int*off,int n,const int*order,float s,int N,int M,int R,float*out){ int W=N/64+3; uint64_t*occ=calloc((size_t)(N+1)*W,8); int ok=1;
  for(int q=0;q<n&&ok;q++){ int id=order[q]; int nt=off[id+1]-off[id]; const float*t=tri+6*(size_t)off[id]; int*bx=malloc(sizeof(int)*R),*by=malloc(sizeof(int)*R); Mask*ms=malloc(sizeof(Mask)*R); __block int best=1<<30;
    dispatch_apply(R,dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^(size_t r){ ms[r]=raster(t,nt,s,6.2831853f*r/R,M); Mask*m=ms+r; by[r]=-1; if(m->w>N||m->h>N)return; for(int y=0;y+m->h<=N;y++){ if(y+m->h>best)break; for(int x=0;x+m->w<=N;x++) if(!hit(occ,W,m,x,y)){ by[r]=y;bx[r]=x; int tp=y+m->h; if(tp<best)best=tp; return; } } });
    int br=-1; long long bs=1ll<<60; for(int r=0;r<R;r++)if(by[r]>=0){ long long c=(long long)(by[r]+ms[r].h)*4096+bx[r]+ms[r].w; if(c<bs){bs=c;br=r;} }
    if(br<0)ok=0; else { Mask*m=ms+br; int x=bx[br],y=by[br],sh=x&63,o=x>>6; for(int j=0;j<m->h;j++)for(int k=0;k<m->wd;k++){ uint64_t v=(m->b[(size_t)j*m->wd+k]<<sh)|((sh&&k)?m->b[(size_t)j*m->wd+k-1]>>(64-sh):0); occ[(size_t)(y+j)*W+o+k]|=v; } out[3*id]=6.2831853f*br/R; out[3*id+1]=x-m->ox; out[3*id+2]=y-m->oy; }
    for(int r=0;r<R;r++)free(ms[r].b); free(ms);free(bx);free(by); } free(occ); return ok; }
