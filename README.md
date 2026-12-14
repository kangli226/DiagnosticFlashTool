# DiagnosticFlashTool

DiagnosticFlashTool 是用于汽车 ECU 诊断和 BOOT 固件刷写的 Windows 桌面工具，基于 .NET 10、C# 和 WPF/MVVM，使用官方 Fluent 亮色主题。

在同一个主窗口内，从「刷写项目」查看流程、连接设备和执行刷写，从「工具与设置」进入项目与 BOOT 流程配置、报文监控和操作日志。

固件支持 S19、SREC、MOT、Intel HEX 和 BIN。通信支持经典 CAN 和兼容适配器上的 CAN FD，也可通过 Mock 离线验证流程。[软件功能说明](docs/软件功能说明.md)

## 快速开始

在 Windows x64 上安装仓库指定的 .NET 10 SDK，从仓库根目录构建并启动主程序。[global.json](global.json)

```powershell
dotnet build src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj -c Debug
dotnet run --project src/DiagnosticFlashTool.App -c Debug --no-build
```

### 使用 Mock 离线验证

1. 在「工具与设置 → 系统设置 → CAN 适配器设置」中，将设备类型设为 `Mock`。
2. 在「刷写项目」中打开测试项目的「固件刷写」页，确认关联的 BOOT 流程，为各下载步骤选齐所需固件。
3. 连接设备并点击「开始刷写」，查看进度和结果。操作记录可在「工具与设置 → 操作日志」中查看。

需要新增项目或编辑流程时，在「系统设置 → 权限设置」中切换到系统管理员角色，再打开「项目配置」或「流程配置」。[Mock 功能验收](docs/软件功能说明.md#112-mock-功能验收)

## 自动化测试

```powershell
dotnet test DiagnosticFlashTool.slnx -c Debug
```

解决方案的自动化测试覆盖工作区导航、刷写会话、协议、固件状态和配置读写。[测试项目](tests/)

## 主程序代码结构

| 项目 | 职责 |
| --- | --- |
| [DiagnosticFlashTool.UI](src/DiagnosticFlashTool.UI/) | 可复用的 WPF 主题资源、按钮/输入/表格/卡片样式和通用控件 |
| [DiagnosticFlashTool.App](src/DiagnosticFlashTool.App/) | WPF 主程序和 MVVM 界面状态 |
| [DiagnosticFlashTool.Core](src/DiagnosticFlashTool.Core/) | CAN 抽象、ISO-TP、UDS、固件解析和刷写执行 |
| [DiagnosticFlashTool.Infrastructure](src/DiagnosticFlashTool.Infrastructure/) | JSON 配置仓储、Mock 和 ZLG 设备实现 |

## 配置位置

默认数据目录为 `%AppData%\DOTRUST\DiagnosticFlashTool\`，包含 `projects.json`、`Boot/`、`Scripts/` 和 `settings.json`。可以在系统设置中更改数据目录。

保存已有 BOOT JSON 时只更新 `flow`，保留 `scripts` 和其他未编辑字段。[数据与持久化](docs/软件功能说明.md#9-数据与持久化)

## 发布与台架验收

```powershell
dotnet publish src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj -c Release -p:PublishProfile=Folder-win-x64
```

交付 `artifacts/publish/DiagnosticFlashTool/` 的完整目录，目标机需要 x64 .NET 10 Desktop Runtime。使用 ZLG 设备时，安装对应驱动并保留发布目录中的 `resources/native/`。[目标机验收](docs/发布与验收说明.md#3-目标机验收)

给操作人员交付时，可将选定项目发布为 `DiagnosticFlashTool.FlashProjects.exe`。独立版复用主程序的固件刷写、只读流程、操作日志和适配器设置，启动时读取随包提供的项目及 BOOT 配置。[刷写项目独立版](docs/发布与验收说明.md#4-刷写项目独立版)

## 文档

- 功能范围、已知限制、Mock 和台架验收。[软件功能说明](docs/软件功能说明.md)
- 功能模块、程序集依赖、流程、时序、类图和状态图。[设计图集](docs/设计图集.md)
- 模块接口、配置持久化、刷写执行、诊断时序与异常处理。[软件详细设计说明书](docs/软件详细设计说明书.md)
- 主窗口、页面导航、共享样式和界面验收。[界面设计规范](docs/界面设计规范.md)
- 页面骨架、表单、表格、日志和按钮的 XAML 示例。[界面设计模板](docs/界面设计模板.md)
- 发布命令、运行时和目标机验收。[发布与验收说明](docs/发布与验收说明.md)

### 历史记录

- 全部改动的按日记录，按新增 / 变更 / 修复 / 移除 / 文档分类。[更新日志](CHANGELOG.md)
- 桌面改版、Shell 演进、样式调整及当时的验收结果。[界面设计变更记录](docs/界面设计变更记录.md)
- 功能缺口分析、改造批次和后续 UI 维护建议。[改造建议与功能缺口分析](docs/改造建议与功能缺口分析.md)
