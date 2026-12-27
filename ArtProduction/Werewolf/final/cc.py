# build furc.cpp with Microsoft's compiler
import os,subprocess,sys
D=os.path.dirname(os.path.abspath(__file__)); O=os.path.join(D,'obj'); os.makedirs(O,exist_ok=True); VC=r'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat'
for n in sys.argv[1:] or ['furc']:
    b=os.path.join(O,'b.bat'); open(b,'w').write(f'@echo off\r\ncall "{VC}" >nul\r\ncl /nologo /std:c++20 /O2 /fp:fast /arch:AVX2 /openmp /EHsc /w /LD "{D}\\{n}.cpp" /Fo"{O}\\{n}.obj" /Fe"{O}\\{n}.dll" && copy /y "{O}\\{n}.dll" "{D}\\{n}.dll" >nul && echo {n} ok || echo {n} FAILED\r\n'); r=subprocess.run(['cmd','/c',b],capture_output=True); print((r.stdout+r.stderr).decode('cp866','replace').strip()[-1500:])
