// Active ragdoll: rigid bodies, position based (XPBD, one iteration per small step). Orientation of a body = rotation from the rest pose.
#include <cmath>
#include <cstring>
#include <vector>
#include <algorithm>
struct V{double x,y,z;}; static V operator+(V a,V b){return{a.x+b.x,a.y+b.y,a.z+b.z};} static V operator-(V a,V b){return{a.x-b.x,a.y-b.y,a.z-b.z};} static V operator*(V a,double s){return{a.x*s,a.y*s,a.z*s};}
static double dot(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static V cr(V a,V b){return{a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};} static double len(V a){return std::sqrt(dot(a,a));}
struct M{double m[9];}; static V mul(const M&A,V v){return{A.m[0]*v.x+A.m[1]*v.y+A.m[2]*v.z,A.m[3]*v.x+A.m[4]*v.y+A.m[5]*v.z,A.m[6]*v.x+A.m[7]*v.y+A.m[8]*v.z};} static V tmul(const M&A,V v){return{A.m[0]*v.x+A.m[3]*v.y+A.m[6]*v.z,A.m[1]*v.x+A.m[4]*v.y+A.m[7]*v.z,A.m[2]*v.x+A.m[5]*v.y+A.m[8]*v.z};}
struct Q{double w,x,y,z;}; static Q qm(Q a,Q b){return{a.w*b.w-a.x*b.x-a.y*b.y-a.z*b.z,a.w*b.x+a.x*b.w+a.y*b.z-a.z*b.y,a.w*b.y-a.x*b.z+a.y*b.w+a.z*b.x,a.w*b.z+a.x*b.y-a.y*b.x+a.z*b.w};} static Q qc(Q a){return{a.w,-a.x,-a.y,-a.z};} static Q qn(Q a){double l=1/std::sqrt(a.w*a.w+a.x*a.x+a.y*a.y+a.z*a.z);return{a.w*l,a.x*l,a.y*l,a.z*l};}
static M qM(Q q){double w=q.w,x=q.x,y=q.y,z=q.z;return{{1-2*(y*y+z*z),2*(x*y-w*z),2*(x*z+w*y),2*(x*y+w*z),1-2*(x*x+z*z),2*(y*z-w*x),2*(x*z-w*y),2*(y*z+w*x),1-2*(x*x+y*y)}};}
static V qlog(Q q){if(q.w<0){q.w=-q.w;q.x=-q.x;q.y=-q.y;q.z=-q.z;}double s=std::sqrt(q.x*q.x+q.y*q.y+q.z*q.z);double k=s<1e-9?2:2*std::atan2(s,q.w)/s;return{q.x*k,q.y*k,q.z*k};}
static Q qexp(V v){double a=len(v);if(a<1e-12)return{1,0,0,0};double s=std::sin(a/2)/a;return{std::cos(a/2),v.x*s,v.y*s,v.z*s};}
struct B{V x,v,w,x0;Q q,q0;double im;M I0inv;M R;M Iw;};
static void upd(B&b){b.R=qM(b.q);M t;for(int i=0;i<3;i++)for(int j=0;j<3;j++){double s=0;for(int k=0;k<3;k++)s+=b.R.m[i*3+k]*b.I0inv.m[k*3+j];t.m[i*3+j]=s;}for(int i=0;i<3;i++)for(int j=0;j<3;j++){double s=0;for(int k=0;k<3;k++)s+=t.m[i*3+k]*b.R.m[j*3+k];b.Iw.m[i*3+j]=s;}}
static void turn(B&b,V r){double l=len(r);if(l>.5)r=r*(.5/l);b.q=qn(qm(qexp(r),b.q));upd(b);}
static double gw(const B&b,V r,V n){V c=cr(r,n);return b.im+dot(c,mul(b.Iw,c));}
static void push(B&b,V r,V p,double s){b.x=b.x+p*(b.im*s);turn(b,mul(b.Iw,cr(r,p))*s);}
extern "C" __declspec(dllexport) void rag(int nb,const double*mass,const double*iinv,double*state/*nb*13: x3 q4 v3 w3*/,
 int nj,const int*jab,const double*janch/*nj*6 local to the centres*/,const double*jframe/*nj*9 columns are the axes*/,const double*jlim/*nj*6 lo hi per axis rad*/,
 int frames,double fps,int sub,const double*drive/*frames+1,nj,7: target rotation vector (3), stiffness, largest torque, damping, limit give*/,
 int np,const int*pb,const double*pp,double mu,int ns,const int*sb,const double*sp/*ns*4*/,int nc,const int*cp,const double*air,double*out/*frames+1,nb,7*/,double*info/*frames+1,2*/){
 std::vector<B> b(nb); for(int i=0;i<nb;i++){double*s=state+i*13;b[i].x={s[0],s[1],s[2]};b[i].q={s[3],s[4],s[5],s[6]};b[i].v={s[7],s[8],s[9]};b[i].w={s[10],s[11],s[12]};b[i].im=1/mass[i];memcpy(b[i].I0inv.m,iinv+i*9,72);upd(b[i]);}
 double h=1/(fps*sub);
 auto save=[&](int f){double*o=out+f*nb*7;for(int i=0;i<nb;i++,o+=7){o[0]=b[i].x.x;o[1]=b[i].x.y;o[2]=b[i].x.z;o[3]=b[i].q.w;o[4]=b[i].q.x;o[5]=b[i].q.y;o[6]=b[i].q.z;}double e=0;for(auto&c:b)e+=dot(c.v,c.v)/c.im;info[f*2]=e;}; save(0); info[1]=0;
 std::vector<double> lam(np); std::vector<V> pv(np);
 for(int f=0;f<frames;f++){ double hard=0;
  for(int s=0;s<sub;s++){ double u=(s+.5)/sub; double kv=std::exp(-h*(air[f]*(1-u)+air[f+1]*u));
   for(auto&c:b){c.v.z-=9.81*h;c.v=c.v*kv;c.w=c.w*kv;c.x0=c.x;c.q0=c.q;c.x=c.x+c.v*h;turn(c,c.w*h);}
   for(int j=0;j<nj;j++){ B&A=b[jab[j*2]],&C=b[jab[j*2+1]]; const double*F=jframe+j*9,*L=jlim+j*6,*d0=drive+(f*nj+j)*7,*d1=drive+((f+1)*nj+j)*7; double d[7];for(int k=0;k<7;k++)d[k]=d0[k]*(1-u)+d1[k]*u;
     auto err=[&](Q goal,double alpha,double tmax){Q e=qm(goal,qc(qm(qc(A.q),C.q)));V ph=mul(A.R,qlog(e));double th=len(ph);if(th<1e-9)return;V n=ph*(1/th);double wa=dot(n,mul(A.Iw,n)),wc=dot(n,mul(C.Iw,n));double l=th/(wa+wc+alpha/(h*h));double m=tmax*h*h;if(tmax>0&&l>m)l=m;turn(A,mul(A.Iw,n)*(-l));turn(C,mul(C.Iw,n)*l);};
     if(d[3]>0) err(qexp({d[0],d[1],d[2]}),1/d[3],d[4]);
     V r=qlog(qm(qc(A.q),C.q)); double c[3];bool out_=false;for(int k=0;k<3;k++){c[k]=r.x*F[k]+r.y*F[3+k]+r.z*F[6+k];double q=std::min(std::max(c[k],L[k*2]),L[k*2+1]);if(q!=c[k]){out_=true;c[k]=q;}}
     if(out_){V t={F[0]*c[0]+F[1]*c[1]+F[2]*c[2],F[3]*c[0]+F[4]*c[1]+F[5]*c[2],F[6]*c[0]+F[7]*c[1]+F[8]*c[2]};err(qexp(t),d[6],0);}
     V ra=mul(A.R,{janch[j*6],janch[j*6+1],janch[j*6+2]}),rc=mul(C.R,{janch[j*6+3],janch[j*6+4],janch[j*6+5]});V e=(C.x+rc)-(A.x+ra);double c_=len(e);if(c_>1e-12){V n=e*(1/c_);double l=c_/(gw(A,ra,n)+gw(C,rc,n));push(A,ra,n*l,1);push(C,rc,n*l,-1);}
   }
   for(int k=0;k<nc;k++){int i=cp[k*2],j=cp[k*2+1];B&A=b[sb[i]],&C=b[sb[j]];V ra=mul(A.R,{sp[i*4],sp[i*4+1],sp[i*4+2]}),rc=mul(C.R,{sp[j*4],sp[j*4+1],sp[j*4+2]});V e=(C.x+rc)-(A.x+ra);double R=sp[i*4+3]+sp[j*4+3],c_=len(e);if(c_<R&&c_>1e-6){V n=e*(1/c_);double l=(R-c_)*.5/(gw(A,ra,n)+gw(C,rc,n));push(A,ra,n*l,-1);push(C,rc,n*l,1);}}
   for(int i=0;i<np;i++){B&A=b[pb[i]];lam[i]=0;V lo={pp[i*3],pp[i*3+1],pp[i*3+2]};V r=mul(A.R,lo);double z=A.x.z+r.z;if(z>=0)continue;V n={0,0,1};double l=-z/gw(A,r,n);lam[i]=l;push(A,r,n*l,1);r=mul(A.R,lo);V p=A.x+r;M R0=qM(A.q0);V p0=A.x0+mul(R0,lo);V d={p.x-p0.x,p.y-p0.y,0};double c=len(d);if(c>1e-12){V t=d*(1/c);double lt=c/gw(A,r,t);lt=std::min(lt,mu*l);push(A,r,t*lt,-1);}}
   for(auto&c:b){V nv=(c.x-c.x0)*(1/h);c.v=nv;V r=qlog(qm(c.q,qc(c.q0)));c.w=r*(1/h);}
   for(int j=0;j<nj;j++){B&A=b[jab[j*2]],&C=b[jab[j*2+1]];double dm=drive[(f*nj+j)*7+5]*(1-u)+drive[((f+1)*nj+j)*7+5]*u;V dw=C.w-A.w;double a=len(dw);if(a<1e-9)continue;V n=dw*(1/a);double wa=dot(n,mul(A.Iw,n)),wc=dot(n,mul(C.Iw,n));double p=std::min(dm*h*a,a/(wa+wc));A.w=A.w+mul(A.Iw,n)*p;C.w=C.w-mul(C.Iw,n)*p;}
   for(int i=0;i<np;i++)if(lam[i]>0){B&A=b[pb[i]];V r=mul(A.R,{pp[i*3],pp[i*3+1],pp[i*3+2]});V v=A.v+cr(A.w,r);hard=std::max(hard,lam[i]/(h*h));if(v.z>0){V n={0,0,1};double p=v.z*.9/gw(A,r,n);A.v=A.v-n*(p*A.im);A.w=A.w-mul(A.Iw,cr(r,n*p));}}
  }
  save(f+1); info[(f+1)*2+1]=hard; }
}
