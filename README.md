# FrameScope

面向玩家和研发的 Windows 游戏性能分析工具。目标是免安装、完全离线的桌面客户端。当前为依赖 PresentMon CLI 的命令行原型，不需要 UE 或 PresentMon Service。参见 [产品需求](Docs/Requirements.md)、[路线图](Docs/Roadmap.md)、[当前进度](Docs/Progress.md) 和 [技术决策](Docs/Decisions.md)。

## Visual Studio 2026 开发

安装 VS 2026 的“.NET 桌面开发”和“使用 C++ 的桌面开发”，包含 MSVC x64、Windows SDK、适用于 Windows 的 C++ CMake 工具，以及支持 .NET 10 的 SDK 和 .NET 10 桌面运行时。

1. 首次检出、清理 `out` 或修改 CMake 配置后，双击 [GenerateProjectFiles.bat](GenerateProjectFiles.bat)。脚本通过 vswhere 定位 VS 自带的 CMake，不使用 PATH 中的旧版。
2. 打开根目录本地生成的 `FrameScope.slnx`，选择 Debug 或 Release、x64，按 Ctrl+Shift+B。右键 FrameScope 设为启动项目；也可以单独启动 Tests 下的 Dx11 或 Window。
3. 有本地录制且没有调试配置时，重新生成会为最近修改且含三个输入文件的会话创建本地 Replay 配置。F5 回放该会话。切换会话可在项目属性的调试启动配置中修改 `replay captures/<会话目录名>`。已有配置不会被覆盖。没有录制时先按下文自测。

普通 PowerShell 可直接执行 `.\Build.bat`（默认 Release）或 `.\Build.bat Debug`，自动生成并通过 VS MSBuild 编译全部项目。生成不等于发布。仅开发 C# 时可直接打开 [Collector/FrameScope.csproj](Collector/FrameScope.csproj)，执行 `dotnet build Collector`。混合解决方案需要 VS 的 C++ 构建目标，不用 `dotnet build` 构建整个解决方案。

C# 项目使用 SDK 风格 `.csproj`，解决方案 x64 映射到托管 Any CPU 和原生 x64。修改 DX11 源文件清单、编译选项和库请编辑 [Tests/Dx11/CMakeLists.txt](Tests/Dx11/CMakeLists.txt)，不要修改 `out/native` 中生成的工程。

解决方案不入库。增删项目时同步维护生成脚本的 `:solution` 段。脚本保留已有解决方案；项目列表改变后，先关闭 VS、备份并移走本地解决方案，再运行生成脚本。

## 录制和回放

Windows x64、.NET 10 SDK、PowerShell，在仓库根目录执行。下载自 [官方发布](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1)，程序启动前核对 SHA-256。

```powershell
dotnet publish Collector -c Release -o publish/FrameScope
$pm = "$env:TEMP\FrameScope-PresentMon-2.6.1-x64.exe"
Invoke-WebRequest -UseBasicParsing https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/PresentMon-2.6.1-x64.exe -OutFile $pm
$app = '.\publish\FrameScope\FrameScope.exe'
$gamePid = 12345  # 换成实际渲染进程 PID，不是启动器
& $app capture $gamePid 30 120 $pm
```

参数依次为 PID、录制秒数 (1..3600)、目标 FPS (1..10000)、官方 CLI 路径。目标 FPS 只用于计算预算，不改变游戏设置。让游戏保持可见、持续渲染。首行输出会话目录。独立回放不需要 PresentMon：

```powershell
$session = Get-ChildItem captures -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
& $app replay $session.FullName
```

退出码 0 表示至少一组有有效间隔与 GPU 数据，且至少一个线程能求差，不代表全量或准确性认证；2 表示部分指标缺失；1 表示参数、工具、进程、权限、无文件或格式错误。检查会话中的 presentmon.log、CSV 和终端警告。无权开启 ETW 时由用户在获授权的终端运行；不要强停其他跟踪。进程提前退出可能需要等到定时结束。暂不支持中断后恢复。

## 自测

在普通 PowerShell 中先执行上述发布、设置 `$pm` 和 `$app`。以下窗口真实提交 DX11 工作，约 12 秒后自退，不是游戏基准。独立回放后，用 Import-Csv 复核行数与均值。

```powershell
.\Build.bat Release
$dx = Start-Process .\out\native\Release\Dx11.exe -PassThru
$dx.WaitForInputIdle(4000)
& $app capture $dx.Id 5 120 $pm
```

没有 MSVC 时可用 `dotnet build Tests/Window -c Release`，将启动路径改为 `Tests\Window\bin\Release\net10.0-windows\Window.exe`。WPF 路径不保证使用 DX11。