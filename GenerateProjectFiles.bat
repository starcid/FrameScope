@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "VSROOT="
set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
if not exist "%VSWHERE%" goto :missing
for /f "usebackq delims=" %%V in (`"%VSWHERE%" -latest -products * -version 18 -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 Microsoft.VisualStudio.Component.VC.CMake.Project -property installationPath`) do set "VSROOT=%%V"
if not defined VSROOT goto :missing
"%VSROOT%\Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe" -S Tests\Dx11 -B out\native -G "Visual Studio 18 2026" -A x64 -DCMAKE_GENERATOR_INSTANCE="%VSROOT%"
if errorlevel 1 goto :failed
if not exist FrameScope.slnx (
	call :solution >FrameScope.slnx || goto :failed
)
if not exist Collector\Properties\launchSettings.json call :profile
echo Ready: "%CD%\FrameScope.slnx"
popd
endlocal & set "FRAMESCOPE_MSBUILD=%VSROOT%\MSBuild\Current\Bin\amd64\MSBuild.exe"
exit /b 0

:solution
echo ^<Solution^>
echo   ^<Configurations^>
echo     ^<Platform Name="x64" /^>
echo   ^</Configurations^>
echo   ^<Project Path="Collector/FrameScope.csproj"^>
echo     ^<Platform Project="Any CPU" /^>
echo   ^</Project^>
echo   ^<Folder Name="/Tests/"^>
echo     ^<Project Path="Tests/Window/Window.csproj"^>
echo       ^<Platform Project="Any CPU" /^>
echo     ^</Project^>
echo     ^<Project Path="out/native/Dx11.vcxproj" /^>
echo   ^</Folder^>
echo ^</Solution^>
exit /b 0

:profile
for /f %%D in ('dir /b /ad /o-d captures 2^>nul ^| findstr /r /x "[0-9a-f][0-9a-f]*"') do (
	if exist captures\%%D\session.json if exist captures\%%D\frames.csv if exist captures\%%D\threads.jsonl (
		if not exist Collector\Properties mkdir Collector\Properties
		>Collector\Properties\launchSettings.json echo {"profiles":{"Replay":{"commandName":"Project","workingDirectory":"..","commandLineArgs":"replay captures/%%D"}}}
		exit /b 0
	)
)
exit /b 0

:missing
echo Install VS 2026 with MSVC x64 and C++ CMake tools. 1>&2
:failed
popd
exit /b 1