@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d "E:\bratgame\people\lib"
cl /nologo /std:c++17 /O2 /fp:fast /arch:AVX2 /openmp:llvm /EHsc /W1 /LD geo.cpp /Fe:geo_new.dll && move /y geo_new.dll geo.dll >nul && echo BUILD OK
