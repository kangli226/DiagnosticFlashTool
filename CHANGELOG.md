# 更新日志

本文件记录仓库的全部改动。**任何修改都必须在这里追加一条，并与改动同一次提交**；规则见 [AGENTS.md](AGENTS.md) 的「变更记录」一节。
`.githooks/pre-commit` 会拒绝没有同步 `CHANGELOG.md` 的提交，首次使用先执行一次 `git config core.hooksPath .githooks`。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，日期用本地日期（Asia/Shanghai）。
分类：`新增` / `变更` / `修复` / `移除` / `文档`。

---

## [Unreleased]

### 新增

- 2026-12-09：建立根目录变更日志，并把「改动必须与记录同次提交」定为仓库规则：新增 `.githooks/pre-commit` 与 `tools/check-changelog.ps1`，校验暂存内容里是否包含 `CHANGELOG.md`（脚本保存为 UTF-8 with BOM，Windows PowerShell 5.1 需 `-ExecutionPolicy Bypass` 运行），并已在本机启用 `git config core.hooksPath .githooks`；[AGENTS.md](AGENTS.md) 增加「变更记录」一节，[README.md](README.md) 的历史记录补充入口。

### 修复

- 2026-12-11：将页头行高度资源声明为 `GridLength`，匹配 `RowDefinition.Height` 的属性类型，避免算法配置页初始化时触发 `XamlParseException`；影响 `src/DiagnosticFlashTool.App/Styles/Layout/Dimensions.xaml` 与 `Styles/Controls/PageHeaderStyles.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1823-页头行尺寸资源类型修正)。

### 变更

- 2026-12-11：将项目选择、报文类型及其他标准下拉框统一为 6 DIP 圆角，并由共享样式应用，避免页面实例各自配置圆角；影响 `src/DiagnosticFlashTool.App/Styles/Brushes.xaml`、`Styles/Controls/InputStyles.xaml`、`Views/Controls/WorkspaceProjectSelector.xaml`、`WorkspaceProjectSelector.xaml.cs`、`Views/DeveloperOptionsView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1824-下拉框圆角统一)。

- 2026-12-10：将共享控件固定高度和图标尺寸集中到公共令牌文件，并增加 XML 检查阻止页面重新写入数字高度，减少逐页调整重复尺寸的工作；影响 `src/DiagnosticFlashTool.App/Styles/`、`Views/`、`MainWindow.xaml`、`tools/check-ui-dimensions.ps1` 和界面设计文档；[界面设计变更记录](docs/界面设计变更记录.md#1822-共享控件尺寸令牌集中管理)。

- 2026-12-10：将开发者选项页顶部项目下拉框高度设为 26 DIP，与标准下拉框尺寸保持一致；影响 `src/DiagnosticFlashTool.App/Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1821-开发者选项项目选择器高度调整)。

- 2026-12-10：统一开发者选项顶部工具行的控件高度、按钮最小宽度、圆角、字号和图标尺寸，改善操作区的一致性与可点击性；影响 `src/DiagnosticFlashTool.App/Styles/Brushes.xaml`、`Styles/Typography.xaml`、`Styles/Controls/ButtonStyles.xaml`、`Views/Controls/WorkspaceProjectSelector.xaml`、`WorkspaceProjectSelector.xaml.cs`、`CanConnectionButton.xaml`、`CanConnectionButton.xaml.cs` 与 `Views/DeveloperOptionsView.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1820-开发者选项顶部操作区尺寸统一)。

- 2026-12-10：把按钮改为三级视觉，主流程入口用实心主色、常规功能用浅蓝底纹描边、行内辅助操作保持无边框，危险操作改用同权重的软红底纹以保留危险语义；影响 `src/DiagnosticFlashTool.App/Styles/` 与 `src/DiagnosticFlashTool.App/Views/`；[界面设计变更记录](docs/界面设计变更记录.md#1819-三级按钮视觉v46)。
- 2026-12-09：将侧栏常规、弱化及选中文字颜色对齐 HTML 原型，并降低分组标题亮度；影响 `src/DiagnosticFlashTool.App/Styles/Colors.xaml` 与 `src/DiagnosticFlashTool.App/Styles/Shell/ShellStyles.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1818-侧栏文字颜色对齐-html-原型)。
- 2026-12-09：将侧栏底色和选中项底色对齐原型 HTML 中的 `#1E242B`、`#263447`；影响 `src/DiagnosticFlashTool.App/Styles/Colors.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1817-侧栏底色对齐-html-原型)。
- 2026-12-09：按指定色值调整 Shell 侧栏、标题栏、项目筛选框及导航状态，并补充侧栏专用项目按钮样式；影响 `src/DiagnosticFlashTool.App/Styles/` 与 `src/DiagnosticFlashTool.App/MainWindow.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1816-侧栏与标题栏配色调整)。
- 2026-12-09：把工作区既有的 127 项未提交改动作为日志起点归档，使基线之前的改动也有据可查。涉及：`src/DiagnosticFlashTool.App` 拆分出 `WorkspaceViewModel`、`ShellPage` 与各页面 ViewModel，新增 `CanConnectionButton` 和 FlashProjects 发布配置；`src/DiagnosticFlashTool.Core` 新增 `ProjectSeedKeyDllConfig`、`FlashCommunication` 并移除 `EcuProductProfile`；`src/DiagnosticFlashTool.Infrastructure` 新增 `JsonAppSettingsRepository`，Seed&Key 抽为独立的 `DiagnosticFlashTool.SeedKey` 项目；删除 `DiagnosticFlashTool.Product.EcuX` 独立工程与 `docs/ECU专用烧写工具配置说明.md`；`docs/` 补充启动文件读取流程、类与方法功能清单、业务/时序/构造流程图，并同步刷新界面设计规范、软件功能说明与设计图集；`ui-preview/` 增加刷写项目方案稿与截图。
