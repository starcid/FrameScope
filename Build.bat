@echo off
setlocal
set "CONFIG=%~1"
if not defined CONFIG set "CONFIG=Release"
if /i "%CONFIG%"=="debug" set "CONFIG=Debug"
if /i "%CONFIG%"=="release" set "CONFIG=Release"
if not "%CONFIG%"=="Debug" if not "%CONFIG%"=="Release" (
    echo Usage: Build.bat [Debug^|Release] 1>&2
    exit /b 1
)
call "%~dp0GenerateProjectFiles.bat" || exit /b 1
"%FRAMESCOPE_MSBUILD%" "%~dp0FrameScope.slnx" -restore -m -nologo -verbosity:minimal -property:Configuration=%CONFIG% -property:Platform=x64
exit /b %errorlevel%