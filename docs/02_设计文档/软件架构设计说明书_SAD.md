# 软件架构设计说明书（SAD）

**DFT-SAD-001　1.0　2026-12-22**　当前工作区的系统边界、程序集依赖和运行方式。类型、方法与内部约束参见[详细设计](软件详细设计说明书.md)和[设计图集](设计图集.md)。

## 1. 运行边界

通用版与独立版都以一个 Windows x64 WPF 进程承载用户界面、项目管理和刷写会话。主程序读写本机文件，使用 Mock 或 ZLG 适配器。只有需要外部算法的调用才启动对应位数的 Worker。生产密钥和授权资料由项目方在仓库外管理。

```mermaid
flowchart LR
  User[操作人员] --> App[App 桌面程序]
  App --> UI[UI 共享 WPF 控件]
  App --> Application[Application 会话服务]
  App --> Core[Core 模型与执行器]
  App --> Infra[Infrastructure 设备与文件]
  Application --> Core
  Application --> Infra
  Application --> SeedKey[SeedKey 客户端与协议]
  Infra --> Core
  Infra --> SeedKey
  Infra --> Files[(本机配置与固件资源)]
  Infra --> Bus[Mock 或 ZLG]
  Bus --> ECU[目标 ECU 或模拟应答]
  SeedKey -. 标准输入输出 .-> Worker[SeedKeyWorker 独立进程]
  Worker --> DLL[授权供应商 DLL]
```

上图表达主要调用与数据流。编译引用以下表为准。Worker 复用 SeedKey 的协议类型，主进程通过标准流与 Worker 交换单次请求和结果。

## 2. 程序集及变更位置

| 程序集，省略 DiagnosticFlashTool 前缀 | 直接引用的仓库项目 | 职责 |
| --- | --- | --- |
| [App](../../src/DiagnosticFlashTool.App/) | Application、Core、Infrastructure、UI | 入口、Shell、页面、ViewModel、角色及导航、预检、状态与日志 |
| [UI](../../src/DiagnosticFlashTool.UI/) | 无 | WPF Fluent 语义资源、共享样式、控件与交互行为 |
| [Application](../../src/DiagnosticFlashTool.Application/) | Core、Infrastructure、SeedKey | 设备生命周期与操作互斥、装配传输和执行上下文 |
| [Core](../../src/DiagnosticFlashTool.Core/) | 无 | 配置模型、模板与校验、固件、执行器、CAN 抽象、ISO-TP、UDS 及算法接口 |
| [Infrastructure](../../src/DiagnosticFlashTool.Infrastructure/) | Core、SeedKey | JSON 仓储、设备工厂、Mock、ZLG 原生适配与项目 DLL 适配 |
| [SeedKey](../../src/DiagnosticFlashTool.SeedKey/) | 无 | DLL 选项、Worker 客户端、架构检查与进程协议 |
| [SeedKeyWorker](../../src/DiagnosticFlashTool.SeedKeyWorker/) | SeedKey | 独立 x86 或 x64 进程加载授权 DLL，返回调用结果 |

Core 为纯 net10.0，设备实现依赖其 `ICanDevice` 抽象。App 和 UI 依赖 Windows WPF。应用显式装配可复用组件，便于隔离测试。设备或协议变化优先沿各自接口定位，避免把原生依赖带进 Core。

从仓库根执行 `powershell -NoProfile -ExecutionPolicy Bypass -File tools/check-project-references.ps1`，核对解决方案源码项目的直接引用方向、可空、隐式 using 和 SDK 分析器。默认检查 Debug，可用 `-Configuration Release` 或 `-Configuration FlashProjects` 检查条件引用。

## 3. 四条主要运行路径

### 3.1 启动和项目切换

[MainViewModel](../../src/DiagnosticFlashTool.App/ViewModels/MainViewModel.cs) 手动装配工作区、校验器、会话和页面。`ConfigurationSnapshotLoader` 读取项目、BOOT、文件状态和算法清单，`WorkspaceViewModel` 负责应用快照、恢复选择和通知页面。`CanAdapterSettings` 管理适配器、通道和波特率选项。`ProjectNavigationList` 同步侧栏项目分组和筛选，`ShellStatusBar` 计算设备、项目和执行状态文本。项目切换先处理未保存编辑，再同步导航和流程。详见[启动文件读取流程](启动文件读取流程.md)。

### 3.2 配置与保存

项目编辑修改表单副本，流程编辑可暂存草稿。`BootFlowValidator.ValidateInput` 检查节点输入，`ValidateAppFlow` 复用模板与执行校验。保存已有 BOOT 时只更新 `flow`，保留原键拼写和其他字段。若有多个大小写等价的流程键，拒绝保存。

[JsonConfigFile](../../src/DiagnosticFlashTool.Infrastructure/Configuration/JsonConfigFile.cs) 为 BOOT、整张项目表和局部项目更新在同目录写完临时文件，再替换已有文件或移为新文件。切换数据根时先保存目标设置，入口写入失败会尝试还原。多个文件之间没有统一事务保证，维护前应备份。

### 3.3 设备与执行

1. `CanDeviceFactory` 创建设备。ZLG 在打开设备前配置原生库搜索路径。检测和正式连接独立。会话服务管理打开、互斥和释放。 断开后按会话实际连接状态更新界面，区分等锁取消和释放失败。
2. 固件刷写页与开发者选项共享 `FlashSessionViewModel`。预览和启动均调用 `ProjectFirmwareValidator` 校验固件。执行前重读流程、核对预览、重建项目算法表并重新解析固件，再构建 `FlashExecutionRequest`。
3. `FlashSessionService` 的已加载请求入口核对连接通道，装配 `IsoTpTransport`、`UdsClient` 和 `FlashFlowExecutor`。另一入口接收 `FlashSessionOptions`，由类库校验选项和加载文件。桌面应用传入项目的 P2、P2* 和 S3 Client 配置，仅正周期启动 Tester Present 调度。
4. 执行器按数组顺序分派普通 UDS 与下载节点。下载器按地址块执行，计入已确认字节。`UdsClient` 将 Pending 和最终响应串行交给观察方。运行变量由下载产生，后续显式校验步骤使用。详见[通信说明](../03_配置与协议/通信协议说明书.md)。

### 3.4 日志、取消和退出

刷写进度和诊断通知由界面线程更新。CAN 原始报文、UDS 记录和操作日志的筛选与导出规则见[数据字典](../03_配置与协议/数据字典与配置文件说明书.md)。日志优先采用事件传入的级别。文件写入或过期清理失败时更新设置页的路径警告，避免递归写入，内存日志继续工作。

`AsyncRelayCommand` 为每次执行分配取消令牌并阻止重入。主动取消手动发送不产生失败日志。停止刷写后执行器按传输和会话状态尽力收尾。真正退出时等待运行中的命令结束并释放会话，隐藏到托盘保留进程。

## 4. 故障隔离与验证

| 变化或故障 | 受影响范围 | 核查入口 |
| --- | --- | --- |
| 路径、项目或共享流程变更 | 关联项目、当前预览、固件选择 | TC01–TC20、TC46–TC49，检查实际文件 |
| CAN 能力、ISO-TP 和 UDS 时序 | 连接、下载、响应和收尾 | TC21–TC23、TC27–TC36、TC50–TC53 |
| 原生库架构或调用错误 | 当前项目算法调用和任务结果 | TC19、TC51。进程隔离不提供供应商代码可信性保证 |
| 导航、诊断和日志变化 | 忙碌互锁、采集、显示与导出 | TC34–TC45，[需求追踪矩阵](../04_测试文档/需求追踪矩阵.xlsx) |
| 发布配置变化 | 文件夹结构、随包项目和偏好隔离 | TC48–TC49，[交付清单](../06_项目交付/版本发布说明/交付清单.md) |

当前已知限制包括流控调度、单凭文件名无法区分完全仿照轮转命名的过期备份，以及原始随包 CRC 校验问题。上线前以项目适配记录和实测为准。
