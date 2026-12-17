@echo off
call "%ProgramFiles(x86)%\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat" || exit /b 1
cl /nologo /O2 /EHsc /Fe:.pio\preview.exe /Fo:.pio\preview.obj preview.cpp || exit /b 1
.pio\preview.exe
