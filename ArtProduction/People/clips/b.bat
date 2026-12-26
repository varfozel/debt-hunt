@echo off
call "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" >nul
cd /d "E:\bratgame\people\clips"
cl /nologo /std:c++17 /O2 /fp:fast /arch:AVX2 /openmp /EHsc /W1 /LD view.cpp /Fe:view_new.dll && move /y view_new.dll view.dll >nul && echo BUILD OK
