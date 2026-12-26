// Per-sample work that numpy cannot do: moving filters, vocal tract, strings, resonators, many small events.
#include <math.h>
#include <stdlib.h>
#include <string.h>
#ifdef _WIN32
#define API __declspec(dllexport)
#else
#define API
#endif
#define PI 3.14159265358979323846
typedef double F;

// Trapezoidal state variable filter with moving cutoff and Q. mode 0 low, 1 band (peak gain 1), 2 high, 3 notch
API void svf(const F*x,F*y,int n,const F*fc,const F*q,F sr,int mode)
{
    F s1=0,s2=0;
    for(int i=0;i<n;i++)
    {
        F f=fc[i]; if(f>sr*.49) f=sr*.49; if(f<5) f=5;
        F g=tan(PI*f/sr),k=1/q[i],a1=1/(1+g*(g+k)),a2=g*a1,a3=g*a2;
        F v3=x[i]-s2,v1=a1*s1+a2*v3,v2=s2+a2*s1+a3*v3;
        s1=2*v1-s1; s2=2*v2-s2;
        y[i]=mode==0 ? v2 : mode==1 ? k*v1 : mode==2 ? x[i]-k*v1-v2 : x[i]-k*v1;
    }
}

// Struck object: every mode is a decaying sine driven by the excitation. Adds to y.
API void modes(const F*x,F*y,int n,const F*f,const F*t60,const F*amp,int m,F sr)
{
    for(int k=0;k<m;k++)
    {
        if(f[k]>=sr*.48 || f[k]<=0) continue;
        F w=2*PI*f[k]/sr,r=pow(.001,1/(t60[k]*sr)),a1=2*r*cos(w),a2=-r*r,b=amp[k]*sin(w),y1=0,y2=0;
        for(int i=0;i<n;i++) { F v=b*x[i]+a1*y1+a2*y2; y2=y1; y1=v; y[i]+=v; }
    }
}

// Many short ringing events: drops, bubbles, crackles. at in samples, chirp in Hz per second, rise in samples.
API void pings(F*y,int n,const F*at,const F*f,const F*chirp,const F*tau,const F*amp,const F*ph,const F*rise,int m,F sr,int wrap)
{
    for(int k=0;k<m;k++)
    {
        int s=(int)ceil(at[k]); F d=s-at[k],e=exp(-1/(tau[k]*sr)),g=amp[k]*exp(-d/(tau[k]*sr));
        int len=(int)(tau[k]*sr*9.2)+(int)rise[k]+2;
        for(int i=0;i<len;i++)
        {
            int j=s+i;
            if(wrap) { j%=n; if(j<0) j+=n; } else if(j<0) { g*=e; continue; } else if(j>=n) break;
            F t=(i+d)/sr,a=rise[k]>0 && i<rise[k] ? .5-.5*cos(PI*(i+d)/rise[k]) : 1,q=f[k]+.5*chirp[k]*t;
            if(f[k]+chirp[k]*t>0 && f[k]+chirp[k]*t<sr*.48) y[j]+=g*a*sin(2*PI*q*t+ph[k]);
            g*=e;
        }
    }
}

// Kelly-Lochbaum tract: pressure waves in N short tubes, area moves from frame to frame. Source is the flow derivative.
// refl: reflection at the glottis per sample. noise enters at section np with gain namp per sample.
API void tract(const F*src,const F*refl,const F*noise,const F*namp,F*out,int n,const F*area,int frames,int N,F c,F sr,F loss,int np)
{
    F*R=calloc(N,8),*L=calloc(N,8),*r2=calloc(N,8),*l2=calloc(N,8),*k=calloc(N,8),*dk=calloc(N,8);
    F hop=(F)(n-1)/(frames>1 ? frames-1 : 1),st=0,al=0,dal=0,mouth=0,dm=0; int fr=-1;
    for(int i=0;i<n;i++)
    {
        int f=frames>1 ? (int)(i/hop) : 0; if(f>frames-2) f=frames>1 ? frames-2 : 0;
        if(f!=fr)
        {
            fr=f; const F*a=area+(size_t)f*N,*b=frames>1 ? a+N : a;
            for(int j=1;j<N;j++) { F ka=(a[j-1]-a[j])/(a[j-1]+a[j]),kb=(b[j-1]-b[j])/(b[j-1]+b[j]); k[j]=ka; dk[j]=(kb-ka)/hop; }
            F fa=1.25*c/(2*PI*sqrt(a[N-1]*1e-4/PI)),fb=1.25*c/(2*PI*sqrt(b[N-1]*1e-4/PI));
            F aa=1-exp(-2*PI*fa/sr),ab=1-exp(-2*PI*fb/sr); al=aa; dal=(ab-aa)/hop; mouth=sqrt(a[N-1]); dm=(sqrt(b[N-1])-sqrt(a[N-1]))/hop;
        }
        for(int j=1;j<N;j++) { F w=k[j]*(R[j-1]-L[j]); r2[j]=R[j-1]+w; l2[j-1]=L[j]+w; k[j]+=dk[j]; }
        r2[0]=refl[i]*L[0]+src[i];
        st+=al*(R[N-1]-st); al+=dal;
        l2[N-1]=-.98*st;
        out[i]=(R[N-1]+.98*st)*mouth; mouth+=dm;
        for(int j=0;j<N;j++) { R[j]=r2[j]*loss; L[j]=l2[j]*loss; }
        if(np>0) { F z=noise[i]*namp[i]; R[np]+=z; L[np]+=z; }
    }
    free(R); free(L); free(r2); free(l2); free(k); free(dk);
}

static F tap(const F*b,int size,int w,F d)          // third order interpolation
{
    int i=(int)d; F x=d-i;
    F p0=b[(w-i+1+size)%size],p1=b[(w-i+size)%size],p2=b[(w-i-1+size)%size],p3=b[(w-i-2+size)%size];
    return p1+.5*x*(p2-p0+x*(2*p0-5*p1+4*p2-p3+x*(3*(p1-p2)+p3-p0)));
}

// Bowed string: two delay lines meet at the bow, the friction curve decides between stick and slip.
API void bow(F*out,int n,const F*f0,const F*vel,const F*force,const F*beta,F sr,F gain,F bright)
{
    int size=1<<13,w=0; F*a=calloc(size,8),*b=calloc(size,8),lp=0; F al=1-exp(-2*PI*bright/sr);
    for(int i=0;i<n;i++)
    {
        F len=sr/f0[i]-(1-al)/al-1; if(len<8) len=8;
        F db=len*beta[i],dn=len*(1-beta[i]); if(db<2) db=2; if(dn<2) dn=2; if(dn>size-4) dn=size-4;
        F br=tap(b,size,w,db),nu=tap(a,size,w,dn);
        lp+=al*(br-lp);
        F rb=-gain*lp,rn=-.9985*nu,v=rb+rn,d=vel[i]-v;
        F s=fabs(d*(5-4*force[i]))+.75,t=1/(s*s*s*s); if(t>1) t=1; if(force[i]<=0) t=0;
        F nv=d*t; w=(w+1)&(size-1);
        a[w]=rb+nv; b[w]=rn+nv; out[i]=lp;
    }
    free(a); free(b);
}

// Pipe or tank: feedback delay with moving length, losses and sign (open end negative)
API void pipe(const F*x,F*y,int n,const F*delay,F g,F cut,F sr)
{
    int size=1<<15,w=0; F*b=calloc(size,8),lp=0,al=1-exp(-2*PI*cut/sr);
    for(int i=0;i<n;i++) { F v=tap(b,size,w,delay[i]<2 ? 1 : delay[i]-1); lp+=al*(v-lp); w=(w+1)&(size-1); b[w]=x[i]+g*lp; y[i]=b[w]; }
    free(b);
}

// Gain needed to stay under a ceiling, with a slow return
API void hold(const F*x,F*g,int n,F ceiling,F release)
{
    F v=1; for(int i=0;i<n;i++) { F a=fabs(x[i]),t=a>ceiling ? ceiling/a : 1; v=t<v ? t : v+(1-v)*release; if(v>t) v=t; g[i]=v; }
}

// One pole follower with separate rise and fall
API void follow(const F*x,F*y,int n,F up,F down)
{
    F v=0; for(int i=0;i<n;i++) { F a=fabs(x[i]); v+=(a>v ? up : down)*(a-v); y[i]=v; }
}
