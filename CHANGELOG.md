# 更新日志

本文件记录仓库的全部改动。**任何修改都必须在这里追加一条，并与改动同一次提交**；规则见 [AGENTS.md](AGENTS.md) 的「变更记录」一节。
`.githooks/pre-commit` 会拒绝没有同步 `CHANGELOG.md` 的提交，首次使用先执行一次 `git config core.hooksPath .githooks`。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，日期用本地日期（Asia/Shanghai）。
分类：`新增` / `变更` / `修复` / `移除` / `文档`。

---

## [Unreleased]

### 新增

- 2026-12-11：新增 `DiagnosticFlashTool.UI`，供其他 WPF 项目复用 Fluent 主题和控件。将 `src/DiagnosticFlashTool.App/Styles/` 中的通用样式迁至 `src/DiagnosticFlashTool.UI/Styles/`，将 `src/DiagnosticFlashTool.App/Views/Controls/` 中的通用控件迁至 `src/DiagnosticFlashTool.UI/Controls/`，更新 App 引用、`DiagnosticFlashTool.slnx`、`tools/check-ui-dimensions.ps1`、`tools/ui-preview/Program.cs`、`ui-preview/apply_B.py`、`ui-preview/apply_palette.py`、`ui-preview/patch_validate3.py`、`ui-preview/patch_validate4.py`、`AGENTS.md`、`README.md` 和 `docs/`。[界面设计变更记录](docs/界面设计变更记录.md#1838-抽取通用界面组件库)

- 2026-12-11：增加受版本管理的 WPF 页面预览宿主与截图差异工具，使用隔离 Mock 配置导出页面截图和视觉树几何，减少 UI 调整依赖人工目测；影响 `tools/ui-preview/`、`DiagnosticFlashTool.slnx` 和 `ui-preview/compare.py`。

- 2026-12-11：将手动报文帧 ID 的前缀与十六进制输入框封装为可双向绑定的复用控件，便于其他字段统一使用；影响 `src/DiagnosticFlashTool.App/Views/Controls/HexInputBox.xaml`、`HexInputBox.xaml.cs`、`Views/DeveloperOptionsView.xaml` 和 `docs/界面设计规范.md`；[界面设计变更记录](docs/界面设计变更记录.md#1837-复用十六进制输入控件)。

- 2026-12-09：建立根目录变更日志，并把「改动必须与记录同次提交」定为仓库规则：新增 `.githooks/pre-commit` 与 `tools/check-changelog.ps1`，校验暂存内容里是否包含 `CHANGELOG.md`（脚本保存为 UTF-8 with BOM，Windows PowerShell 5.1 需 `-ExecutionPolicy Bypass` 运行），并已在本机启用 `git config core.hooksPath .githooks`；[AGENTS.md](AGENTS.md) 增加「变更记录」一节，[README.md](README.md) 的历史记录补充入口。

### 修复

- 2026-12-14：将 App 目标框架恢复为 `net10.0-windows`，使其与 .NET 10 SDK 和所引用项目兼容；影响 `src/DiagnosticFlashTool.App/DiagnosticFlashTool.App.csproj`。

- 2026-12-11：为项目选择器的祖先高度绑定提供共享输入高度回退，避免首次布局时绑定尚未解析而将 `UnsetValue` 写入 `Height`；影响 `src/DiagnosticFlashTool.App/Views/Controls/WorkspaceProjectSelector.xaml`。

- 2026-12-11：将页面截图脚本的可执行文件与输出目录改为基于脚本位置计算，修复旧工作区绝对路径导致无法启动和保存截图的问题；影响 `ui-preview/capture*.ps1`。

- 2026-12-11：将页头行高度资源声明为 `GridLength`，匹配 `RowDefinition.Height` 的属性类型，避免算法配置页初始化时触发 `XamlParseException`；影响 `src/DiagnosticFlashTool.App/Styles/Layout/Dimensions.xaml` 与 `Styles/Controls/PageHeaderStyles.xaml`；[界面设计变更记录](docs/界面设计变更记录.md#1823-页头行尺寸资源类型修正)。

### 变更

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
