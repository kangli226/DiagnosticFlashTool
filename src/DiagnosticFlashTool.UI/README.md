# DiagnosticFlashTool.UI

面向 .NET 10 WPF 的组件库。通用主程序和刷写项目独立版共用此库。类库依赖 .NET 10 WPF。

## 资源入口

WPF 项目引用 `DiagnosticFlashTool.UI.csproj`，在 `App.xaml` 将 `Application.ThemeMode` 设为 `Light`，并将下列资源字典加入 `ResourceDictionary.MergedDictionaries`。

```xml
<ProjectReference Include="..\DiagnosticFlashTool.UI\DiagnosticFlashTool.UI.csproj" />
```

```xml
<ResourceDictionary Source="pack://application:,,,/DiagnosticFlashTool.UI;component/Styles/ComponentStyles.xaml" />
```

共享资源提供颜色、画刷、字体和尺寸，以及 `Button.*`、`Input.*`、`DataGrid.*`、`Card.*`、`HeaderedCard.*`、`FormFieldRowStyle` 和 `PageHeader.Standard` 等样式。[资源索引](../../docs/02_设计文档/界面设计规范.md#3-资源入口与准入)

扩展控件时按[圆角分级与复用](../../docs/02_设计文档/界面设计规范.md#84-圆角分级与复用)继承共享样式。新模板从 [Brushes.xaml](Styles/Brushes.xaml) 选取对应的圆角资源，进度条沿用 [`SoftProgressBarStyle`](../../docs/02_设计文档/界面设计模板.md#进度条)。

## 控件

- `FluentIcon` 与 `FluentButtonAssist` 提供共享图标和按钮状态资源行为。
- `HeaderedCard` 与 `CardContentPanel` 提供通用卡片和纵向内容布局。
- `PageHeader` 提供页面上下文标记和操作区。
- `PathActionSplitButton`、`HexInputBox` 提供可绑定的路径操作和十六进制输入。
- `CornerRadiusClipBehavior` 与 `ListBoxAutoScrollBehavior` 提供通用 WPF 附加行为。

页面声明 `xmlns:ui="clr-namespace:DiagnosticFlashTool.UI.Controls;assembly=DiagnosticFlashTool.UI"` 后可绑定控件属性。

```xml
<StackPanel>
    <TextBlock x:Name="FrameIdLabel" Text="帧 ID" />
    <ui:HexInputBox Height="{StaticResource ControlHeight.Input}"
                    AutomationProperties.LabeledBy="{Binding ElementName=FrameIdLabel}"
                    Text="{Binding FrameId}" />
</StackPanel>
```

`HexInputBox.Text` 默认双向绑定，`PrefixText` 默认为 `0x`。使用方负责解析和校验输入。

应用内的 `CanConnectionButton`、`WorkspaceProjectSelector`、项目编辑与固件配置表单、`LogEntryList` 继续在 App 内复用。它们承载设备状态、工作区绑定或日志显示规则。
