# DiagnosticFlashTool

DiagnosticFlashTool 是用于汽车 ECU 诊断和 BOOT 固件刷写的 Windows 桌面工具，基于 .NET 10、C# 和 WPF/MVVM，使用官方 Fluent 亮色主题。

在同一个主窗口内，从「刷写项目」查看流程、连接设备和执行刷写，从「工具与设置」进入项目与 BOOT 流程配置、报文监控和操作日志。

固件支持 S19、SREC、MOT、Intel HEX 和 BIN。通信支持经典 CAN 和兼容适配器上的 CAN FD，也可通过 Mock 离线验证流程。[软件功能说明](docs/01_需求文档/软件功能说明.md)

## 快速开始

在 Windows x64 上安装仓库指定的 .NET 10 SDK，从仓库根目录构建并启动主程序。[global.json](global.json)

```powershell
dotnet build src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj -c Debug
dotnet run --project src/DiagnosticFlashTool.App -c Debug --no-build
```

### 使用 Mock 离线验证

首次演练请使用隔离的测试配置。可按[用户操作手册](docs/05_用户文档/用户操作手册.md)准备 Bench_A 和四字节样本。当前仓库随包的 4 份 BOOT 均缺少显式 CRC 校验步骤，不能直接用于成功演练。[随包项目适配记录](docs/06_项目交付/随包项目适配记录.md)

1. 在「系统设置 → CAN 适配器」中选择 `Mock`，点击「检测设备」确认模拟设备和通道。
2. 在「刷写项目」中打开测试项目的「固件刷写」页，在总览核对完整流程，为各下载步骤选齐所需固件。项目下的「刷写配置」可查看安全文件、协议、时间和 CAN ID，通用版管理员可保存修改。
3. 连接设备并点击「开始刷写」，查看进度和结果。操作记录可在「工具与设置 → 操作日志」中查看。

需要新增项目或编辑流程时，在「系统设置 → 常规与权限」中切换到系统管理员角色，再打开「项目配置」或「流程配置」。[Mock 功能验收](docs/01_需求文档/软件功能说明.md#112-mock-功能验收)

### 对比系统设置页面

运行以下命令，可在「优化后原型」和「原版问题标注」之间切换。预览使用隔离的 Mock 工作区，侧栏演示选中状态，设备检测和文件维护均为模拟操作。

```powershell
dotnet run --project tools/ui-preview -- --settings-review
```

## 自动化测试

```powershell
dotnet test DiagnosticFlashTool.slnx -c Debug
```

自动化测试使用临时配置目录。[操作日志页测试](tests/DiagnosticFlashTool.App.Tests/SystemLogTests.cs)覆盖跨项目记录、筛选计数、暂停与文件导出。[开发者选项测试](tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs)使用 Mock 验证会话、手工发帧及 CAN、UDS 记录，结果见[测试文档](docs/README.md#4-测试文档)。

## 主程序代码结构

| 项目 | 职责 |
| --- | --- |
| [DiagnosticFlashTool.UI](src/DiagnosticFlashTool.UI/) | 可复用的 WPF 主题资源、按钮/输入/表格/卡片样式和通用控件 |
| [DiagnosticFlashTool.App](src/DiagnosticFlashTool.App/) | WPF 主程序和 MVVM 界面状态 |
| [DiagnosticFlashTool.Core](src/DiagnosticFlashTool.Core/) | CAN 抽象、ISO-TP、UDS、固件解析和刷写执行 |
| [DiagnosticFlashTool.Infrastructure](src/DiagnosticFlashTool.Infrastructure/) | JSON 配置仓储、Mock 和 ZLG 设备实现 |

## 配置位置

默认数据目录为 `%AppData%\DOTRUST\DiagnosticFlashTool\`，包含 `projects.json`、`Boot/`、`Scripts/` 和 `settings.json`。可以在系统设置中更改数据目录。

保存已有 BOOT JSON 时只更新 `flow`，保留 `scripts` 和其他未编辑字段。[数据与持久化](docs/01_需求文档/软件功能说明.md#9-数据与持久化)

## 发布与台架验收

```powershell
dotnet publish src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj -c Release -p:PublishProfile=Folder-win-x64
```

交付 `artifacts/publish/DiagnosticFlashTool/` 的完整目录，目标机需要 x64 .NET 10 Desktop Runtime。使用 ZLG 设备时，安装对应驱动并保留发布目录中的 `resources/native/`。[目标机验收](docs/06_项目交付/发布与验收说明.md#3-目标机验收)

给操作人员交付时，可将选定项目发布为 `DiagnosticFlashTool.FlashProjects.exe`。独立版复用主程序的固件刷写、只读的刷写配置、操作日志和适配器设置，启动时读取随包提供的项目及 BOOT 配置。[刷写项目独立版](docs/06_项目交付/发布与验收说明.md#4-刷写项目独立版)

## 文档

- [文档总索引](docs/README.md)按角色和任务导航。查询每个功能的输入、限制、输出与权限，可直接打开[功能清单和输入字典（Excel）](docs/01_需求文档/功能清单.xlsx)。
- 用户场景、版本权限、刷写条件与验收用例。[产品需求文档（PRD）](docs/01_需求文档/PRD.md)
- 功能范围、已知限制、Mock 和台架验收。[软件功能说明](docs/01_需求文档/软件功能说明.md)
- 功能模块、程序集依赖、流程、时序、类图和状态图。[设计图集](docs/02_设计文档/设计图集.md)
- 模块接口、配置持久化、刷写执行、诊断时序与异常处理。[软件详细设计说明书](docs/02_设计文档/软件详细设计说明书.md)
- 主窗口、页面导航、共享样式和界面验收。[界面设计规范](docs/02_设计文档/界面设计规范.md)
- 页面骨架、表单、表格、日志和按钮的 XAML 示例。[界面设计模板](docs/02_设计文档/界面设计模板.md)
- 发布命令、运行时和目标机验收。[发布与验收说明](docs/06_项目交付/发布与验收说明.md)

### 历史记录

- 全部改动的按日记录，按新增 / 变更 / 修复 / 移除 / 文档分类。[更新日志](CHANGELOG.md)
- 桌面改版、Shell 演进、样式调整及当时的验收结果。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)
- 功能缺口分析、改造批次和后续 UI 维护建议。[改造建议与功能缺口分析](docs/07_开发维护与历史/改造建议与功能缺口分析.md)
