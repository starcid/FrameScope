# 架构与协议

## 责任边界

当前数据流：指定 PID → .NET 10 命令行控制器 → 独立 PresentMon CLI 与 Windows 线程计数 → 本地 Session → 离线 Replay。源数据和汇总分离。仅 Shared、Collector、Tests 已有代码。

计划：Collector 原生 C++20 消费高频 ETW；Client 用 C# WPF 管理发现、会话、授权及上传。可选 Plugins/UnrealEngine 提供引擎标记。Server 用 ASP.NET Core；Web 用 React、TypeScript、ECharts。PostgreSQL 保存元数据、索引、汇总；原始压缩块进对象存储或私有文件卷。Docker Compose 私有部署。分析器只消费版本化记录，在线和回放共享逻辑，算法版本独立于采集格式。

## 离线客户端目标（未实现）

Windows x64 自包含客户端为主入口，命令行仅辅助开发和自动化。C++20 原生核心直接实时消费 Windows ETW 事件，不先生成整机 ETL，也不依赖 PresentMon。ETW 是事件跟踪机制，ETL 是可选的事件日志文件；将来可按需评估诊断导出，不作为本地分析前提。系统计数器、进程和设备 API 提供补充样本，后续 UE 标记仅来自 Test 构建。

一次会话是同一时间轴上的多路性能记录，不是视频或游戏存档。保留目标进程的原始事件字段、样本、关联标识、来源、QPC 频率、时钟校准和缺口；按时间分块无损归档，索引与派生结果可重建。Overlay 读轻量摘要，时间标记写入同一会话。停止后本地按时间范围读取并重算，不能恢复从未采集的事件。界面使用“开始采集 / 停止采集 / 历史记录 / 查看时间线 / 重新分析”。新格式须独立版本化，不将 v1 快照解释为调度区间。

## 本地 v1

以 [共享记录](../Shared/Contracts.cs) 为准，JSON 属性使用 PascalCase。会话目录名为随机 GUID，文件仅保存在本地：

| 文件 | 语义 |
|---|---|
| session.json | Version、Id、PID 与进程创建 UTC、近似 UTC/QPC 锚点、Frequency Hz、TargetFps、Source、PresentMon ExitCode，null 为未完成 |
| frames.csv | 官方默认格式原样保存，TimeInQPC 为 Present 时间，CPUStartQPC 单独保留；行序、交换链、FrameType、显示状态均不丢弃 |
| threads.jsonl | 每行一次扫描，BeginQpc/EndQpc、Unreadable 和各线程 Qpc、Tid、CreatedUtcTicks、Cpu100ns；不是原子快照 |
| presentmon.log | CLI 标准错误；控制台还可能有其他消息 |

只以同机同启动周期 QPC 做时间差。UTC 仅展示和跨端粗对齐，不能替代 QPC。线程采样覆盖启动/排空期，不等于帧窗口。当前保存的是源 CSV 和计数快照，不含 ETL，不能重建未录制的调度事件。回放拒绝未知版本或未完成会话。未来新增来源能力表、设备/驱动、丢失区间、时钟校准误差和过滤策略；主版本不兼容拒绝，次版本跳过未知可选字段。Web 中 64 位时标和地址使用十进制字符串避免精度损失。

## 计划中的接口

- 调度源：进程/线程创建退出与 rundown 建立归属；按处理器配对 CSwitch，再按线程生命周期合并迁移；ReadyThread 标记唤醒。按事件时间有界重排，丢事件、矛盾状态及截断区间记 unknown，不能跨缺口补齐。采集线程只写有界缓冲；持久化侧统计积压和丢失。GPU 源保留适配器、上下文、队列、区间和关联标识。
- UE：每实例以 PID、进程创建时间和随机实例 ID 注册当前用户 ACL 的 Named Pipe，协商版本、能力、QPC 和共享内存名称。每生产线程独立有界环形缓冲，序号检测覆盖，后台汇聚；无订阅不生产高频数据。心跳失效关闭自己的映射，回退 Universal。保留引擎帧号、GPU 查询延迟和原始单位，先校准再关联。
- 上传 v1 草案：HTTPS，项目范围的短期凭据，POST /v1/projects/{project}/sessions 注册客户端生成的 Session ID 和元数据；PUT .../sessions/{id}/streams/{stream}/chunks/{sequence} 上传 UploadChunk 描述和压缩体，QPC 区间左闭右开，Bytes 和 SHA-256 对压缩体计算。相同键同摘要幂等成功，不同摘要冲突；服务端鉴权、限流、限制解压大小并校验摘要。POST .../sessions/{id}/complete 提交各流序号范围，缺块返回列表，完整后再发布报告。
- 客户端本地队列持久化确认位置，离线或暂时失败指数退避加抖动，鉴权失败暂停；实时和结束后共用协议。默认不上传路径、栈、符号和无关进程信息；加密存储、项目隔离、分享过期与撤销、审计、删除及保留期策略。未经配置不联网上传。
- 深度流 StackSample 需配套时变模块映射、构建标识、PDB GUID/age、采样周期和丢失率；离线符号化，不在热路径解析。按 QPC 与线程关联，未解析地址保留为未知。