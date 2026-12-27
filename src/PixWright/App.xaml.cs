using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using PixWright.Core.Models;
using PixWright.Core.Services;
using PixWright.Services;

namespace PixWright;

public partial class App : Application
{
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public AppServices Services { get; private set; } = null!;
    public IReadOnlyList<string> StartupImportPaths { get; private set; } = [];

    public static App? Instance => Current as App;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnAnyWindowLoaded));
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            LogService.Error("Unhandled AppDomain exception", args.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogService.Error("Unobserved task exception", args.Exception);
            args.SetObserved();
        };

        StartupImportPaths = ParseImportArguments(e.Args);

        try
        {
            Services = AppServices.Create();
        }
        catch (Exception ex)
        {
            LogService.Error("Startup initialization failed", ex);
            MessageBox.Show("PixWright could not start: " + ex.Message, "PixWright", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ApplyTheme(Services.Settings.Current.Theme);

        var mainWindow = new MainWindow(Services, StartupImportPaths);
        MainWindow = mainWindow;
        Services.AttachWindow(mainWindow);
        mainWindow.Show();
    }

    public void ApplyTheme(ThemeMode theme)
    {
        string source = theme == ThemeMode.Dark ? "Themes/Dark.xaml" : "Themes/Light.xaml";
        var dictionary = new ResourceDictionary { Source = new Uri(source, UriKind.Relative) };
        if (Resources.MergedDictionaries.Count > 0)
        {
            Resources.MergedDictionaries[0] = dictionary;
        }
        else
        {
            Resources.MergedDictionaries.Add(dictionary);
        }

        foreach (Window window in Windows)
        {
            ApplyTitleBarTheme(window, theme == ThemeMode.Dark);
        }
    }

    private void OnAnyWindowLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is Window window && Services != null)
        {
            ApplyTitleBarTheme(window, Services.Settings.Current.Theme == ThemeMode.Dark);
        }
    }

    public static void ApplyTitleBarTheme(Window window, bool dark)
    {
        try
        {
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero)
            {
                return;
            }

            int value = dark ? 1 : 0;
            if (DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref value, sizeof(int)) != 0)
            {
                DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref value, sizeof(int));
            }
        }
        catch (Exception)
        {
            // Older Windows builds may not support a dark title bar; the app theme still applies.
        }
    }

    private static IReadOnlyList<string> ParseImportArguments(string[] args)
    {
        var imports = new List<string>();
        bool collecting = false;
        foreach (string arg in args)
        {
            if (arg.Equals("--import", StringComparison.OrdinalIgnoreCase) || arg.Equals("-i", StringComparison.OrdinalIgnoreCase))
            {
                collecting = true;
                continue;
            }

            if (arg.StartsWith("--", StringComparison.Ordinal))
            {
                collecting = false;
                continue;
            }

            if (collecting || File.Exists(arg) || Directory.Exists(arg))
            {
                imports.Add(arg);
            }
        }

        return imports;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogService.Error("Unhandled UI exception", e.Exception);
        e.Handled = true;

        try
        {
            MessageBox.Show(
                "Something unexpected happened, but PixWright is still running. Your original files were not modified.\n\n" + e.Exception.Message,
                "PixWright",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
        catch
        {
            // Never let an error dialog crash the application.
        }
    }
}
