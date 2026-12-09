# 校验：本次暂存的改动是否同步更新了 CHANGELOG.md
# 规则见 AGENTS.md 的「变更记录」一节，与 .githooks/pre-commit 判断逻辑一致。用法：
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\check-changelog.ps1
# 本文件必须保存为 UTF-8 with BOM：Windows PowerShell 5.1 读无 BOM 的 UTF-8 会把中文按 GBK 解析而报语法错误。

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $staged = @(git diff --cached --name-only --diff-filter=ACMRD)
    if ($staged.Count -eq 0) {
        Write-Host '没有暂存改动，无需校验。'
        exit 0
    }

    $others = @($staged | Where-Object { $_ -ne 'CHANGELOG.md' })
    if ($others.Count -eq 0) {
        Write-Host '通过：本次只改了 CHANGELOG.md。'
        exit 0
    }

    if ($staged -contains 'CHANGELOG.md') {
        Write-Host ("通过：改动 {0} 个文件，CHANGELOG.md 已同步。" -f $others.Count)
        exit 0
    }

    Write-Host '未通过：改了文件，但没有暂存 CHANGELOG.md。' -ForegroundColor Red
    Write-Host ''
    Write-Host '  涉及文件（最多 10 个）：'
    $others | Select-Object -First 10 | ForEach-Object { Write-Host ("    " + $_) }
    Write-Host ''
    Write-Host '  补救：在 CHANGELOG.md 的 ## [Unreleased] 下按分类追加一条，git add CHANGELOG.md 后重新提交。'
    exit 1
}
finally {
    Pop-Location
}
