// Orthographic renderer for hair strands seen from above. Tiled, supersampled, threaded.
#include <math.h>
#include <stdlib.h>
#include <string.h>
#include <dispatch/dispatch.h>
// P: n*K*3 (x,y,z in px), R: n*K px. out: W*H*9 floats: cov, id, along, tone, nx, ny, z, tx, ty   (row 0 = y 0)
void strands(const float*P,const float*R,int n,int K,const float*id,const float*tone,const float*side,int W,int H,int SS,float zs,float*out){
  int T=256,tx=(W+T-1)/T,ty=(H+T-1)/T; int**bin=calloc(tx*ty,sizeof(int*)); int*bn=calloc(tx*ty,sizeof(int)),*bc=calloc(tx*ty,sizeof(int));
  for(int s=0;s<n;s++)for(int k=0;k<K-1;k++){ const float*a=P+3*(s*K+k),*b=a+3; float r=fmaxf(R[s*K+k],R[s*K+k+1])+1; int x0=(int)floorf((fminf(a[0],b[0])-r)/T),x1=(int)floorf((fmaxf(a[0],b[0])+r)/T),y0=(int)floorf((fminf(a[1],b[1])-r)/T),y1=(int)floorf((fmaxf(a[1],b[1])+r)/T); if(x0<0)x0=0;if(y0<0)y0=0;if(x1>=tx)x1=tx-1;if(y1>=ty)y1=ty-1;
    for(int j=y0;j<=y1;j++)for(int i=x0;i<=x1;i++){ int q=j*tx+i; if(bn[q]==bc[q]){bc[q]=bc[q]?bc[q]*2:256;bin[q]=realloc(bin[q],bc[q]*sizeof(int));} bin[q][bn[q]++]=s*K+k; } }
  dispatch_apply(tx*ty,dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^(size_t q){ int X0=(int)(q%tx)*T,Y0=(int)(q/tx)*T,N=T*SS; float*z=malloc(sizeof(float)*N*N); int*w=malloc(sizeof(int)*N*N); float*uu=malloc(sizeof(float)*N*N*2); for(int i=0;i<N*N;i++){z[i]=-1e9f;w[i]=-1;}
    for(int e=0;e<bn[q];e++){ int g=bin[q][e]; const float*a=P+3*g,*b=a+3; float ra=R[g],rb=R[g+1],dx=b[0]-a[0],dy=b[1]-a[1],L=dx*dx+dy*dy+1e-9f,il=1/sqrtf(L),r=fmaxf(ra,rb); int x0=(int)((fminf(a[0],b[0])-r-X0)*SS)-1,x1=(int)((fmaxf(a[0],b[0])+r-X0)*SS)+1,y0=(int)((fminf(a[1],b[1])-r-Y0)*SS)-1,y1=(int)((fmaxf(a[1],b[1])+r-Y0)*SS)+1; if(x0<0)x0=0;if(y0<0)y0=0;if(x1>=N)x1=N-1;if(y1>=N)y1=N-1;
      for(int j=y0;j<=y1;j++){float py=Y0+(j+.5f)/SS-a[1]; for(int i=x0;i<=x1;i++){ float px=X0+(i+.5f)/SS-a[0],t=(px*dx+py*dy)/L; t=t<0?0:t>1?1:t; float cx=px-t*dx,cy=py-t*dy,d2=cx*cx+cy*cy,rr=ra+(rb-ra)*t; if(d2>rr*rr)continue; float hgt=sqrtf(rr*rr-d2),zz=(a[2]+(b[2]-a[2])*t)+hgt; int o=j*N+i; if(zz>z[o]){z[o]=zz;w[o]=g;uu[2*o]=((g%K)+t)/(K-1);uu[2*o+1]=(px*dy-py*dx)*il/rr;} } } }
    for(int y=0;y<T;y++){ if(Y0+y>=H)break; for(int x=0;x<T;x++){ if(X0+x>=W)break; float s[9]={0}; int c=0; for(int j=0;j<SS;j++)for(int i=0;i<SS;i++){ int o=(y*SS+j)*N+x*SS+i,g=w[o]; if(g<0)continue; c++; const float*a=P+3*g,*b=a+3; float dx=b[0]-a[0],dy=b[1]-a[1],il=1/sqrtf(dx*dx+dy*dy+1e-9f); int st=g/K; float l=uu[2*o+1]; s[1]+=id[st];s[2]+=uu[2*o];s[3]+=tone[st];s[4]+=l*dy*il*.62f+side[st]*.60f;s[5]+=-l*dx*il;s[6]+=z[o]*zs;s[7]+=dx*il;s[8]+=dy*il; }
        float*O=out+9*((size_t)(Y0+y)*W+X0+x); O[0]=(float)c/(SS*SS); if(c)for(int k=1;k<9;k++)O[k]=s[k]/c; else for(int k=1;k<9;k++)O[k]=0; } }
    free(z);free(w);free(uu); });
  for(int i=0;i<tx*ty;i++)free(bin[i]); free(bin);free(bn);free(bc); }
// ambient occlusion from the height map: 12 directions, 4 distances
void hao(const float*z,const float*cov,int W,int H,float px,float*ao){ dispatch_apply(H,dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^(size_t y){ for(int x=0;x<W;x++){ size_t o=y*W+x; if(cov[o]<=0){ao[o]=1;continue;} float s=0; for(int d=0;d<12;d++){ float an=d*.5236f+.2f*((x*7+y*13)&3),cx=cosf(an),sy=sinf(an),m=0; static const float D[4]={3,8,18,40}; for(int k=0;k<4;k++){ int X=x+(int)(cx*D[k]),Y=(int)y+(int)(sy*D[k]); if(X<0||Y<0||X>=W||Y>=H)continue; size_t q=(size_t)Y*W+X; float h=(z[q]-z[o])/(D[k]*px); if(h>.05f){float t=h/sqrtf(1+h*h)*cov[q]; if(t>m)m=t;} } s+=m; } ao[o]=1-s/12; } }); }
