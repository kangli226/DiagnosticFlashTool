using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DiagnosticFlashTool.App;
using DiagnosticFlashTool.App.ViewModels;
using DiagnosticFlashTool.Core.Configuration;
using DiagnosticFlashTool.Core.Flashing;
using DiagnosticFlashTool.Infrastructure.Configuration;
using DiagnosticApp = DiagnosticFlashTool.App.App;

namespace DiagnosticFlashTool.UiPreview;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Any(argument => argument is "--help" or "-h"))
        {
            PrintUsage();
            return 0;
        }

        bool reviewSettings = args is ["--settings-review"];
        PreviewOptions options;
        string runPrefix;
        try
        {
            options = PreviewOptions.Parse(reviewSettings ? [] : args, AppContext.BaseDirectory);
            Directory.CreateDirectory(options.OutputDirectory);
            runPrefix = $"preview-{DateTime.Now:yyyyMMdd-HHmmssfff}-{Guid.NewGuid():N}";
            var mockDirectory = Path.Combine(AppContext.BaseDirectory, $"mock-data-{runPrefix}");
            Directory.CreateDirectory(mockDirectory);
            CreateMockConfiguration(mockDirectory);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            PrintUsage();
            return 2;
        }

        Console.OutputEncoding = new UTF8Encoding(false);
        Console.WriteLine($"输出目录：{options.OutputDirectory}");
        Console.WriteLine($"本次运行前缀：{runPrefix}");
        using var bindingLog = new TextWriterTraceListener(Path.Combine(options.OutputDirectory, $"{runPrefix}-binding-errors.log"));
        PresentationTraceSources.DataBindingSource.Listeners.Add(bindingLog);
        PresentationTraceSources.DataBindingSource.Switch.Level = SourceLevels.Error;

        try
        {
            var app = new DiagnosticApp();
            app.InitializeComponent();
            if (reviewSettings)
            {
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                app.StartupUri = new Uri("pack://application:,,,/DiagnosticFlashTool.UiPreview;component/SettingsReviewWindow.xaml");
                return app.Run();
            }
            app.StartupUri = new Uri("pack://application:,,,/DiagnosticFlashTool;component/MainWindow.xaml");
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            EventManager.RegisterClassHandler(typeof(MainWindow), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((sender, _) =>
                {
                    var window = (MainWindow)sender;
                    window.Opacity = 0;
                    window.ShowInTaskbar = false;
                    window.Left = -32000;
                    window.Top = -32000;
                }));

            _ = app.Dispatcher.InvokeAsync(() => _ = RunAsync(app, options, runPrefix), DispatcherPriority.ApplicationIdle);
            return app.Run();
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            bindingLog.Flush();
        }
    }

    private static async Task RunAsync(DiagnosticApp app, PreviewOptions options, string runPrefix)
    {
        var exitCode = 1;
        try
        {
            await WaitForAsync(() => app.MainWindow is MainWindow { IsLoaded: true }, "主窗口加载");
            var window = (MainWindow)app.MainWindow;
            if (window.DataContext is not MainViewModel viewModel)
            {
                throw new InvalidOperationException("主窗口没有绑定 MainViewModel。");
            }

            await viewModel.InitializeAsync();
            if (viewModel.Workspace.SelectedDeviceType != "Mock")
            {
                throw new InvalidOperationException("预览宿主未能切换到隔离 Mock 设备。");
            }

            if (options.WidthDip < window.MinWidth || options.HeightDip < window.MinHeight)
            {
                throw new ArgumentOutOfRangeException(nameof(options),
                    $"目标尺寸不能小于 MainWindow 最小尺寸 {window.MinWidth:0} × {window.MinHeight:0} DIP。");
            }

            window.WindowState = WindowState.Normal;
            window.Width = options.WidthDip;
            window.Height = options.HeightDip;
            await window.Dispatcher.InvokeAsync(window.UpdateLayout, DispatcherPriority.ApplicationIdle);

            var project = viewModel.Workspace.Projects.FirstOrDefault()
                ?? throw new InvalidOperationException("Mock 配置没有加载预览项目。");

            foreach (var page in options.Pages)
            {
                var operation = window.Dispatcher.InvokeAsync(
                    () => NavigateToPage(viewModel, project, page), DispatcherPriority.ApplicationIdle);
                if (!await operation.Task)
                {
                    throw new InvalidOperationException($"无法导航到页面 {page}。");
                }

                await window.Dispatcher.InvokeAsync(() =>
                {
                    window.UpdateLayout();
                    ((FrameworkElement)window.Content).UpdateLayout();
                }, DispatcherPriority.ApplicationIdle);

                await CapturePageAsync(window, page, options.RenderDpi, options.OutputDirectory, runPrefix);
                Console.WriteLine($"已捕获 {page}");
            }

            exitCode = 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
        }
        finally
        {
            try
            {
                if (app.MainWindow?.DataContext is MainViewModel viewModel)
                {
                    await viewModel.DisposeAsync();
                }
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine($"Mock 工作区清理失败：{exception.Message}");
                exitCode = 1;
            }

            app.Shutdown(exitCode);
        }
    }

    private static bool NavigateToPage(MainViewModel viewModel, ProjectConfigEntry project, ShellPage page) => page switch
    {
        ShellPage.ProjectFirmwareFlash => viewModel.NavigateToProjectPage(project, (int)ShellPage.ProjectFirmwareFlash),
        ShellPage.ProjectFlashConfig => viewModel.NavigateToProjectPage(project, (int)ShellPage.ProjectFlashConfig),
        _ => viewModel.NavigateToUdsPage((int)page)
    };

    private static async Task CapturePageAsync(MainWindow window, ShellPage page, double renderDpi,
        string outputDirectory, string runPrefix)
    {
        var content = window.Content as FrameworkElement
            ?? throw new InvalidOperationException("主窗口内容不是 FrameworkElement。");
        content.UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(content);
        var renderScale = renderDpi / 96d;
        var pixelWidth = Math.Max(1, (int)Math.Ceiling(content.ActualWidth * renderScale));
        var pixelHeight = Math.Max(1, (int)Math.Ceiling(content.ActualHeight * renderScale));
        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight,
            renderDpi, renderDpi, PixelFormats.Pbgra32);
        bitmap.Render(content);

        var imagePath = Path.Combine(outputDirectory, $"{runPrefix}-{page}.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(imagePath))
        {
            encoder.Save(stream);
        }

        var snapshot = new VisualTreeSnapshot(
            page.ToString(),
            content.ActualWidth,
            content.ActualHeight,
            dpi.PixelsPerInchX,
            dpi.PixelsPerInchY,
            renderDpi,
            pixelWidth,
            pixelHeight,
            ReadVisualElements(content));
        var jsonPath = Path.Combine(outputDirectory, $"{runPrefix}-{page}.visual-tree.json");
        await File.WriteAllTextAsync(jsonPath, JsonSerializer.Serialize(snapshot, JsonOptions), new UTF8Encoding(false));
    }

    private static IReadOnlyList<VisualElementSnapshot> ReadVisualElements(FrameworkElement root)
    {
        var elements = new List<VisualElementSnapshot>();
        WalkVisualTree(root, root, "0", 0, elements);
        return elements;
    }

    private static void WalkVisualTree(DependencyObject current, FrameworkElement root, string path, int depth,
        ICollection<VisualElementSnapshot> elements)
    {
        if (current is FrameworkElement element)
        {
            var bounds = ReadBounds(element, root);
            var styleSource = DependencyPropertyHelper.GetValueSource(element, FrameworkElement.StyleProperty);
            elements.Add(new VisualElementSnapshot(
                path,
                depth,
                element.GetType().FullName ?? element.GetType().Name,
                element.Name,
                AutomationProperties.GetName(element),
                bounds?.X,
                bounds?.Y,
                bounds?.Width,
                bounds?.Height,
                element.ActualWidth,
                element.ActualHeight,
                FormatThickness(element.Margin),
                FormatThickness(ReadPadding(element)),
                element.Visibility.ToString(),
                element.IsEnabled,
                element.Style?.TargetType.FullName,
                styleSource.BaseValueSource.ToString()));
        }

        var childCount = VisualTreeHelper.GetChildrenCount(current);
        for (var index = 0; index < childCount; index++)
        {
            WalkVisualTree(VisualTreeHelper.GetChild(current, index), root, $"{path}/{index}", depth + 1, elements);
        }
    }

    private static Rect? ReadBounds(FrameworkElement element, FrameworkElement root)
    {
        if (ReferenceEquals(element, root))
        {
            return new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        }

        try
        {
            return element.TransformToAncestor(root).TransformBounds(new Rect(element.RenderSize));
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static Thickness? ReadPadding(FrameworkElement element) => element switch
    {
        Control control => control.Padding,
        Border border => border.Padding,
        _ => null
    };

    private static string FormatThickness(Thickness? value) => value is { } thickness
        ? string.Join(",", thickness.Left.ToString("0.##", CultureInfo.InvariantCulture),
            thickness.Top.ToString("0.##", CultureInfo.InvariantCulture),
            thickness.Right.ToString("0.##", CultureInfo.InvariantCulture),
            thickness.Bottom.ToString("0.##", CultureInfo.InvariantCulture))
        : string.Empty;

    private static async Task WaitForAsync(Func<bool> condition, string action)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition())
        {
            if (stopwatch.ElapsedMilliseconds >= 10000)
            {
                throw new TimeoutException($"等待超时：{action}");
            }

            await Task.Delay(25);
        }
    }

    private static void CreateMockConfiguration(string directory)
    {
        Directory.CreateDirectory(directory);
        var testRootField = typeof(AppConfigurationPaths).GetField("TestRootDirectory",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new MissingFieldException(typeof(AppConfigurationPaths).FullName, "TestRootDirectory");
        testRootField.SetValue(null, directory);

        var paths = new AppConfigurationPaths();
        File.WriteAllText(paths.SettingsFilePath, """
            {
                "SelectedDeviceType": "Mock",
                "SelectedCanChannel": "1",
                "SelectedBaudRate": "500K",
                "UserRole": "系统管理员",
                "LogFileEnabled": false,
                "KeepRunningInTray": false
            }
            """, new UTF8Encoding(false));

        var firmwarePath = Path.Combine(directory, "preview.bin");
        File.WriteAllBytes(firmwarePath, Enumerable.Range(0, 1024).Select(index => (byte)(index % 256)).ToArray());

        var bootRepository = new JsonBootConfigRepository(paths);
        var programming = BuiltInFlowStepTemplateCatalog.FindById("session.programming")!.CreateStep(1);
        var download = BuiltInFlowStepTemplateCatalog.FindById("download.application")!.CreateStep(2);
        download.BlockSize = "0x80";
        var reset = BuiltInFlowStepTemplateCatalog.FindById("reset.hard")!.CreateStep(3);
        bootRepository.Save("preview.json", new BootConfig
        {
            Name = "UI 预览流程",
            Flow = [programming, download, reset]
        });

        new JsonProjectConfigRepository(paths).SaveAll(
        [
            new ProjectConfigEntry
            {
                ProjectName = "UI 预览项目",
                BootConfigFile = "preview.json",
                CanProtocol = "CAN",
                BaudRate = "500K",
                PhysicalRequestId = "0x700",
                FunctionalRequestId = "0x7DF",
                ResponseAddressId = "0x708",
                FlashFilePath = firmwarePath
            }
        ]);
    }

    private static void PrintUsage() => Console.WriteLine("""
        WPF 页面预览工具

        用法：dotnet run --project tools/ui-preview/DiagnosticFlashTool.UiPreview.csproj -- [选项]
        选项：
          --all                 捕获全部 Shell 页面（默认）
          --page <ShellPage>    仅捕获一个页面，例如 DeveloperOptions 或 FlowConfig
          --settings-review     单独使用，打开系统设置交互原型与原版问题标注
          --output <目录>       输出根目录，默认为当前工具构建输出目录
          --width <DIP>         主窗口宽度，默认 1180
          --height <DIP>        主窗口高度，默认 760
          --dpi <数值>          PNG 输出 DPI，默认 96；布局 DPI 写入 JSON
          --help                显示此帮助

        每次运行写入带唯一前缀的 PNG、视觉树 JSON 和绑定错误日志，Mock 配置位于当前工具构建输出目录。
        """);
}

internal sealed record VisualTreeSnapshot(
    string Page,
    double ContentWidthDip,
    double ContentHeightDip,
    double LayoutDpiX,
    double LayoutDpiY,
    double RenderDpi,
    int PixelWidth,
    int PixelHeight,
    IReadOnlyList<VisualElementSnapshot> Elements);

internal sealed record VisualElementSnapshot(
    string VisualPath,
    int Depth,
    string Type,
    string Name,
    string AutomationName,
    double? X,
    double? Y,
    double? Width,
    double? Height,
    double ActualWidth,
    double ActualHeight,
    string Margin,
    string Padding,
    string Visibility,
    bool IsEnabled,
    string? StyleTargetType,
    string StyleValueSource);

internal sealed record PreviewOptions(string OutputDirectory, IReadOnlyList<ShellPage> Pages, double WidthDip,
    double HeightDip, double RenderDpi)
{
    public static PreviewOptions Parse(string[] args, string defaultOutputDirectory)
    {
        string? outputDirectory = null;
        var pages = new List<ShellPage>();
        var allPages = false;
        var widthDip = 1180d;
        var heightDip = 760d;
        var renderDpi = 96d;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            switch (argument)
            {
                case "--all":
                    allPages = true;
                    break;
                case "--page":
                    var pageText = ReadValue(args, ref index, argument);
                    if (!Enum.TryParse<ShellPage>(pageText, true, out var page) || !Enum.IsDefined(page))
                    {
                        throw new ArgumentException($"未知页面 '{pageText}'。可用值：{string.Join(", ", Enum.GetNames<ShellPage>())}");
                    }
                    pages.Add(page);
                    break;
                case "--output":
                    outputDirectory = ReadValue(args, ref index, argument);
                    break;
                case "--width":
                    widthDip = ReadPositiveDouble(args, ref index, argument);
                    break;
                case "--height":
                    heightDip = ReadPositiveDouble(args, ref index, argument);
                    break;
                case "--dpi":
                    renderDpi = ReadPositiveDouble(args, ref index, argument);
                    break;
                default:
                    throw new ArgumentException($"未知选项 '{argument}'。");
            }
        }

        if (allPages && pages.Count > 0)
        {
            throw new ArgumentException("--all 和 --page 不能同时使用。");
        }

        var selectedPages = allPages || pages.Count == 0 ? Enum.GetValues<ShellPage>() : pages.Distinct().ToArray();
        return new PreviewOptions(
            Path.GetFullPath(outputDirectory ?? defaultOutputDirectory),
            selectedPages,
            widthDip,
            heightDip,
            renderDpi);
    }

    private static string ReadValue(string[] args, ref int index, string option)
    {
        if (++index >= args.Length || args[index].StartsWith("--", StringComparison.Ordinal))
        {
            throw new ArgumentException($"选项 {option} 缺少参数。");
        }

        return args[index];
    }

    private static double ReadPositiveDouble(string[] args, ref int index, string option)
    {
        var value = ReadValue(args, ref index, option);
        if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            || !double.IsFinite(number)
            || number <= 0)
        {
            throw new ArgumentException($"选项 {option} 必须是大于零的 DIP 数值。");
        }

        return number;
    }
}
