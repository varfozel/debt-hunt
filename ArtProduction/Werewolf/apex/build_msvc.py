# Build the five helpers with Microsoft's cl.exe: the C sources become C++ (blocks -> lambdas), results keep the *.dylib names.
import os,re,subprocess,sys
D=os.path.dirname(os.path.abspath(__file__)); O=os.path.join(D,'msvc'); os.makedirs(O,exist_ok=True)
EXP=dict(sdf='eval_blocks eval_points',disp='blend_blocks blend_points curve_dist fibres smooth vnormals',strand='hao strands',pack='pack',baker='bake bvh_del bvh_new cells_many fbm_many nearest occl')
PRE=r'''
#define _USE_MATH_DEFINES
#define NOMINMAX
#include <cstddef>
#include <cstdlib>
#include <cstdint>
#include <cstring>
#include <cstdio>
#include <cmath>
#include <atomic>
#include <thread>
#include <vector>
#include <malloc.h>
#define restrict __restrict
#define __block
#define inline __inline
struct AnyP{ void*p; template<class T> operator T*()const{return (T*)p;} };
static AnyP xmalloc(size_t n){ return AnyP{malloc(n)}; }
static AnyP xcalloc(size_t a,size_t b){ return AnyP{calloc(a,b)}; }
static AnyP xrealloc(void*p,size_t n){ return AnyP{realloc(p,n)}; }
static __forceinline float fmin_(float a,float b){return a<b?a:b;}
static __forceinline float fmax_(float a,float b){return a>b?a:b;}
#define fminf fmin_
#define fmaxf fmax_
#define malloc xmalloc
#define calloc xcalloc
#define realloc xrealloc
#define QOS_CLASS_USER_INITIATED 0
#define dispatch_get_global_queue(a,b) 0
template<class F> static void dispatch_apply(size_t n,long,F&&f){ std::atomic<size_t> next{0}; auto run=[&]{ for(;;){ size_t i=next++; if(i>=n)return; f(i); } };
  size_t T=std::thread::hardware_concurrency(); if(T>n)T=n; if(T<2){run();return;} std::vector<std::thread> t; for(size_t i=1;i<T;i++)t.emplace_back(run); run(); for(auto&x:t)x.join(); }
'''
VC=r'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat'
names=sys.argv[1:] or list(EXP); bad=0; bat=['@echo off',f'call "{VC}" >nul']
for n in names:
    s=open(os.path.join(D,n+'.c'),encoding='utf-8').read()
    s=re.sub(r'#include\s*<dispatch/dispatch\.h>','',s); s=s.replace('^(size_t','[&](size_t')
    for f in EXP[n].split(): s,k=re.subn(r'(?m)^(?=[A-Za-z_][\w \*]*?[\s\*]'+f+r'\()','extern "C" __declspec(dllexport) ',s); assert k==1,(n,f,k)
    open(os.path.join(O,n+'.cpp'),'w',encoding='utf-8').write(PRE+s)
    bat.append(f'cl /nologo /std:c++20 /permissive /O2 /fp:fast /arch:AVX2 /EHsc /w /LD "{O}\\{n}.cpp" /Fo"{O}\\{n}.obj" /Fe"{O}\\{n}.dll" /link /STACK:8388608 && copy /y "{O}\\{n}.dll" "{D}\\{n}.dylib" >nul && echo {n} ok || echo {n} FAILED')
b=os.path.join(O,'b.bat'); open(b,'w').write('\r\n'.join(bat)+'\r\n')
r=subprocess.run(['cmd','/c',b],capture_output=True); t=(r.stdout+r.stderr).decode('cp866','replace'); print(t); sys.exit('FAILED' in t)
