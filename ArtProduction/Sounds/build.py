"""Compiles kern.c into bin/. Only needed after a change in kern.c, or on a system other than 64-bit Windows.
Windows: Visual Studio or its Build Tools with "Desktop development with C++". macOS and Linux: clang or gcc."""
import glob
import os
import shutil
import subprocess
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(HERE, 'kern.c')
BIN = os.path.join(HERE, 'bin')
os.makedirs(BIN, exist_ok=True)
if sys.platform == 'win32':
    found = sorted(glob.glob(r'C:\Program Files*\Microsoft Visual Studio\*\*\VC\Auxiliary\Build\vcvars64.bat'))
    if not found:
        sys.exit('No C++ compiler of Visual Studio was found.')
    with tempfile.TemporaryDirectory() as t:
        bat = os.path.join(t, 'build.bat')
        open(bat, 'w').write(f'@echo off\ncall "{found[-1]}" >nul\ncd /d "{t}"\n'
            f'cl /nologo /O2 /fp:fast /arch:AVX2 /w /LD "{SOURCE}" /Fe"kern.dll"\n')
        r = subprocess.run(['cmd', '/c', bat], capture_output=True)
        if r.returncode:
            sys.exit((r.stdout+r.stderr).decode('oem', 'replace'))
        shutil.copyfile(os.path.join(t, 'kern.dll'), os.path.join(BIN, 'kern.dll'))
else:
    out = os.path.join(BIN, 'kern.dylib' if sys.platform == 'darwin' else 'kern.so')
    subprocess.run([shutil.which('clang') or shutil.which('gcc') or 'cc', '-O3', '-ffast-math', '-fPIC', '-shared',
        SOURCE, '-o', out, '-lm'], check=True)
print('built in', BIN)
