# 技术核实与决策

## D06 性能记录与图形重放分离（2026-12-16）

长期保存逐帧性能明细，不等于持续保存 GPU 命令和资源。通用采集不 Hook D3D、不注入，ETW 时间线无法还原已错过的绘制状态。优先自研队列分析，再用 UE Test 增强 Pass 计时；暂不自研完整图形调试器。

专业捕获默认关闭，仅面向自有或明确授权的调试程序。优先评估 RenderDoc、PIX、Nsight Graphics 的可用接口、支持环境、许可与分发条件，不作为运行依赖。捕获需提前具备调试条件，触发后记录请求时刻、实际捕获范围、工具和文件引用；未确认帧关联时只显示请求标记和状态，不声称捕获了此前的异常帧。标注受捕获开销影响的区间，避免混入常规性能基线。

## D05 本地优先与采集边界（2026-12-16）

首版面向玩家和研发，免安装离线客户端与自研原生采集同时推进。D01 的 PresentMon 限于原型与研发对照，不作为正式依赖。直接消费 ETW 并融合其他数据源，不要求 ETL 中转。长期保留帧与线程明细，实时只做 Overlay 所需轻量计算，其余分析本地后置。以配对实测评估开销，不承诺零影响。UE 增强仅限 Test，取代 D03 的多配置验证设想；Shipping 不包含插件。

## D04 VS 2026 混合工程（2026-12-16）

保留 SDK 风格 C# 工程，CMake 生成原生工程，VS MSBuild 统一编译。只维护项目源定义和构建脚本；根目录 `.slnx` 缺失时由脚本在本地生成，不覆盖已有文件，不提交 Git。使用 VS 自带 CMake，避免 PATH 中的 3.28 不支持 VS 18。CMake 为构建工具（BSD-3-Clause），不随程序分发。

## 初始核实

2026-12-15，Windows x64。结论：外部采集可测提交节奏、估计目标进程 GPU 工作时间、统计线程 CPU 时间；无法普遍精确恢复游戏逻辑帧、完整依赖图或锁帧前的极限吞吐。先验证数据通路，再做归因。

## D01 固定 PresentMon 2.6.1

[官方 latest](https://api.github.com/repos/GameTechDev/PresentMon/releases/latest) 核实非预发布 [v2.6.1](https://github.com/GameTechDev/PresentMon/releases/tag/v2.6.1)，发布于 2026-12-04。独立 PresentMon-2.6.1-x64.exe SHA-256 为 `809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a`。核对了下载摘要、真实帮助和 CSV。上游 [MIT 许可](https://github.com/GameTechDev/PresentMon/blob/v2.6.1/LICENSE.txt) 要求保留版权与许可声明；当前不随仓库分发工具。打包前另审二进制依赖、厂商 SDK、符号授权。

- [CLI 合约](https://github.com/GameTechDev/PresentMon/blob/v2.6.1/README-ConsoleApplication.md)：默认格式，不传兼容旧布局的 `--v1_metrics` 或 `--v2_metrics`。`--process_id` 限定目标，独立 `--session_name`，定时退出，禁用输入追踪，保留 dropped 行。`--qpc_time` 实测有 TimeInQPC 和 CPUStartQPC；按列名读取 MsBetweenPresents、MsGPUBusy。`--track_frame_type` 为 Beta，依赖驱动/应用事件，不保证识别所有生成帧。`--etl_file` 可用于以后重放有完整提供程序的 ETL。
- [服务与 API](https://github.com/GameTechDev/PresentMon/blob/v2.6.1/IntelPresentMon/PresentMonAPI2/PresentMonAPI.h)：已查 C 头文件，未部署服务。`pmOpenSession`、`pmStartTrackingProcess` 后可用 `pmRegisterFrameQuery`/`pmConsumeFrames` 取逐帧记录，`pmRegisterDynamicQuery`/`pmPollDynamicQuery` 取窗口指标。后续实时模式评估服务部署、能力枚举、版本适配和厂商遥测覆盖；当前 CLI 不依赖服务。另一选择是集成原生 PresentMon Analysis，代价是构建和跟进上游 ETW 解码变化。
- [官方限制](https://github.com/GameTechDev/PresentMon/blob/v2.6.1/README.md)：HAGS/HWS 下 GPU 执行时间可能偏晚或偏大，误差依设备和工作负载变化，不能固定减常数。DxgKrnl 队列事件不等于硬件时间戳；跨适配器、合成、异步队列及事件丢失都可能影响归因。外部工具无法通用地在游戏命令流插入 GPU timestamp，后续在受控程序或插件中用校准查询交叉验证。未测出误差前不承诺精度百分比。

## D02 先用低权限基线，另建调度源

原型用 .NET 10 管理 CLI 和 [线程累计时间](https://learn.microsoft.com/en-us/windows/win32/api/processthreadsapi/nf-processthreadsapi-getthreadtimes)，减少原型部署依赖。样本出现 15.625 ms 量化，100 ns 是字段单位而非精度。仅用于窗口累计和候选线程排序。高频内核回调仍计划 C++20。

Windows [CSwitch 36](https://learn.microsoft.com/en-us/windows/win32/etw/cswitch) 提供切入/切出 TID、旧状态和等待原因；[ReadyThread 50](https://learn.microsoft.com/en-us/windows/win32/etw/readythread) 提供被唤醒 TID，需注意换入导致重复通知。计划使用 [系统跟踪标志](https://learn.microsoft.com/en-us/windows/win32/api/evntrace/ns-evntrace-event_trace_properties) PROCESS、THREAD、CSWITCH、DISPATCHER，QPC 时钟和原始时间戳。事件是系统范围的，不能只按事件头 PID 过滤；本地筛选目标生命周期后才持久化。核查权限和 EventsLost、RealTimeBuffersLost。普通用户可在本机录制图形事件不代表可启用内核调度跟踪。

即使没有事件丢失，调度也不能识别全部自旋、用户态任务、锁拥有者、游戏逻辑、帧生成或具体 I/O 依赖。相同帧间隔可由主动限速、显示背压或计算产生。没有可信校准前保持 UNKNOWN，不制造置信度。

## D03 UE 是增强与校准源，不是依赖

UE 5.8.4 参考位置：UnrealClient.cpp、GPUProfiler.h、RHIGlobals.h、D3D12RHI.cpp。候选 GGameThreadTime、GGameThreadTimeCriticalPath、GRenderThreadTime、GRenderThreadTimeCriticalPath、GRHIThreadTime、RHIGetGPUFrameCycles()、GRHIGPUFrameTimeHistory。授权后仅在 Test 中验证模块导出、计时单位、等待是否计入、GPU 延迟与帧号；不可导出时优先公开接口，不能把同名计数器视为地面真值。