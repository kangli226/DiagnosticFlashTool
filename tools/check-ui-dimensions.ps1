param([switch]$ReviewResources)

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

# XAML resources can be consumed by external hosts and dynamic lookup.
# Candidate findings are opt-in. Only direct page violations fail the check.
$styleFiles = @(
    Get-ChildItem (Join-Path $appRoot 'Styles') -Filter '*.xaml' -Recurse
    Get-ChildItem (Join-Path $uiRoot 'Styles') -Filter '*.xaml' -Recurse
    Get-Item (Join-Path $appRoot 'App.xaml')
)
$keyName = [System.Xml.Linq.XName]::Get('Key','http://schemas.microsoft.com/winfx/2006/xaml')
$widths = @{}
$templates = @{}
$keys = @{}
$references = @{}
$literalColor = '^#(?:[a-fA-F0-9]{3,4}|[a-fA-F0-9]{6}|[a-fA-F0-9]{8})$'
foreach ($file in ($xamlFiles + $styleFiles)) {
    $document = [System.Xml.Linq.XDocument]::Load($file.FullName, [System.Xml.Linq.LoadOptions]::SetLineInfo)
    $relativePath = $file.FullName.Substring($repositoryRoot.Length + 1)
    $page = $xamlFiles -contains $file
    foreach ($element in $document.Root.DescendantsAndSelf()) {
        $type = $element.Name.LocalName
        $where = '{0}:{1}' -f $relativePath, ([System.Xml.IXmlLineInfo]$element).LineNumber
        if ($page -and $type -in $dimensionedControls) {
            foreach ($propertyName in $dimensionProperties) {
                $attribute = $element.Attribute($propertyName)
                if ($null -ne $attribute -and $attribute.Value -match '^\d+(\.\d+)?$') {
                    $violations.Add("$where <$type> has literal $propertyName=$($attribute.Value). Use a shared style or a named dimension resource.")
                }
            }
        }
        $key = $element.Attribute($keyName)
        if ($ReviewResources -and $key -and $type -in 'Style','ControlTemplate','DataTemplate' -and !$key.Value.StartsWith('{')) {
            $keys[$key.Value] = $where
        }
        if ($type -eq 'Color' -and $element.Value -match $literalColor -and $file.Name -notin 'Colors.xaml','FluentTheme.xaml') {
            if ($page) { $violations.Add("Literal Color at $where") }
            elseif ($ReviewResources) { Write-Host "Review color $where $($element.Value)" }
        }
        foreach ($attribute in $element.Attributes()) {
            $name = $attribute.Name.LocalName
            $value = $attribute.Value
            if ($value -match $literalColor -and ($name -in 'Background','Foreground','Color','Fill','Stroke','BorderBrush' -or ($type -eq 'Setter' -and $name -eq 'Value'))) {
                if ($page) {
                    $violations.Add("$where <$type> has literal $name=$value. Use a brush resource.")
                } elseif ($ReviewResources) {
                    Write-Host "Review color $where <$type> $name=$value"
                }
            }
            if (!$ReviewResources) { continue }
            if ($page -and $type -in $dimensionedControls -and $name -in 'Width','MinWidth' -and $value -match '^\d+(\.\d+)?$') {
                $widths["$type $name=$value"] += @($where)
            }
            foreach ($match in [regex]::Matches($value, '\{(?:Static|Dynamic)Resource\s+([^,}\s]+)')) {
                $references[$match.Groups[1].Value] = $true
            }
        }
        if ($ReviewResources -and $type -in 'ControlTemplate','DataTemplate') {
            $copy = [System.Xml.Linq.XElement]::new($element)
            $copy.SetAttributeValue($keyName, $null)
            $templates[$copy.ToString([System.Xml.Linq.SaveOptions]::DisableFormatting)] += @($where)
        }
    }
}

if ($ReviewResources) {
    foreach ($item in ($widths.GetEnumerator() | Sort-Object Name)) {
        if ($item.Value.Count -gt 1) { Write-Host "Review width $($item.Key) at $($item.Value -join ', ')" }
    }
    foreach ($locations in $templates.Values) {
        if ($locations.Count -gt 1) { Write-Host "Review duplicate template at $($locations -join ', ')" }
    }
    $code = Get-ChildItem $appRoot,$uiRoot -Filter '*.cs' -Recurse |
        Where-Object { $_.FullName -notmatch '[\\/](?:obj|bin)[\\/]' } |
        ForEach-Object { [IO.File]::ReadAllText($_.FullName) }
    $source = $code -join [Environment]::NewLine
    foreach ($key in ($keys.Keys | Sort-Object)) {
        if (!$references.ContainsKey($key) -and !$source.Contains('"' + $key + '"')) {
            Write-Host "Review unreferenced key $key at $($keys[$key])"
        }
    }
}

if ($violations.Count -gt 0) {
    $violations | ForEach-Object { Write-Host $_ -ForegroundColor Red }
    exit 1
}

Write-Host 'UI dimension check passed.'
