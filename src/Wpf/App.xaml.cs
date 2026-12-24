using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Cleaner;

public partial class App : Application
{
    internal static bool Dark { get; private set; }
    internal static bool Verify { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Verify = e.Args.Contains("--self-test");
        // The terms window can be the first and only window before elevation.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        string? theme = null;
        try { theme = Registry.GetValue(@"HKEY_CURRENT_USER\Software\PCCleaner", "theme", "dark") as string; }
        catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException
                                      or System.IO.IOException) { Debug.WriteLine(error); }
        Apply(theme != "light");
        if (!Verify && !Legal.ConfirmTerms())
        {
            Shutdown();
            return;
        }
        var admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        if (!Verify && !admin && !e.Args.Contains("--no-elevate") && !e.Args.Contains("--elevated"))
        {
            try
            {
                Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--elevated")
                    { UseShellExecute = true, Verb = "runas" });
                Shutdown();
                return;
            }
            catch (Win32Exception)
            {
                MessageBox.Show("未获取管理员权限，部分系统清理功能可能无法使用。", "电脑清理工具",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        var window = new MainWindow();
        MainWindow = window;
        if (Verify)
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            _ = window.CheckAsync();
        }
        else
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }
    }

    internal static void Apply(bool dark)
    {
        Dark = dark;
        var mode = dark ? "Dark" : "Light";
        var theme = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.{mode}.xaml")
        };
        var dictionaries = Current.Resources.MergedDictionaries;
        if (dictionaries.Count == 0) dictionaries.Add(theme);
        else dictionaries[0] = theme;
        void Set(string key, string light, string night)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(dark ? night : light));
            brush.Freeze();
            Current.Resources[key] = brush;
        }
        Set("Page", "#F3F5F8", "#202124");
        Set("Card", "#FFFFFF", "#2B2D30");
        Set("Line", "#DEE3E9", "#3B3E41");
        Set("Ink", "#191B1E", "#F9FAFB");
        Set("Muted", "#565E68", "#BFC3CA");
        Set("Hover", "#EFF7FF", "#283846");
        Set("Accent", "#0067C0", "#76CEFF");
        Set("OnAccent", "#FFFFFF", "#122132");
        Set("OK", "#117147", "#77DBAA");
        Set("WARN", "#935209", "#F8C978");
        Set("ERROR", "#B32236", "#FFA1AF");
        foreach (Window window in Current.Windows) ThemeTitle(window);
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int value, int bytes);
    internal static void ThemeTitle(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        int flag = Dark ? 1 : 0;
        if (hwnd != 0) DwmSetWindowAttribute(hwnd, 20, ref flag, sizeof(int));
    }
}
