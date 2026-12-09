# 更新日志

本文件记录仓库的全部改动。**任何修改都必须在这里追加一条，并与改动同一次提交**；规则见 [AGENTS.md](AGENTS.md) 的「变更记录」一节。
`.githooks/pre-commit` 会拒绝没有同步 `CHANGELOG.md` 的提交，首次使用先执行一次 `git config core.hooksPath .githooks`。

格式参考 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，日期用本地日期（Asia/Shanghai）。
分类：`新增` / `变更` / `修复` / `移除` / `文档`。

---

## [Unreleased]

### 新增

- 2026-12-09：建立根目录变更日志，并把「改动必须与记录同次提交」定为仓库规则：新增 `.githooks/pre-commit` 与 `tools/check-changelog.ps1`，校验暂存内容里是否包含 `CHANGELOG.md`（脚本保存为 UTF-8 with BOM，Windows PowerShell 5.1 需 `-ExecutionPolicy Bypass` 运行），并已在本机启用 `git config core.hooksPath .githooks`；[AGENTS.md](AGENTS.md) 增加「变更记录」一节，[README.md](README.md) 的历史记录补充入口。

### 变更

- 2026-12-09：把工作区既有的 127 项未提交改动作为日志起点归档，使基线之前的改动也有据可查。涉及：`src/DiagnosticFlashTool.App` 拆分出 `WorkspaceViewModel`、`ShellPage` 与各页面 ViewModel，新增 `CanConnectionButton` 和 FlashProjects 发布配置；`src/DiagnosticFlashTool.Core` 新增 `ProjectSeedKeyDllConfig`、`FlashCommunication` 并移除 `EcuProductProfile`；`src/DiagnosticFlashTool.Infrastructure` 新增 `JsonAppSettingsRepository`，Seed&Key 抽为独立的 `DiagnosticFlashTool.SeedKey` 项目；删除 `DiagnosticFlashTool.Product.EcuX` 独立工程与 `docs/ECU专用烧写工具配置说明.md`；`docs/` 补充启动文件读取流程、类与方法功能清单、业务/时序/构造流程图，并同步刷新界面设计规范、软件功能说明与设计图集；`ui-preview/` 增加刷写项目方案稿与截图。
