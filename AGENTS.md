# AGENTS.md

## 项目概览

DiagnosticFlashTool 是用于汽车 ECU BOOT 诊断和固件刷写的 Windows 桌面工具。应用开发技术栈限于 **.NET 10、C#、WPF 与 XAML（MVVM）**。JSON、MSBuild（`.slnx`）和 PowerShell 用于配置、构建与验证。

| 源码项目 | 职责 | 直接依赖的仓库程序集 |
| --- | --- | --- |
| [DiagnosticFlashTool.Core](src/DiagnosticFlashTool.Core/) | CAN 抽象、ISO-TP、UDS、固件解析和通用刷写流程执行 | 无 |
| [DiagnosticFlashTool.SeedKey](src/DiagnosticFlashTool.SeedKey/) | 可复用的供应商 Seed&Key DLL 配置、Worker 客户端和进程通信协议 | 无 |
| [DiagnosticFlashTool.Infrastructure](src/DiagnosticFlashTool.Infrastructure/) | JSON 仓储、Mock 和 ZLG CAN 设备、外部 Seed&Key DLL 算法适配 | Core、SeedKey |
| [DiagnosticFlashTool.Application](src/DiagnosticFlashTool.Application/) | 可复用的设备连接与刷写会话编排 | Core、Infrastructure、SeedKey |
| [DiagnosticFlashTool.UI](src/DiagnosticFlashTool.UI/) | 可供 WPF 程序复用的 Fluent 主题、语义样式、控件与行为 | 无 |
| [DiagnosticFlashTool.App](src/DiagnosticFlashTool.App/) | 通用主程序与刷写项目独立版共用的应用界面、Shell 和 MVVM 状态 | Application、Core、Infrastructure、UI |
| [DiagnosticFlashTool.SeedKeyWorker](src/DiagnosticFlashTool.SeedKeyWorker/) | 在独立 x86 或 x64 进程中调用供应商 Seed&Key DLL | SeedKey |

功能范围与两种发布入口见 [README.md](README.md)。

## 构建与运行

在 Windows 上从仓库根目录运行命令，SDK 版本见 [global.json](global.json)。

```powershell
dotnet build DiagnosticFlashTool.slnx -c Debug
dotnet run --project src/DiagnosticFlashTool.App
```

主程序的 Debug 产物为 `src/DiagnosticFlashTool.App/bin/Debug/net10.0-windows/DiagnosticFlashTool.exe`。独立版使用 App 的 `FlashProjects` 构建配置。[刷写项目独立版](docs/发布与验收说明.md#4-刷写项目独立版)

## 代码约定

### 技术栈与 C#

- 仅使用明确适用于 C#/.NET/WPF 且符合本仓库技术栈的专用技能、规范和模板，使用前核对适用范围。没有匹配项时，依据本文件、仓库文档、现有源码和微软 .NET/WPF 官方规范执行。确实无法在该技术栈内完成时，停止相关实现并说明冲突。
- 通用协议与刷写执行放 Core，保持纯 `net10.0` 且无外部依赖。可复用的会话编排放 Application。硬件接口定义在 Core，实现放 Infrastructure，例如 `ICanDevice` 与 `MockCanDevice`、`ZlgCanDevice`。
- 使用文件范围命名空间 `namespace DiagnosticFlashTool.X;`，类默认 `sealed`，简单不可变模型用 `record`。保持 `Nullable` 和 `ImplicitUsings` 启用。
- 默认使用具体类型。有实际调用需求时再使用接口，例如需要替换实现、接收多种集合类型或遵守框架契约。
- 注释用于解释设计原因、关键约束和容易误用的边界。代码行为变化时，同步更新相关注释。
- 公开 API 有特殊调用要求时，用 `///` XML 文档注释说明相关参数、返回值或异常行为。

### MVVM 与 WPF

- WPF 界面必须遵循 MVVM 模式。View 负责界面呈现和视图特有的交互，ViewModel 负责界面状态和命令。
- ViewModel 继承 `ObservableObject`，用 `SetProperty<T>(ref field, value)` 发送通知，使用 `ObservableCollection<T>` 并用 `[]` 初始化。通用 App 沿用 `MainViewModel` 构造函数中的手动装配方式，不引入 DI 容器。
- 同步命令用 `RelayCommand`，异步命令用防重入的 `AsyncRelayCommand`（`Func<CancellationToken, Task>`）。长操作传递取消令牌，保持 UI 线程可响应。托盘回调经 `Dispatcher.Invoke` 切回 UI 线程（见通用 App 的 `MainWindow`）。
- 通用 App 的新页面接入 Shell 导航（`ShellPage` 和 `MainViewModel.SelectedShellPage`），事件处理沿用 `Views/*.xaml.cs`。新增 UI 文案用中文，WPF 类型沿用通用 App 的全局别名。[GlobalUsings.cs](src/DiagnosticFlashTool.App/GlobalUsings.cs)
- 使用 .NET 10 WPF 官方 Fluent 主题和 `DiagnosticFlashTool.UI` 的语义资源。通用 App 在 `App.xaml` 合并 `Styles/AppStyles.xaml`，再由该入口合并 `DiagnosticFlashTool.UI/Styles/ComponentStyles.xaml` 与应用专属 Shell、状态和日志样式。图标控件 `FluentIcon` 位于 UI 项目，使用 Segoe Fluent Icons 并回退到 Segoe MDL2 Assets。禁止重新引入 MaterialDesign 控件主题或图标依赖。

### 界面修改流程

- 新建或修改任何可见 UI 前，必须完整阅读界面设计规范，核对相关页面和 `Styles/` 资源后选定模板。编辑前在工作进度中说明页面类型、参考页面、复用资源、关键交互与状态，以及确有必要的偏离。局部修复可精简说明，仍需核对相邻布局和样式。[界面设计规范](docs/界面设计规范.md)
- 新页面从标准骨架和最接近的现有页面开始，复用样式、控件和模板。禁止复制样式定义、硬编码颜色或为单页重复创建已有控件模板。颜色、尺寸、间距和控件状态以当前 XAML 资源字典为准。发现文档与实现不一致时，同步修正文档或记录有意偏离。
- 同一新视觉或布局模式用于两处及以上时，按依赖选用共享资源目录。通用 WPF 样式和控件位于 `DiagnosticFlashTool.UI/Styles/` 与 `DiagnosticFlashTool.UI/Controls/`，应用业务样式和控件位于 `DiagnosticFlashTool.App/Styles/` 与 `DiagnosticFlashTool.App/Views/Controls/`。长表格和长列表默认用 `ScrollViewer.VerticalScrollBarVisibility="Hidden"` 保留滚轮、触控板和键盘滚动，需要显式滚动提示或滑块定位时按规范说明并验证。

## 测试与验证

- 会话编排、协议和配置等逻辑的测试位于 [DiagnosticFlashTool.Application.Tests](tests/DiagnosticFlashTool.Application.Tests/)。
- 通用 WPF 工具的导航与状态测试位于 [DiagnosticFlashTool.App.Tests](tests/DiagnosticFlashTool.App.Tests/)。
- 离线功能验证使用 `Mock` 设备。修改 CAN、UDS 或刷写逻辑后，建议用 Mock 跑通典型流程。
- 涉及可见 UI 时，至少执行一次 Debug 构建，按界面规范在最小窗口中检查常规、空数据、忙碌/禁用和错误等适用状态，确认无裁切、遮挡或文本溢出。无法运行的检查在交付说明中列出。

```powershell
# 运行解决方案中的全部测试
dotnet test DiagnosticFlashTool.slnx -c Debug
# 指定测试项目，并按需用 --filter 缩小范围
dotnet test tests/DiagnosticFlashTool.App.Tests/DiagnosticFlashTool.App.Tests.csproj -c Debug --filter 'FullyQualifiedName~WorkspaceNavigationTests'
```

## 配置与硬件约束

### 配置与 JSON

- 配置模型用 `[JsonPropertyName("...")]` 显式映射，以该映射为准，尤其是 `ProjectConfigEntry`。JSON 使用 `PropertyNameCaseInsensitive = true` 和 `WriteIndented = true`，BOOT 配置另启用 `ReadCommentHandling = JsonCommentHandling.Skip` 和 `AllowTrailingCommas = true`。
- **保存已有 BOOT JSON 时，`JsonBootConfigRepository.Save` 只重写 `flow` 数组，保留 `scripts` 和所有未编辑字段。**
- 配置路径统一经 `AppConfigurationPaths`，默认运行目录为 `%AppData%\DOTRUST\DiagnosticFlashTool`，包含 `projects.json`、`Boot/`、`Scripts/` 与 `settings.json`。系统设置切换数据根目录时，未单独指定的配置路径随之切换，原目录保留。默认目录中的 `data-location.json` 只记录数据根目录入口，安装包的 `resources/configs` 只补充缺失的配置。
- 刷写项目独立版直接读取发布目录中的 `resources/configs/projects.json` 与 `Boot/`，本机设置和默认日志位于 `%AppData%\DOTRUST\DiagnosticFlashTool.FlashProjects`。

### CAN、UDS 与刷写

- 用 `CanDeviceFactory.Create(deviceType)` 创建设备，ZLG 型号和兼容映射见 `ZlgDeviceCatalog`。**`ZlgCanDevice` 必须先设置原生 DLL 搜索路径，再打开设备。** 保留 `resources/**` 的 `CopyToOutputDirectory=PreserveNewest` 拷贝规则，包括输出目录 `resources/native` 下的 `ControlCAN.dll` 和 `kerneldlls`。
- `UdsClient` 基于 `IsoTpTransport`，保留 `SendAsync` 对 `0x78` pending 响应的轮询等待。
- 安全访问 `0x27` 经 `SeedKeyAlgorithmRegistry` 按名解析，默认 `AES128_OneFunc`，名称不区分大小写。扩展算法实现 `ISeedKeyAlgorithm` 并注册。
- 固件解析通过 `FirmwareLoader` 处理 S19/SREC/MOT、Intel HEX 和 BIN。刷写由 `FlashFlowExecutor` 按 `flow` 执行 `DownloadDriver`、`DownloadApplication` 或普通 UDS 步骤。

## 安全注意事项

- 真实凭据和生产密钥留在仓库之外。提交或共享诊断日志和配置样例时使用脱敏数据。
- 部署供应商 Seed&Key DLL 或接入实车台架时，核对对应构建的环境与验证步骤。[实车与外部 DLL 验收](docs/软件功能说明.md#113-实车与外部-dll-验收)

## 变更记录

- 任何文件改动——源码、样式、配置、文档、目录结构和删除——都要在根目录 [CHANGELOG.md](CHANGELOG.md) 的 `## [Unreleased]` 下按分类追加一条，并与改动同一次提交，不允许改完再补。
- 分类用 `### 新增` / `### 变更` / `### 修复` / `### 移除` / `### 文档`，只写用得到的。条目前写本地日期 `YYYY-MM-DD`（Asia/Shanghai），句式是「做了什么 + 为什么 + 影响范围」，影响范围列到文件或目录级。
- 已提交的历史条目只允许改错别字，纠错另起一条。删除或改名要写明原路径和新路径。
- `.githooks/pre-commit` 拒绝「改了文件但没暂存 `CHANGELOG.md`」的提交，仓库已启用 `git config core.hooksPath .githooks`，换克隆后要重新执行一次。跑不了钩子的环境用 `powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-changelog.ps1` 自查，输出必须是「通过」；该脚本必须保存为 UTF-8 with BOM，否则 Windows PowerShell 5.1 会把中文按 GBK 解析而报语法错误。钩子被触发时补写条目再提交，不用 `git commit --no-verify`；确需跳过时在提交说明里写明原因。
- 界面改动的设计层细节仍写在 [界面设计变更记录](docs/界面设计变更记录.md)，CHANGELOG 只记一行结论并链接该文档，不重复叙述。

## 提交与 PR

- 自动生成或建议的 Git 提交信息使用中文 Conventional Commits。首行使用 `<type>(<scope>): <中文主题>`，无明确范围时用 `<type>: <中文主题>`，冒号后保留一个空格。
- `type` 使用小写 `feat`、`fix`、`refactor`、`style`、`perf`、`test`、`docs`、`build`、`ci`、`chore` 或 `revert`。主题用祈使式，准确描述改动，控制在 72 个字符以内，末尾省略结束标点。
- 正文与首行空一行，用中文说明内容和原因，多项用 `-` 分行。破坏性变更在首行冒号前加 `!`，并在正文用 `BREAKING CHANGE:` 说明影响和迁移方式。
- 提交示例包括 `feat(刷写): 支持 BIN 固件校验`、`fix(配置): 保存流程时保留传输参数`、`refactor(ui): 重构日志列表布局`。
- PR 描述可记录改动范围、验证命令和实际结果。
