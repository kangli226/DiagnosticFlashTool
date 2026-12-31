param(
    [ValidateSet('Debug', 'Release', 'FlashProjects')]
    [string]$Configuration = 'Debug'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$allowed = @{
    App = @('Application', 'Core', 'Infrastructure', 'UI')
    Application = @('Core', 'Infrastructure', 'SeedKey')
    Infrastructure = @('Core', 'SeedKey')
    SeedKeyWorker = @('SeedKey')
    Core = @()
    SeedKey = @()
    UI = @()
}

# Check evaluated items so imported and conditional references are included.
[xml]$solution = Get-Content -LiteralPath (Join-Path $root 'DiagnosticFlashTool.slnx') -Encoding UTF8 -Raw
$projects = @{}
foreach ($entry in $solution.SelectNodes('//Project[@Path]')) {
    if ($entry.Path -notmatch '^src[\\/]') { continue }
    $name = [IO.Path]::GetFileNameWithoutExtension($entry.Path) -replace '^DiagnosticFlashTool\.', ''
    if (!$allowed.ContainsKey($name) -or $projects.ContainsKey($name)) {
        throw "Unexpected or duplicate source project: $($entry.Path)"
    }
    $projects[$name] = (Resolve-Path -LiteralPath (Join-Path $root $entry.Path)).Path
}
foreach ($name in $allowed.Keys) {
    if (!$projects.ContainsKey($name)) { throw "Missing source project: $name" }
}

foreach ($name in ($projects.Keys | Sort-Object)) {
    $json = & dotnet msbuild $projects[$name] -nologo "-property:Configuration=$Configuration" `
        '-getProperty:Nullable,ImplicitUsings,EnableNETAnalyzers' '-getItem:ProjectReference'
    if ($LASTEXITCODE -ne 0) { throw "MSBuild could not evaluate $name. $json" }
    $evaluation = ($json -join [Environment]::NewLine) | ConvertFrom-Json
    $properties = $evaluation.Properties
    if ($properties.Nullable -ne 'enable' -or $properties.ImplicitUsings -ne 'enable' -or
        $properties.EnableNETAnalyzers -ne 'true') {
        throw "$name requires Nullable, ImplicitUsings and EnableNETAnalyzers."
    }

    $targets = foreach ($dependency in $allowed[$name]) { $projects[$dependency] }
    foreach ($reference in $evaluation.Items.ProjectReference) {
        if ($reference.FullPath -notin @($targets)) {
            throw "Disallowed project reference: $name -> $($reference.Identity)"
        }
    }
    Write-Output "$name OK"
}
Write-Output "Project reference check passed ($Configuration, $($projects.Count) projects)."
