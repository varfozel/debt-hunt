// Signed distance evaluator for lofted tubes and ellipsoids with smooth boolean groups. Threaded with GCD.
#include <math.h>
#include <stdlib.h>
#include <dispatch/dispatch.h>
typedef struct { float p[3],a[3],b[3],ra,ru,rd; } Node;
typedef struct { int kind,op,grp,n,off; float k,e; float lo[3],hi[3]; } Prim;
typedef struct { int op,first,count; float k; } Grp;
static inline float cl(float x,float a,float b){return x<a?a:x>b?b:x;}
static inline float smin(float a,float b,float k){float h=k-fabsf(a-b);if(h<=0||k<=0)return a<b?a:b;h/=k;return (a<b?a:b)-h*h*k*.25f;}
static float ev(const Prim*P,const Node*N,const float*q){
  const Node*A=N+P->off; float best=1e9f,e=P->e; int el=P->kind==1,m=el?1:P->n-1;
  for(int i=0;i<m;i++){
    const Node*n0=A+i,*n1=el?n0:n0+1; float t=0,v[3],s=1; int cap=1;
    float w0=q[0]-n0->p[0],w1=q[1]-n0->p[1],w2=q[2]-n0->p[2];
    if(!el){ float d0=n1->p[0]-n0->p[0],d1=n1->p[1]-n0->p[1],d2=n1->p[2]-n0->p[2],dd=d0*d0+d1*d1+d2*d2; t=(w0*d0+w1*d1+w2*d2)/(dd+1e-12f); cap=t<=0||t>=1; t=cl(t,0,1); v[0]=w0-t*d0;v[1]=w1-t*d1;v[2]=w2-t*d2; } else {v[0]=w0;v[1]=w1;v[2]=w2;}
    s=1-t; float ra=n0->ra*s+n1->ra*t,ru=n0->ru*s+n1->ru*t,rd=n0->rd*s+n1->rd*t;
    float R=fmaxf(ra,fmaxf(ru,rd)),vv=v[0]*v[0]+v[1]*v[1]+v[2]*v[2]; if(vv>(best+R)*(best+R)&&best<1e8f)continue;
    float a0=n0->a[0]*s+n1->a[0]*t,a1=n0->a[1]*s+n1->a[1]*t,a2=n0->a[2]*s+n1->a[2]*t,b0=n0->b[0]*s+n1->b[0]*t,b1=n0->b[1]*s+n1->b[1]*t,b2=n0->b[2]*s+n1->b[2]*t;
    float u=v[0]*a0+v[1]*a1+v[2]*a2,w=v[0]*b0+v[1]*b1+v[2]*b2,l=0,rb,rl; if(cap){float x=v[0]-u*a0-w*b0,y=v[1]-u*a1-w*b1,z=v[2]-u*a2-w*b2;l=sqrtf(x*x+y*y+z*z);}
    if(el){rb=ru;rl=rd;}else{rb=w>0?ru:rd;rl=fminf(ra,rb);}
    ra=fmaxf(ra,1e-4f);rb=fmaxf(rb,1e-4f);rl=fmaxf(rl,1e-4f); float U=fabsf(u)/ra,W=fabsf(w)/rb,L=l/rl,k0,g;
    if(e==2.f){k0=sqrtf(U*U+W*W+L*L);g=sqrtf(U*U/(ra*ra)+W*W/(rb*rb)+L*L/(rl*rl));float d=k0<1e-4f?-fminf(ra,fminf(rb,rl)):k0*(k0-1)/g;if(d<best)best=d;}
    else{float pu=powf(U,e-1),pw=powf(W,e-1),pl=L>0?powf(L,e-1):0;k0=powf(pu*U+pw*W+pl*L,1/e);g=sqrtf(pu*pu/(ra*ra)+pw*pw/(rb*rb)+pl*pl/(rl*rl));float d=k0<1e-3f?-fminf(ra,rb):(k0-1)*powf(k0,e-1)/fmaxf(g,1e-9f);if(d<best)best=d;}
  } return best; }
static inline float comb(float d,float x,int op,float k){ return op==0?smin(d,x,k):op==1?-smin(-d,x,k):-smin(-d,-x,k); }
static float full(const Prim*P,const Node*N,const Grp*G,int ng,const int*act,const int*na,const float*q){
  float d=1e3f; const int*A=act; for(int g=0;g<ng;g++){ int c=na[g]; if(c){ float x=1e3f; for(int i=0;i<c;i++){const Prim*p=P+A[i]; x=comb(x,ev(p,N,q),p->op,p->k);} d=comb(d,x,G[g].op,G[g].k);} A+=c; } return d; }
static void pick(const Prim*P,const Grp*G,int ng,const float*lo,const float*hi,float band,int*act,int*na){
  int*A=act; for(int g=0;g<ng;g++){ int c=0; for(int i=G[g].first;i<G[g].first+G[g].count;i++){ float s=0; for(int j=0;j<3;j++){float x=fmaxf(0,fmaxf(P[i].lo[j]-hi[j],lo[j]-P[i].hi[j]));s+=x*x;} float R=band+P[i].k+G[g].k; if(s<R*R)A[c++]=i; } na[g]=c;A+=c; } }
void eval_blocks(const Prim*P,int np,const Node*N,const Grp*G,int ng,const float*org,int nb,int B,float vox,float band,float*out){
  dispatch_apply(nb,dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^(size_t bi){ int*act=malloc(sizeof(int)*(np+1)),*na=malloc(sizeof(int)*ng); const float*o=org+3*bi; float hi[3]={o[0]+(B-1)*vox,o[1]+(B-1)*vox,o[2]+(B-1)*vox}; pick(P,G,ng,o,hi,band,act,na); float*w=out+bi*B*B*B;
    for(int i=0;i<B;i++)for(int j=0;j<B;j++)for(int k=0;k<B;k++){float q[3]={o[0]+i*vox,o[1]+j*vox,o[2]+k*vox};*w++=cl(full(P,N,G,ng,act,na,q),-band,band);} free(act);free(na);}); }
void eval_points(const Prim*P,int np,const Node*N,const Grp*G,int ng,const float*q,int n,float band,float*out){
  int C=256; dispatch_apply((n+C-1)/C,dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^(size_t c){ int*act=malloc(sizeof(int)*(np+1)),*na=malloc(sizeof(int)*ng); int e=(int)(c+1)*C;if(e>n)e=n; for(int i=(int)c*C;i<e;i++){pick(P,G,ng,q+3*i,q+3*i,band,act,na);out[i]=full(P,N,G,ng,act,na,q+3*i);} free(act);free(na);}); }
