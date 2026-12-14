$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Xml.Linq

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$appRoot = Join-Path $repositoryRoot 'src/DiagnosticFlashTool.App'
$uiRoot = Join-Path $repositoryRoot 'src/DiagnosticFlashTool.UI'
$xamlFiles = @(
    Get-ChildItem (Join-Path $appRoot 'Views') -Filter '*.xaml' -Recurse
    Get-ChildItem (Join-Path $uiRoot 'Controls') -Filter '*.xaml' -Recurse
    Get-Item (Join-Path $appRoot 'MainWindow.xaml')
)
$dimensionedControls = @('Button', 'TextBox', 'PasswordBox', 'ComboBox', 'ToggleButton', 'ProgressBar', 'DataGrid')
$dimensionProperties = @('Height', 'MinHeight')
$violations = [System.Collections.Generic.List[string]]::new()

foreach ($file in $xamlFiles) {
    $document = [System.Xml.Linq.XDocument]::Load($file.FullName)
    $relativePath = $file.FullName.Substring($repositoryRoot.Length + 1)

    foreach ($element in $document.Descendants()) {
        if ($dimensionedControls -notcontains $element.Name.LocalName) {
            continue
        }

        foreach ($propertyName in $dimensionProperties) {
            $attribute = $element.Attribute($propertyName)
            if ($null -ne $attribute -and $attribute.Value -match '^\d+(\.\d+)?$') {
                $message = '{0}: <{1}> has literal {2}={3}. Use a shared style or a named dimension resource.' -f @($relativePath, $element.Name.LocalName, $propertyName, $attribute.Value)
                $violations.Add($message)
            }
        }
    }
}

if ($violations.Count -gt 0) {
    $violations | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    exit 1
}

Write-Host 'UI dimension check passed.'
