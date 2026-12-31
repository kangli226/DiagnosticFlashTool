# 更新日志

本文件记录仓库的全部改动。**任何修改都必须在这里追加一条，并与改动同一次提交**；规则见 [AGENTS.md](AGENTS.md) 的「变更记录」一节。
`.githooks/pre-commit` 会拒绝没有同步 `CHANGELOG.md` 的提交，首次使用先执行一次 `git config core.hooksPath .githooks`。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，日期用本地日期（Asia/Shanghai）。
分类：`新增` / `变更` / `修复` / `移除` / `文档`。

---

## [Unreleased]

### 文档

- 2026-12-31 新增 [ViewModels 功能架构与类协作设计图](docs/02_设计文档/diagrams/ViewModels功能架构与类协作设计图.drawio)，便于按功能或文件追踪页面、配置和刷写会话的协作关系，入口见 [设计图集](docs/02_设计文档/设计图集.md#11-viewmodels-功能架构与类协作设计图)。

- 2026-12-31 补充[界面重构前后对比与当前布局图解](docs/07_开发维护与历史/界面设计变更记录.md#18122-界面重构前后对比)，便于对照实际操作反馈和共用样式。影响 `docs/07_开发维护与历史/界面设计变更记录.md` 和 `docs/02_设计文档/diagrams/`。

- 2026-12-31 汇总重构完成范围、剩余风险和两种发布的离线验收结果，便于逐批审阅与回放。影响[代码体检与 UI 盘点](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md#最终回归)及本地 `artifacts/refactor-final/20261231-101312/`。

- 2026-12-31 将配置加载和固件复查链接指向当前实现，并补充流程键冲突、同目录替换及日志故障的处理规则。影响 `docs/02_设计文档/启动文件读取流程.md` 和 `docs/02_设计文档/软件详细设计说明书.md`。

- 2026-12-31 补齐命令取消、日志轮转与故障用例的定位链接，并索引本轮配置和 Mock 回归入口，便于复跑。影响 `docs/07_开发维护与历史/类与方法功能清单.md`。

- 2026-12-31 同步流程编辑、固件校验、异步发送、日志及项目和 BOOT 仓储的入口与源码行号，避免沿用已迁出的方法。影响 `docs/07_开发维护与历史/类与方法功能清单.md`。

- 2026-12-31 按实际装配关系更新异步命令、导航、状态栏、配置快照和设备选项的方法归属，便于从清单定位实现。影响 `docs/07_开发维护与历史/类与方法功能清单.md`。

- 2026-12-31 说明配置写回、会话取消和日志故障的实际行为，并补充依赖检查命令，便于按接口与页面核验。影响 `docs/02_设计文档/软件架构设计说明书_SAD.md` 和 `docs/01_需求文档/软件功能说明.md`。

- 2026-12-31 补齐断开、取消、日志及逐页验收证据，方便按批次核查结果和未覆盖项。影响[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18121-逐页回归)和[代码体检与 UI 盘点](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md#逐页验收记录)。

- 2026-12-30 核对两处刷写入口、配置保存和日志清理的实现，整理风险证据与分批测试建议，供选择重构范围。影响[代码体检与 UI 盘点](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-30 记录重构前的构建、测试与界面基线，并整理 Mock 冒烟清单，便于后续批次复现和比对。影响 `artifacts/refactor-baseline/20261230-1323/`（本地产物，不入库）。

- 2026-12-30 同步[刷写配置页](docs/07_开发维护与历史/界面设计变更记录.md#18110-精简刷写配置页)的实测截图和保存逻辑说明，方便核对固件选择入口与保存范围。影响 `docs/05_用户文档/images/flash-config.png`、`docs/07_开发维护与历史/界面设计变更记录.md` 和 `docs/07_开发维护与历史/类与方法功能清单.md`。

- 2026-12-29 增加[刷写配置页设计稿](docs/02_设计文档/diagrams/刷写配置页设计稿.png)，供替换项目下的只读流程页前核对字段与布局。仅涉及 `docs/02_设计文档/diagrams/刷写配置页设计稿.png`。

- 2026-12-29 说明项目算法的配置、引用与校验规则，便于维护既有项目和新建配置。影响 `docs/01_需求文档/`、`docs/02_设计文档/`、`docs/03_配置与协议/`、`docs/05_用户文档/`、`docs/07_开发维护与历史/界面设计变更记录.md`。

- 2026-12-24 补充[圆角分级与复用规则](docs/02_设计文档/界面设计规范.md#84-圆角分级与复用)和进度条示例，让后续页面与控件沿用统一的共享样式。影响 `docs/02_设计文档/界面设计规范.md`、`docs/02_设计文档/界面设计模板.md` 和 `src/DiagnosticFlashTool.UI/README.md`。

- 2026-12-22 按文档索引归档资料，便于按用途查找并保留历史跳转。将以下文件从 `docs/` 根目录移至对应子目录，文件名不变。
  - `docs/01_需求文档/` 收录 `PRD.md`、`软件功能说明.md`。
  - `docs/02_设计文档/` 收录 `软件详细设计说明书.md`、`设计图集.md`、`功能模块图.md`、`启动文件读取流程.md`、`界面设计规范.md`、`界面设计模板.md`。
  - 将 `docs/diagrams/` 移至 `docs/02_设计文档/diagrams/`，在该目录归档 `MainViewModel构造流程图.drawio`、`业务流程图.drawio`、`功能模块图.drawio`、`时序图.drawio`、`功能模块图.svg`。
  - `docs/06_项目交付/` 收录 `发布与验收说明.md`。
  - `docs/07_开发维护与历史/` 收录 `类与方法功能清单.md`、[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)、`改造建议与功能缺口分析.md`。`docs/界面设计变更记录.md` 保留旧版章节索引。
  - 同步 `docs/` 内的文档、图稿和源码链接、`docs/04_测试文档/需求追踪矩阵.xlsx` 中的文档路径，以及 `README.md`、`AGENTS.md`、`src/DiagnosticFlashTool.UI/README.md` 和 `CHANGELOG.md` 未发布条目中的链接。

- 2026-12-22 归档开发者选项白盒测试的 Word 报告和 Excel 明细，便于追溯需求、实测结果与未覆盖项。涉及 `docs/04_测试文档/测试报告/`、`docs/04_测试文档/软件测试计划.md`、`docs/README.md`、`README.md`、`AGENTS.md`。

- 2026-12-22 按当前解决方案复测操作日志页，区分测试工程调整前后的结果，避免将历史覆盖范围当作现有验收依据。更新 `docs/04_测试文档/` 的报告、用例及追踪矩阵和 `docs/06_项目交付/版本发布说明/未发布工作区说明.md`。

- 2026-12-22 补齐软件需求、架构、带图操作手册、部署排障和版本交付资料，方便按角色查阅并避免使用过期入口。新增 `docs/README.md`、`docs/01_需求文档/软件需求规格说明书_SRS.md`、`docs/02_设计文档/`、`docs/05_用户文档/`、`docs/06_项目交付/版本发布说明/`，更新 `README.md` 和 `docs/发布与验收说明.md`。

- 2026-12-22 补齐 BOOT 模板、通信和文件格式、外部算法接口、项目适配记录及测试资料，方便逐项追溯需求、复核随包配置和区分离线结果与台架结论。涉及 `docs/03_配置与协议/`、`docs/04_测试文档/`、`docs/06_项目交付/ECU项目适配说明书模板.md` 和 `docs/06_项目交付/随包项目适配记录.md`。

- 2026-12-22 按页面整理功能规格、字段约束和校验时机，便于用同一编号核对输入、权限及输出。新增 `docs/01_需求文档/功能需求规格说明书_FRS.md`、`docs/01_需求文档/功能清单.xlsx` 和 `docs/03_配置与协议/数据字典与配置文件说明书.md`，并校正 `docs/软件功能说明.md` 的刷写调用说明。

- 2026-12-22 整理通用版和刷写项目独立版的产品需求，明确角色权限、刷写成功条件和交付验收范围，方便产品、研发与测试共同评审。新增 [产品需求文档](docs/01_需求文档/PRD.md)，并在 `README.md` 增加入口。

### 新增

- 2026-12-31 固定未等待任务、ValueTask 和可空诊断级别，按构建配置核查源码项目的依赖方向，防止反向引用和检查失效。影响 `.editorconfig`、`tools/check-project-references.ps1` 及[验收记录](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-30 新增文件日志通知测试（REF-014 前置），防止合并通知代码时遗漏开关、路径变更和配置重载的状态更新，或改变命令刷新与设置保存的顺序。影响 `tests/DiagnosticFlashTool.App.Tests/SystemLogTests.cs`。

- 2026-12-30 新增应用数据目录切换测试（REF-016），验证同名项目和 BOOT 流程随目录更新，防止加载失败、入口写入失败或取消时丢失原选择和目标设置。影响 `tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs`。

- 2026-12-30 新增流程编辑回归测试（REF-015），确保校验和保存按节点 ID 排序、重复 ID 阻止写入，并保护草稿离开确认与新建配置按钮状态。影响 `tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs`。

- 2026-12-30 新增已有 BOOT 配置的流程保存与重载测试（REF-003），防止覆盖脚本和自定义字段或向精简配置写入默认值。影响 `tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs`。

- 2026-12-30 新增操作日志轮转与过期清理测试（REF-001），防止大小上限判断、归档内容和按前缀保留日志的规则回归。影响 `tests/DiagnosticFlashTool.App.Tests/SystemLogTests.cs`。

- 2026-12-29 新增[项目级算法管理](docs/07_开发维护与历史/界面设计变更记录.md#18104-项目级算法管理)，让不同项目能独立维护并在流程中使用多项安全访问 DLL 和下载 CRC 配置。影响 `src/DiagnosticFlashTool.App/`、`src/DiagnosticFlashTool.Core/`、`src/DiagnosticFlashTool.Application/`、`src/DiagnosticFlashTool.Infrastructure/` 和 `tests/DiagnosticFlashTool.App.Tests/`。

- 2026-12-22 在 `tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs` 增加开发者选项白盒测试，用隔离的 Mock 配置复测共享刷写会话、手工发帧边界、通信记录筛选、暂停、清空与导出。

- 2026-12-15：补充 Core 层白盒单元测试，覆盖 S-record/Intel HEX/BIN 固件解析、ISO-TP 单帧与多帧收发、UDS 响应校验与 Pending 超时、Tester Present 周期调度、AES128 Seed&Key 算法及注册表、固件下载块长限制与块计数器回绕；用于在不依赖台架的情况下验证协议与解析边界，减少对实车测试的依赖；影响 `tests/DiagnosticFlashTool.Application.Tests/`（新增 `FirmwareLoaderTests.cs`、`IsoTpTransportTests.cs`、`UdsClientTests.cs`、`SeedKeyAlgorithmTests.cs`、`FirmwareDownloadTests.cs`）。

- 2026-12-11：新增 `DiagnosticFlashTool.UI`，供其他 WPF 项目复用 Fluent 主题和控件。将 `src/DiagnosticFlashTool.App/Styles/` 中的通用样式迁至 `src/DiagnosticFlashTool.UI/Styles/`，将 `src/DiagnosticFlashTool.App/Views/Controls/` 中的通用控件迁至 `src/DiagnosticFlashTool.UI/Controls/`，更新 App 引用、`DiagnosticFlashTool.slnx`、`tools/check-ui-dimensions.ps1`、`tools/ui-preview/Program.cs`、`ui-preview/apply_B.py`、`ui-preview/apply_palette.py`、`ui-preview/patch_validate3.py`、`ui-preview/patch_validate4.py`、`AGENTS.md`、`README.md` 和 `docs/`。[界面设计变更记录](docs/界面设计变更记录.md#1838-抽取通用界面组件库)

- 2026-12-11：增加受版本管理的 WPF 页面预览宿主与截图差异工具，使用隔离 Mock 配置导出页面截图和视觉树几何，减少 UI 调整依赖人工目测；影响 `tools/ui-preview/`、`DiagnosticFlashTool.slnx` 和 `ui-preview/compare.py`。

- 2026-12-11：将手动报文帧 ID 的前缀与十六进制输入框封装为可双向绑定的复用控件，便于其他字段统一使用；影响 `src/DiagnosticFlashTool.App/Views/Controls/HexInputBox.xaml`、`HexInputBox.xaml.cs`、`Views/DeveloperOptionsView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1837-复用十六进制输入控件)。

- 2026-12-09：建立根目录变更日志，并把「改动必须与记录同次提交」定为仓库规则：新增 `.githooks/pre-commit` 与 `tools/check-changelog.ps1`，校验暂存内容里是否包含 `CHANGELOG.md`（脚本保存为 UTF-8 with BOM，Windows PowerShell 5.1 需 `-ExecutionPolicy Bypass` 运行），并已在本机启用 `git config core.hooksPath .githooks`；[AGENTS.md](AGENTS.md) 增加「变更记录」一节，[README.md](README.md) 的历史记录补充入口。

### 移除

- 2026-12-31 删除已无消费者的侧栏计数样式，避免与分类计数样式混用（REF-021）。涉及 `ShellStyles.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-30 [精简刷写配置页](docs/07_开发维护与历史/界面设计变更记录.md#18110-精简刷写配置页)，移除顶部流程校验提示和文件配置卡片，避免重复展示和选择固件。影响 `src/DiagnosticFlashTool.App/Views/`、`src/DiagnosticFlashTool.App/ViewModels/`、`src/DiagnosticFlashTool.Infrastructure/Configuration/`、`tests/DiagnosticFlashTool.App.Tests/ProjectFlashConfigTests.cs` 和 `docs/`。

- 2026-12-29 移除流程配置页的「算法管理」和「更换模板」按钮，精简项目与节点工具栏并同步操作提示。影响 `src/DiagnosticFlashTool.App/Views/FlowConfigView.xaml`、`src/DiagnosticFlashTool.App/ViewModels/FlowStepEditorRow.cs`、`src/DiagnosticFlashTool.Core/Flashing/BuiltInFlowTemplateValidator.cs` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18105-精简流程配置工具栏)

- 2026-12-25 移除操作日志页底部的“日志存储”卡片，为记录列表腾出空间，保留系统设置中的日志功能。影响 `src/DiagnosticFlashTool.App/Views/SystemLogView.xaml` 及其代码隐藏和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1898-操作日志单卡片布局)

- 2026-12-25 移除系统设置的常驻自动保存提示，让标题栏只显示需要处理的错误。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`、`src/DiagnosticFlashTool.App/ViewModels/WorkspaceViewModel.cs`、`docs/02_设计文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1888-系统设置自动保存提示)。

- 2026-12-24 移除系统设置路径框的“复制”按钮，为长路径留出更多显示空间。影响 `src/DiagnosticFlashTool.UI/`、`src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`、`tools/ui-preview/`、`README.md` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1876-移除路径框的复制按钮)

- 2026-12-24 移除系统设置顶部分类栏，给设置卡片留出更多空间。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml` 及其代码隐藏、`tools/ui-preview/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1870-移除系统设置顶部分类栏)

- 2026-12-22 为单独验证操作日志页，将 `tests/DiagnosticFlashTool.App.Tests/WorkspaceNavigationTests.cs` 中的日志用例整理到同目录的 `SystemLogTests.cs`，删除原文件及同目录的 `DeveloperOptionsCanTypeTests.cs`、`FlashDiagnosticsFilterTests.cs` 和 `DeveloperOptions/`。移除 `tests/DiagnosticFlashTool.Application.Tests/` 和空目录 `tests/docs/`，同步更新 `DiagnosticFlashTool.slnx`、`README.md`、`AGENTS.md` 和 `docs/` 中的测试入口。

- 2026-12-22 移除系统设置中当前角色下方的权限说明，减少表单占用的高度。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml` 和 `src/DiagnosticFlashTool.App/ViewModels/WorkspaceViewModel.cs`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1863-移除角色权限说明)

### 修复

- 2026-12-31 文件日志异常时在设置页提示，避免递归记录或覆盖任务状态（REF-010）。涉及 `WorkspaceViewModel.cs`、`SystemLogViewModel.cs`、`SystemLogTests.cs`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 修正混合断开与错误关键词时的日志分级，避免错误筛选漏项（REF-009）。涉及 `WorkspaceViewModel.cs`、`SystemLogViewModel.cs`、`SystemLogTests.cs`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 区分手动发送取消与设备报错，避免退出时误报发送失败（REF-008）。涉及 `DeveloperOptionsViewModel.cs`、`DeveloperOptionsTests.cs`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 断开失败后按实际会话更新连接状态，避免误显示已连接（REF-007）。涉及 `CanDeviceFactory.cs`、`FlashSessionViewModel.cs`、`DeveloperOptionsTests.cs`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 项目整表和局部写回复用同目录替换，防止保存中断破坏已有项目，并验证失败时保留编辑与流程草稿（REF-006）。影响 `src/DiagnosticFlashTool.Infrastructure/Configuration/JsonProjectConfigRepository.cs`、`tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs` 和[体检报告](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-31 为 BOOT 保存增加同目录临时文件与替换保护，防止写入失败截断原配置（REF-005）。影响 `src/DiagnosticFlashTool.Infrastructure/Configuration/JsonBootConfigRepository.cs`、`src/DiagnosticFlashTool.Infrastructure/Configuration/JsonConfigFile.cs`、`tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs` 和[体检报告](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-31 按原拼写保存 BOOT 的唯一流程字段，拒绝覆盖有重复流程键的配置以避免重载歧义（REF-004）。影响 `src/DiagnosticFlashTool.Infrastructure/Configuration/JsonBootConfigRepository.cs`、`tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs` 和[体检报告](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-31 限制过期文件清理范围，避免误删同前缀的手工备份（REF-002）。影响 `src/DiagnosticFlashTool.App/ViewModels/SystemLogViewModel.cs`、`tests/DiagnosticFlashTool.App.Tests/SystemLogTests.cs` 和[体检报告](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-28 让「连接设备」直接复用主按钮样式，消除工具栏单独设置的字号和最小宽度差异。影响 `src/DiagnosticFlashTool.App/Views/Controls/CanConnectionButton.xaml`、`CanConnectionButton.xaml.cs`、`src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18103-连接设备复用主按钮样式)。

- 2026-12-25 修正侧栏空状态绑定，让无匹配项目和配置读取失败时显示已有提示。影响 `src/DiagnosticFlashTool.App/MainWindow.xaml`、`src/DiagnosticFlashTool.App/Styles/Shell/ShellStyles.xaml` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1891-侧栏工具区固定分组)。

- 2026-12-24 统一运行配置管理和日志存储的标签与只读路径框，避免开启日志后文件框单独变绿。影响 `src/DiagnosticFlashTool.App/Styles/Domain/PathDisplayStyles.xaml`、`src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`、`src/DiagnosticFlashTool.App/Views/SystemLogView.xaml` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1880-运行配置和日志存储的只读路径框)

- 2026-12-24 将各级下拉框及展开列表统一恢复为白底，修正表格内联下拉框的最小高度，避免圆角和焦点描边被裁切。影响 `src/DiagnosticFlashTool.UI/Styles/Controls/InputStyles.xaml` 和[界面设计规范](docs/02_设计文档/界面设计规范.md#83-输入与下拉框分级)。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1879-下拉框统一白底)

- 2026-12-24 恢复开发者选项循环发送间隔中 `ms` 的浅灰底色，方便区分单位和可编辑数值。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和 `src/DiagnosticFlashTool.UI/Styles/Brushes.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1878-循环发送间隔单位底色)

- 2026-12-24 恢复开发者选项中帧 ID 前缀的浅灰底色，区分固定的 `0x` 与可编辑数值。影响 `src/DiagnosticFlashTool.UI/Controls/HexInputBox.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1877-恢复帧-id-前缀底色)

- 2026-12-24 修正系统设置“打开位置”的下拉菜单定位，避免更改目录或文件时菜单伸出按钮右侧。影响 `src/DiagnosticFlashTool.UI/Controls/PathActionSplitButton.xaml` 及其代码隐藏。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1871-路径菜单展开位置)

- 2026-12-22 收窄系统设置中“后台运行”的灰框，减少提示文字右侧的空白。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1866-后台运行灰框按内容调整宽度)

- 2026-12-22 调整系统设置中“后台运行”灰框的高度，使其上下边缘与左侧“当前角色”下拉框对齐。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1864-后台运行与当前角色等高)

- 2026-12-22 修复开发者选项中“通信记录”标题与模式框、条数框未垂直居中的问题，避免标题文字偏低。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1860-通信记录标题与徽标垂直居中)

- 2026-12-14：将 App 目标框架恢复为 `net10.0-windows`，使其与 .NET 10 SDK 和所引用项目兼容；影响 `src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj`。

- 2026-12-11：为项目选择器的祖先高度绑定提供共享输入高度回退，避免首次布局时绑定尚未解析而将 `UnsetValue` 写入 `Height`；影响 `src/DiagnosticFlashTool.App/Views/Controls/WorkspaceProjectSelector.xaml`。

- 2026-12-11：将页面截图脚本的可执行文件与输出目录改为基于脚本位置计算，修复旧工作区绝对路径导致无法启动和保存截图的问题；影响 `ui-preview/capture*.ps1`。

- 2026-12-11：将页头行高度资源声明为 `GridLength`，匹配 `RowDefinition.Height` 的属性类型，避免算法配置页初始化时触发 `XamlParseException`；影响 `src/DiagnosticFlashTool.App/Styles/Layout/Dimensions.xaml` 与 `Styles/Controls/PageHeaderStyles.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1823-页头行尺寸资源类型修正)。

### 变更

- 2026-12-31 将左侧导航封装为 `ShellSidebar`，让侧栏交互可独立维护。涉及 `src/DiagnosticFlashTool.App/MainWindow.xaml*`、`Views/Controls/ShellSidebar.xaml*`、[界面设计规范](docs/02_设计文档/界面设计规范.md#14-shell-与工作区)、[类与方法功能清单](docs/07_开发维护与历史/类与方法功能清单.md#shellsidebar)和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18123-主窗口左侧导航控件)。

- 2026-12-31 将 WPF 异步命令的执行逻辑移入返回 Task 的方法，防止取消等待或通知异常丢失。影响 `src/DiagnosticFlashTool.App/ViewModels/AsyncRelayCommand.cs`、`tests/DiagnosticFlashTool.App.Tests/AsyncRelayCommandTests.cs` 及[验收记录](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-31 统一流程弹窗图标和操作宽度，避免同类弹窗重复设置尺寸（REF-019、REF-020）。涉及 `FlowConfigView.xaml`、`CardStyles.xaml`、`Dimensions.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 提取窗口控制宽度，避免同组标题栏按钮尺寸不一致（REF-020）。涉及 `MainWindow.xaml`、`Dimensions.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 将深色框架按钮禁用色归入颜色资源，消除样式中的颜色常量（REF-020）。涉及 `Colors.xaml`、`ButtonStyles.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 扩展界面检查，阻止页面硬编码颜色，按需报告重复宽度、模板和待核实资源，避免自动误删（REF-020）。影响 `tools/check-ui-dimensions.ps1` 和[体检报告](docs/07_开发维护与历史/代码体检与UI盘点-20261230.md)。

- 2026-12-31 合并主要和普通按钮的危险及禁用触发器，统一状态优先级（REF-018）。涉及 `ButtonStyles.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 状态卡和徽标共用状态画刷规则，避免两处配色偏离（REF-017）。涉及 `StatusStyles.xaml`，见[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md)。

- 2026-12-31 将流程节点输入检查从 `FlowConfigViewModel.cs` 移至现有 `BootFlowValidator.cs`，使校验与编辑器状态分离并补充错误定位测试（REF-036）。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`tests/DiagnosticFlashTool.App.Tests/ConfigurationPageTests.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将固件文件检查从 `FlashSessionViewModel.cs` 移至 `ProjectFirmwareValidator.cs` 并补充回归测试（REF-034），确保选文件与刷写前复查沿用相同规则。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将设备、项目和运行状态的文本计算与刷新条件从 `MainViewModel.cs` 移至 `ShellStatusBar.cs` 并补充回归测试（REF-033），集中维护主窗口状态栏，保留绑定名称与通知顺序。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将项目导航的筛选、分组同步和页面选中逻辑从 `MainViewModel.cs` 移至 `ProjectNavigationList.cs` 并补充回归测试（REF-032），集中维护侧栏列表，保留原有绑定和通知顺序。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`tests/DiagnosticFlashTool.App.Tests/ProjectFlashConfigTests.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将 CAN 适配器设置从 `WorkspaceViewModel.cs` 移至 `CanAdapterSettings.cs` 并补充回归测试（REF-031），集中维护通道范围、设备检测状态和波特率选择，保持原有绑定和保存顺序。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将项目文件状态批量读取、BOOT 读取结果和配置异常判断从 `WorkspaceViewModel.cs` 移至 `ConfigurationSnapshotLoader.cs`（REF-030），消除快照加载对工作区的反向依赖。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`FlowConfigViewModel.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将算法脚本目录扫描移入配置快照加载类（REF-028），集中初次加载和手动重扫共用的读取逻辑并保持原有取消与排序。影响 `src/DiagnosticFlashTool.App/ViewModels/WorkspaceViewModel.cs`、`src/DiagnosticFlashTool.App/ViewModels/ConfigurationSnapshotLoader.cs` 和 `docs/07_开发维护与历史/代码体检与UI盘点-20261230.md`。

- 2026-12-30 将配置快照读取从 `WorkspaceViewModel.cs` 移至 `ConfigurationSnapshotLoader.cs`（REF-011），分开配置读取与界面更新，保留项目选择和路径切换顺序。影响 `src/DiagnosticFlashTool.App/ViewModels/` 下的上述文件、`MainViewModel.cs` 和 `tests/DiagnosticFlashTool.App.Tests/AlgorithmConfigTests.cs`。

- 2026-12-30 合并流程节点排序与转换、新建流程输入处理和文件日志状态通知的重复代码（REF-012、REF-013、REF-014），避免保存、校验、草稿判断和界面状态在后续修改中出现偏差。影响 `src/DiagnosticFlashTool.App/ViewModels/FlowConfigViewModel.cs` 和 `src/DiagnosticFlashTool.App/ViewModels/WorkspaceViewModel.cs`。

- 2026-12-30 将项目下的只读流程页换成[刷写配置](docs/07_开发维护与历史/界面设计变更记录.md#18109-项目刷写配置页)，方便核对和保存项目通信及时间参数。将 `src/DiagnosticFlashTool.App/Views/ProjectFlashFlowView.xaml`、对应 `.xaml.cs` 和 `src/DiagnosticFlashTool.App/ViewModels/ProjectFlashFlowViewModel.cs` 替换为 `src/DiagnosticFlashTool.App/Views/ProjectFlashConfigView.xaml`、对应 `.xaml.cs` 和 `src/DiagnosticFlashTool.App/ViewModels/ProjectFlashConfigViewModel.cs`。影响 `src/DiagnosticFlashTool.App/`、`src/DiagnosticFlashTool.Core/Configuration/`、`src/DiagnosticFlashTool.Infrastructure/Configuration/`、`tests/DiagnosticFlashTool.App.Tests/`、`tools/ui-preview/`、`README.md` 和 `docs/`。

- 2026-12-29 [统一项目配置与流程配置布局](docs/07_开发维护与历史/界面设计变更记录.md#18108-统一项目配置与流程配置布局)，方便在窄窗口筛选异常项目、区分固件缺失与无效并定位校验问题。影响 `src/DiagnosticFlashTool.App/MainWindow.xaml`、`src/DiagnosticFlashTool.App/Views/`、`src/DiagnosticFlashTool.App/ViewModels/`、`src/DiagnosticFlashTool.Core/Configuration/ProjectConfigEntry.cs`、`tests/DiagnosticFlashTool.App.Tests/`、`docs/02_设计文档/`、`docs/05_用户文档/` 和 `docs/07_开发维护与历史/`。

- 2026-12-29 在固件刷写总览[按执行顺序展示完整流程](docs/07_开发维护与历史/界面设计变更记录.md#18107-固件刷写总览展示完整流程)，方便拖动滑块核对各步状态，移除「查看刷写流程」按钮及专用命令，删除 `src/DiagnosticFlashTool.App/ViewModels/ProjectFlashStage.cs`。影响 `src/DiagnosticFlashTool.App/Views/ProjectFirmwareFlashView.xaml*`、`src/DiagnosticFlashTool.App/ViewModels/`、`tests/DiagnosticFlashTool.App.Tests/`、`docs/01_需求文档/`、`docs/05_用户文档/` 和 `docs/07_开发维护与历史/`。

- 2026-12-29 简化[算法管理列表与详情操作](docs/07_开发维护与历史/界面设计变更记录.md#18106-算法管理列表与详情操作)，集中新增和删除入口，腾出列表空间并减少误删。影响 `src/DiagnosticFlashTool.App/Views/AlgorithmConfigView.xaml*`、`src/DiagnosticFlashTool.App/ViewModels/`、`tests/DiagnosticFlashTool.App.Tests/ProjectAlgorithmTests.cs`、`docs/01_需求文档/`、`docs/02_设计文档/`、`docs/03_配置与协议/` 和 `docs/05_用户文档/`。

- 2026-12-28 简化通信记录标题栏，方便切换视图并核对暂停状态和导出范围。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`src/DiagnosticFlashTool.App/ViewModels/`、`tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs`、`docs/02_设计文档/界面设计规范.md`、`docs/05_用户文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18102-通信记录标题栏与导出范围)。

- 2026-12-28 合并开发者选项的通信记录计数，方便核对当前视图的可见条数。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`docs/02_设计文档/界面设计规范.md`、`docs/05_用户文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18101-通信记录共用计数)。

- 2026-12-25 将“检测设备”移到设备通道右侧，方便在选择通道时检测适配器。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml` 及其代码隐藏、`docs/02_设计文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#18100-适配器检测按钮移入表单)。

- 2026-12-25 调整开发者选项的通信记录布局，方便同时查看两种模式的条数与报文数据。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`docs/01_需求文档/`、`docs/02_设计文档/界面设计规范.md`、`docs/05_用户文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1899-通信记录分段计数与报文表格)。

- 2026-12-25 精简运行配置管理按钮文案，为标题栏的状态提示留出空间。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`、`docs/01_需求文档/软件功能说明.md`、`docs/02_设计文档/` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1897-运行配置管理按钮文案)。

- 2026-12-25 为算法配置增加分类计数、搜索、目录操作和可用性检查，方便区分内置算法与同名脚本。影响 `src/DiagnosticFlashTool.App/Views/`、`src/DiagnosticFlashTool.App/Styles/Domain/StatusStyles.xaml`、`src/DiagnosticFlashTool.App/ViewModels/`、`tests/DiagnosticFlashTool.App.Tests/AlgorithmConfigTests.cs`、`docs/02_设计文档/`、`docs/05_用户文档/`、`docs/07_开发维护与历史/类与方法功能清单.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1896-算法配置分类与来源展示)。

- 2026-12-25 将操作日志的级别筛选、工具栏和记录合入同一卡片并让长日志自动换行，方便核对连续事件。影响 `src/DiagnosticFlashTool.App/Views/SystemLogView.xaml`、`src/DiagnosticFlashTool.App/Views/Controls/LogEntryList.xaml`、`src/DiagnosticFlashTool.UI/Styles/Controls/DataGridStyles.xaml`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1895-操作日志分组与记录展示)。

- 2026-12-25 统一开发者选项与系统设置的卡片布局，方便切换通信视图并让最小窗口完整显示默认报文。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`src/DiagnosticFlashTool.App/Views/Controls/WorkspaceProjectSelector.xaml`、`src/DiagnosticFlashTool.App/ViewModels/DeveloperOptionsViewModel.cs`、`src/DiagnosticFlashTool.UI/Styles/Layout/Dimensions.xaml`、`tests/DiagnosticFlashTool.App.Tests/DeveloperOptionsTests.cs`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1894-开发者选项调试与通信布局)。

- 2026-12-25 恢复侧栏二级菜单字号，使工具入口与刷写项目子菜单的文字大小一致。影响 `src/DiagnosticFlashTool.App/Styles/Shell/ShellStyles.xaml` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1893-侧栏二级菜单字号)。

- 2026-12-25 为侧栏工具分组增加竖线和缩进，方便识别页面归属。影响 `src/DiagnosticFlashTool.App/Styles/Shell/ShellStyles.xaml`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1892-侧栏工具分组竖线)。

- 2026-12-25 将侧栏工具区改为固定分组，方便直接切换当前角色可用的页面，保留原有配色。影响 `src/DiagnosticFlashTool.App/MainWindow.xaml`、`src/DiagnosticFlashTool.App/Styles/Shell/`、`src/DiagnosticFlashTool.App/ViewModels/`、`tools/ui-preview/SettingsReviewWindow.xaml`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1891-侧栏工具区固定分组)。

- 2026-12-25 统一“检测设备”等卡片标题栏按钮的样式和间距，方便在各页识别同类操作。影响 `src/DiagnosticFlashTool.App/Views/`、`docs/02_设计文档/界面设计规范.md`、`docs/02_设计文档/界面设计模板.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1890-卡片标题栏操作按钮)。

- 2026-12-25 统一系统设置的路径按钮与下拉菜单配色，方便识别同一组目录和文件操作。影响 `src/DiagnosticFlashTool.UI/Controls/PathActionSplitButton.xaml`、`src/DiagnosticFlashTool.UI/Styles/`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1889-路径操作按钮与下拉菜单配色)。

- 2026-12-25 统一卡片标题和二级按钮配色，按字段用途区分只读信息与可编辑内容，方便定位路径和核对输入。影响 `src/DiagnosticFlashTool.UI/Styles/`、`src/DiagnosticFlashTool.UI/Controls/PathActionSplitButton.xaml`、`src/DiagnosticFlashTool.App/Styles/Domain/PathDisplayStyles.xaml`、`src/DiagnosticFlashTool.App/Views/`、`docs/02_设计文档/界面设计规范.md`、`docs/02_设计文档/界面设计模板.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1887-卡片标题与字段层级)。

- 2026-12-25 采用灰蓝配色 V2，调淡卡片标题底色并突出刷写进度。影响 `src/DiagnosticFlashTool.UI/Styles/`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1886-灰蓝配色-v2)。

- 2026-12-24 调整运行配置管理的提示，突出配置维护风险并精简目录行。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1885-运行配置管理提示)

- 2026-12-24 恢复共享卡片标题的原有字重，保持与上一版一致。影响 `src/DiagnosticFlashTool.UI/Styles/Layout/CardStyles.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1884-恢复卡片标题字重)

- 2026-12-24 统一卡片内的字段、进度和筛选标签颜色，便于区分标签与内容。影响 `src/DiagnosticFlashTool.UI/Styles/`、`src/DiagnosticFlashTool.App/Views/` 和 `docs/02_设计文档/界面设计规范.md`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1883-卡片标签颜色)

- 2026-12-24 统一卡片标题栏的浅底深字样式，将常规设置分行显示，便于区分角色选择和后台运行开关。影响 `src/DiagnosticFlashTool.UI/Styles/`、`src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1882-卡片标题栏与常规设置)

- 2026-12-24 调整只读路径框的字体和颜色，减轻长路径在表单中的视觉比重。影响 `src/DiagnosticFlashTool.App/Styles/Domain/PathDisplayStyles.xaml`、`docs/02_设计文档/界面设计规范.md` 和[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1881-只读路径框的字体和颜色)。

- 2026-12-24 将下拉选项、输入值和只读字段的文字颜色与“应用数据目录”统一，方便跨页面核对内容。影响 `src/DiagnosticFlashTool.UI/Styles/`、`src/DiagnosticFlashTool.App/Styles/Domain/PathDisplayStyles.xaml`、`src/DiagnosticFlashTool.App/Views/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1875-字段内容文字颜色)

- 2026-12-24 将路径复制区右侧圆角统一为 6 DIP，使现有和新增的复制区与路径框保持一致。影响 `src/DiagnosticFlashTool.UI/Styles/Brushes.xaml` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1874-路径复制区圆角统一)

- 2026-12-24 将卡片标题统一为深蓝灰色，便于与正文区分。影响 `src/DiagnosticFlashTool.UI/Styles/Colors.xaml` 和 `Typography.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1873-卡片标题颜色)

- 2026-12-24 统一常规控件、卡片、表格和日志列表的外框圆角，使表单与工具栏的轮廓一致。影响 `src/DiagnosticFlashTool.UI/`、`src/DiagnosticFlashTool.App/Views/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1872-控件与容器圆角统一)

- 2026-12-24 将系统设置的复制入口并入路径框，合并打开位置与下拉按钮的外框，方便区分和操作。影响 `src/DiagnosticFlashTool.App/`、`src/DiagnosticFlashTool.UI/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1869-系统设置路径操作)

- 2026-12-22 为操作日志增加分级计数、暂停显示和五列表格，方便筛选并核对本次运行的事件。影响 `src/DiagnosticFlashTool.App/`、`src/DiagnosticFlashTool.UI/`、`tests/DiagnosticFlashTool.App.Tests/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1868-操作日志计数与暂停显示)

- 2026-12-22 按系统设置的布局重排操作日志，方便按级别查找记录并区分内存与文件操作。影响 `src/DiagnosticFlashTool.App/Views/SystemLogView.xaml`、`Views/Controls/LogEntryList.xaml` 和 `docs/界面设计规范.md`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1867-操作日志分组与筛选)

- 2026-12-22 将恢复和清空按钮移至“运行配置管理”标题栏右侧，统一系统设置各卡片的操作位置。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml` 和 `docs/软件功能说明.md`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1865-运行配置维护按钮上移)

- 2026-12-22 重组系统设置，增加分类定位、设备检测、路径复制与独立对比预览，减少查找和误操作。影响 `src/DiagnosticFlashTool.App/`、`src/DiagnosticFlashTool.UI/`、`tools/ui-preview/`、`tests/DiagnosticFlashTool.App.Tests/`、`README.md` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1862-系统设置分组与定位)

- 2026-12-22 收紧系统设置标题与首行的间距和标签左侧留白，让最小窗口能完整显示日志设置。影响 `src/DiagnosticFlashTool.App/Views/SystemSettingsView.xaml`、`src/DiagnosticFlashTool.UI/Styles/Layout/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1861-系统设置卡片间距)

- 2026-12-18 将刷写 UDS 诊断的协议过滤独立成行，与 CAN 共用通信记录工具栏和空状态，便于切换模式并分别管理历史。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 及其代码隐藏、`src/DiagnosticFlashTool.App/ViewModels/`、`src/DiagnosticFlashTool.App/Utilities/`、`tests/DiagnosticFlashTool.App.Tests/` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1859-刷写-uds-诊断通信记录排版)

- 2026-12-18 重排通信记录标题和筛选栏，移除“复制完整数据”专用操作，便于在最小窗口查看 CAN 报文和筛选结果。影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 及其代码隐藏、`src/DiagnosticFlashTool.App/ViewModels/DeveloperOptionsViewModel.cs`、`tests/DiagnosticFlashTool.App.Tests/WorkspaceNavigationTests.cs` 和 `docs/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1858-can-原始报文通信记录排版)

- 2026-12-18 为刷写 UDS 通信记录增加异常筛选与长数据折叠，便于定位 NRC 和超时并核对传输块，影响 `src/DiagnosticFlashTool.Core/`、`src/DiagnosticFlashTool.App/Views/`、`src/DiagnosticFlashTool.App/ViewModels/` 和 `tests/`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1857-uds-通信记录异常筛选与长数据折叠)

- 2026-12-17：在通信方向与时间下拉框之间增加竖向分隔线，并将开发者选项页复选框统一为“循环”的 15 DIP 尺寸，提升筛选分组辨识与控件一致性；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1856-通信筛选分隔线与复选框尺寸统一)

- 2026-12-17：按分组整理通信记录筛选工具栏并为清空增加确认，便于区分采集、筛选、显示设置和记录操作；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`ViewModels/DeveloperOptionsViewModel.cs` 和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1855-通信记录筛选分组与清空确认)

- 2026-12-17：按参考图重排通信记录工具栏并完善无报文状态，使暂停、筛选和导出操作更易定位；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1854-通信记录工具栏与空状态)

- 2026-12-16：将开发者选项通信记录关键词筛选框移入工具栏右侧并收窄为 360 DIP，释放独立整行空间且保留现有筛选行为；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1853-通信记录筛选框移入工具栏)

- 2026-12-16：移除开发者选项通信记录中的“仅项目 ID”和 CAN 协议筛选控件及对应过滤逻辑，并让关键词搜索占满可用宽度；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`ViewModels/DeveloperOptionsViewModel.cs`、通信记录测试和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1852-通信记录筛选项精简)

- 2026-12-16：将开发者选项手动帧 ID 输入框宽度由 108 DIP 增至 124 DIP，为 8 位 ID 输入留出完整可视空间；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1851-帧-id-输入框扩宽)

- 2026-12-16：为开发者选项通信记录按方向筛选、切换绝对/相对时间显示，并增加 CAN 协议、ID/数据/UDS 服务关键词筛选及自动滚动，便于快速定位收发报文；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`DeveloperOptionsView.xaml.cs`、`src/DiagnosticFlashTool.App/ViewModels/`、`src/DiagnosticFlashTool.UI/Controls/FluentIcon.cs` 和通信筛选测试。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1849-通信记录筛选与自动滚动)

- 2026-12-16：将方向和时间筛选下拉框改为按选项内容自适应宽度，避免固定宽度占用通信记录工具栏空间；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1850-通信筛选下拉框宽度自适应)

- 2026-12-16：将工具导航按工程与刷写、监控与日志、系统与调试分组，并按角色隐藏无可访问页面的分组，保留现有页面名称、权限和导航样式；影响 `src/DiagnosticFlashTool.App/MainWindow.xaml`、`ViewModels/MainViewModel.cs`、`ViewModels/ShellNavigationItemViewModel.cs`、导航测试和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1848-工具与设置导航分组)

- 2026-12-16：将循环发送间隔的 `ms` 单位文字改为复用帧 ID `0x` 前缀的文本颜色，使手动报文工具栏的辅助文字颜色统一；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/07_开发维护与历史/界面设计变更记录.md#1847-统一-ms-单位与十六进制前缀颜色)

- 2026-12-14：为开发者选项手动报文数据框增加聚焦外环和字节数标记分隔线，使聚焦反馈及长度提示更贴近目标样式；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/界面设计变更记录.md#1846-手动报文数据框样式)

- 2026-12-14：移除循环发送间隔输入框聚焦时出现的清除按钮，并将间隔组宽度由 120 DIP 收窄至 114 DIP，保持数值、步进和单位布局；影响 `src/DiagnosticFlashTool.UI/Styles/Controls/InputStyles.xaml`、`src/DiagnosticFlashTool.UI/Controls/HexInputBox.xaml`、`src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/界面设计变更记录.md#1845-循环间隔输入框尺寸调整)

- 2026-12-14：移除帧 ID 输入框聚焦时出现的清除按钮，并将字段宽度由 114 DIP 收窄至 108 DIP，保留 8 位扩展 CAN ID 的编辑空间；影响 `src/DiagnosticFlashTool.UI/Controls/HexInputBox.xaml`、`src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 和界面设计记录。[界面设计变更记录](docs/界面设计变更记录.md#1844-帧-id-输入框尺寸调整)

- 2026-12-14：将手动报文帧 ID 的 `0x` 前缀改为 `#86909C` 语义色的行内文字，移除灰底和分隔线以降低前缀视觉权重；影响 `src/DiagnosticFlashTool.UI/Controls/HexInputBox.xaml`、`src/DiagnosticFlashTool.UI/Styles/Colors.xaml`、`src/DiagnosticFlashTool.UI/Styles/Brushes.xaml` 和 `docs/界面设计变更记录.md`。[界面设计变更记录](docs/界面设计变更记录.md#1843-帧-id-前缀调整)

- 2026-12-14：将循环发送间隔 `ms` 单位文字左右留白调整为各 `8 DIP`，使单位栏与预期间距一致；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1842-循环间隔单位左右留白调整)。

- 2026-12-11：将循环发送间隔单位栏改为按文字自动定宽，并覆盖标签样式的非对称边距，使 `ms` 左右各留 `1 DIP`；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1841-循环间隔单位左右留白统一)。

- 2026-12-11：移除循环发送间隔数值与 `ms` 单位之间的竖向分隔线，使两者呈现为一个连续的圆角输入组；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1840-循环间隔单位去分隔线)。

- 2026-12-11：循环发送间隔输入组在悬停时显示上下步进箭头，覆盖数值与单位区域；循环关闭时箭头保持禁用外观，提示可用控件但不允许调节；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1839-循环间隔禁用状态悬停提示)。

- 2026-12-11：让循环复选框沿用 Fluent 默认字体设置，使 15 DIP 方框尺寸调整不影响中文说明字号；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1836-保持循环复选框说明字号)。

- 2026-12-11：将开发者选项页循环复选框的 15 DIP 尺寸应用到实际指示框，保持文字字号和交互状态；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1835-循环复选框指示框尺寸应用)。

- 2026-12-11：将开发者选项页循环发送复选框高度调整为 15 DIP，进一步缩小勾选区域；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1834-循环发送复选框高度调整)。

- 2026-12-11：将开发者选项页循环发送复选框高度设为 20 DIP，缩小勾选区域并保持间隔控件联动；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1833-循环发送复选框高度调整)。

- 2026-12-11：将开发者选项页报文类型下拉框宽度调整为 100 DIP，为发送数据字段留出合适空间；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1832-开发者选项报文类型下拉框宽度调整)。

- 2026-12-11：让循环发送间隔的上下步进按钮在数值区域悬停或键盘聚焦按钮时显示，编辑文本时扩展输入区域；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1831-循环间隔步进按钮悬停显示)。

- 2026-12-11：将开发者选项页的报文类型下拉框收窄至 120 DIP，为手动报文数据输入留出更多宽度；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1830-报文类型下拉框宽度收窄)。

- 2026-12-11：将循环发送复选框与间隔输入分开呈现，按勾选状态启用输入、增加间隔步进控制并保证五位数值完整显示；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`ViewModels/DeveloperOptionsViewModel.cs` 和 `Views/Controls/FluentIcon.cs`；[界面设计变更记录](docs/界面设计变更记录.md#1829-循环发送间隔按勾选状态显示)。

- 2026-12-11：为输入框和下拉框建立主上下文、标准表单、行内编辑三级视觉，并应用到项目选择、名称字段和流程表格；影响 `src/DiagnosticFlashTool.App/Styles/Controls/InputStyles.xaml`、`src/DiagnosticFlashTool.App/Views/Controls/WorkspaceProjectSelector.xaml`、`ProjectEditorForm.xaml`、`src/DiagnosticFlashTool.App/Views/FlowConfigView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1828-输入框与下拉框三级视觉)。

- 2026-12-11：统一单行输入框与对应下拉框的高度，消除设置字段和手动报文输入的局部高度差异；影响 `src/DiagnosticFlashTool.App/Styles/Layout/Dimensions.xaml`、`src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`、`FlowConfigView.xaml`、`SystemSettingsView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1827-输入框高度与下拉框统一)。

- 2026-12-11：将开发者选项页循环发送的复选框、间隔输入和单位组合为浅底描边控件组，提升工具栏中循环设置的整体辨识度；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1826-循环发送间隔控件样式调整)。

- 2026-12-11：将开发者选项页通信视图选中态调整为二级按钮的浅蓝底纹和描边，明确工具栏视图切换的视觉层级；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml` 与 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1825-通信视图切换采用二级按钮视觉)。

- 2026-12-11：将项目选择、报文类型及其他标准下拉框统一为 6 DIP 圆角，并由共享样式应用，避免页面实例各自配置圆角；影响 `src/DiagnosticFlashTool.App/Styles/Brushes.xaml`、`Styles/Controls/InputStyles.xaml`、`Views/Controls/WorkspaceProjectSelector.xaml`、`WorkspaceProjectSelector.xaml.cs`、`Views/DeveloperOptionsView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1824-下拉框圆角统一)。

- 2026-12-10：将共享控件固定高度和图标尺寸集中到公共令牌文件，并增加 XML 检查阻止页面重新写入数字高度，减少逐页调整重复尺寸的工作；影响 `src/DiagnosticFlashTool.App/Styles/`、`Views/`、`MainWindow.xaml`、`tools/check-ui-dimensions.ps1` 和界面设计文档；[界面设计变更记录](docs/界面设计变更记录.md#1822-共享控件尺寸令牌集中管理)。

- 2026-12-10：将开发者选项页顶部项目下拉框高度设为 26 DIP，与标准下拉框尺寸保持一致；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1821-开发者选项项目选择器高度调整)。

- 2026-12-10：统一开发者选项顶部工具行的控件高度、按钮最小宽度、圆角、字号和图标尺寸，改善操作区的一致性与可点击性；影响 `src/DiagnosticFlashTool.App/Styles/Brushes.xaml`、`Styles/Typography.xaml`、`Styles/Controls/ButtonStyles.xaml`、`Views/Controls/WorkspaceProjectSelector.xaml`、`WorkspaceProjectSelector.xaml.cs`、`CanConnectionButton.xaml`、`CanConnectionButton.xaml.cs` 与 `Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1820-开发者选项顶部操作区尺寸统一)。

- 2026-12-10：把按钮改为三级视觉，主流程入口用实心主色、常规功能用浅蓝底纹描边、行内辅助操作保持无边框，危险操作改用同权重的软红底纹以保留危险语义；影响 `src/DiagnosticFlashTool.App/Styles/` 与 `src/DiagnosticFlashTool.App/Views/`；[界面设计变更记录](docs/界面设计变更记录.md#1819-三级按钮视觉v46)。
- 2026-12-09：将侧栏常规、弱化及选中文字颜色对齐 HTML 原型，并降低分组标题亮度；影响 `src/DiagnosticFlashTool.App/Styles/Colors.xaml` 与 `src/DiagnosticFlashTool.App/Styles/Shell/ShellStyles.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1818-侧栏文字颜色对齐-html-原型)。
- 2026-12-09：将侧栏底色和选中项底色对齐原型 HTML 中的 `#1E242B`、`#263447`；影响 `src/DiagnosticFlashTool.App/Styles/Colors.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1817-侧栏底色对齐-html-原型)。
- 2026-12-09：按指定色值调整 Shell 侧栏、标题栏、项目筛选框及导航状态，并补充侧栏专用项目按钮样式；影响 `src/DiagnosticFlashTool.App/Styles/` 与 `src/DiagnosticFlashTool.App/MainWindow.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1816-侧栏与标题栏配色调整)。
- 2026-12-09：把工作区既有的 127 项未提交改动作为日志起点归档，使基线之前的改动也有据可查。涉及：`src/DiagnosticFlashTool.App` 拆分出 `WorkspaceViewModel`、`ShellPage` 与各页面 ViewModel，新增 `CanConnectionButton` 和 FlashProjects 发布配置；`src/DiagnosticFlashTool.Core` 新增 `ProjectSeedKeyDllConfig`、`FlashCommunication` 并移除 `EcuProductProfile`；`src/DiagnosticFlashTool.Infrastructure` 新增 `JsonAppSettingsRepository`，Seed&Key 抽为独立的 `DiagnosticFlashTool.SeedKey` 项目；删除 `DiagnosticFlashTool.Product.EcuX` 独立工程与 `docs/ECU专用烧写工具配置说明.md`；`docs/` 补充启动文件读取流程、类与方法功能清单、业务/时序/构造流程图，并同步刷新界面设计规范、软件功能说明与设计图集；`ui-preview/` 增加刷写项目方案稿与截图。
