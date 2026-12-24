using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using Microsoft.Win32;

namespace Cleaner;

internal static class Dialogs
{
    internal static (StackPanel Actions, StackPanel Body) Layout(Window window, Window? owner, string title, int width, int height)
    {
        if (owner?.IsLoaded == true) window.Owner = owner;
        window.Title = title;
        window.Style = (Style)Application.Current.FindResource("Surface");
        window.Width = Math.Min(width, SystemParameters.WorkArea.Width - 20);
        window.Height = Math.Min(height, SystemParameters.WorkArea.Height - 20);
        window.MinWidth = 440;
        window.MinHeight = 290;
        window.WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        window.ShowInTaskbar = owner == null;
        window.SourceInitialized += (_, _) => App.ThemeTitle(window);
        var root = new DockPanel { Margin = new Thickness(24, 18, 24, 20) };
        window.Content = root;
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        var heading = new TextBlock { Text = title, FontSize = 21, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) };
        DockPanel.SetDock(heading, Dock.Top);
        root.Children.Add(heading);
        var body = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        return (actions, body);
    }

    internal static Button Action(string label, bool primary = false)
    {
        var button = new Button { Content = label, MinWidth = 94, Height = 35, Margin = new Thickness(10, 16, 0, 0) };
        if (primary)
        {
            button.SetResourceReference(Control.ForegroundProperty, "OnAccent");
            button.SetResourceReference(Control.BackgroundProperty, "Accent");
            button.SetResourceReference(Control.BorderBrushProperty, "Accent");
        }
        return button;
    }

    internal static TextBlock Text(string text, string ink = "Ink")
    {
        var label = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 23 };
        label.SetResourceReference(TextBlock.ForegroundProperty, ink);
        return label;
    }

    internal static Border Card(UIElement child) => new()
    {
        Style = (Style)Application.Current.FindResource("PanelCard"), Child = child, Margin = new Thickness(0, 0, 0, 9)
    };

    internal static bool Confirm(Window owner, string title, string detail)
    {
        var dialog = new Window();
        var (actions, body) = Layout(dialog, owner, title, 660, detail.Length > 340 ? 610 : 420);
        body.Children.Add(Card(Text(detail)));
        var ok = Action("确认执行", true);
        ok.Click += (_, _) => dialog.DialogResult = true;
        var cancel = Action("取消");
        cancel.IsCancel = true;
        actions.Children.Add(ok);
        actions.Children.Add(cancel);
        dialog.ContentRendered += (_, _) => cancel.Focus();
        return dialog.ShowDialog() == true;
    }

    internal static void Error(Window owner, string title, Exception ex, List<string> lines)
    {
        var dialog = new Window();
        var (actions, body) = Layout(dialog, owner, title, 740, 530);
        string log = ex.Message + "\n\n本次完整日志\n" + string.Join("\n", lines);
        body.Children.Add(Text("可导出日志以查看错误详情。", "ERROR"));
        body.Children.Add(new TextBox { IsReadOnly = true, Text = log, TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0), AcceptsReturn = true });
        var export = Action("导出日志", true);
        export.Click += (_, _) =>
        {
            var save = new SaveFileDialog { DefaultExt = ".log", FileName = $"cleaner-log-{DateTime.Now:yyyyMMdd-HHmmss}.log",
                Filter = "日志文件|*.log|文本文件|*.txt" };
            if (save.ShowDialog(dialog) != true) return;
            try { File.WriteAllText(save.FileName, log); MessageBox.Show(dialog, "已保存到 " + save.FileName, "已导出"); }
            catch (Exception error) { MessageBox.Show(dialog, error.Message, "导出失败"); }
        };
        actions.Children.Add(export);
        var close = Action("关闭");
        close.IsCancel = true;
        actions.Children.Add(close);
        dialog.ShowDialog();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Bounds { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Bounds Screen, Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(nint hwnd, out Bounds bounds);
    [DllImport("user32.dll")] private static extern nint MonitorFromWindow(nint hwnd, int flags);
    [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(nint monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);

    internal static Window Guide(Window owner, nint hwnd, string[] steps)
    {
        var dialog = new Window { Topmost = true };
        var (_, body) = Layout(dialog, owner, "Dism++ 操作引导", 440, 525);
        for (int i = 0; i < steps.Length; i++)
            body.Children.Add(Card(Text($"{i+1}.  {steps[i]}")));
        body.Children.Add(Text("关闭 Dism++ 后引导窗会自动关闭。手动关闭引导窗后，本次会话不再显示引导，Dism++ 将保持运行。", "WARN"));
        dialog.ContentRendered += (_, _) =>
        {
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            nint self = new WindowInteropHelper(dialog).Handle;
            if (!GetWindowRect(hwnd, out var app) || !GetWindowRect(self, out var guide)
                || !GetMonitorInfoW(MonitorFromWindow(hwnd, 2), ref info)) return;
            int width = guide.Right - guide.Left, height = guide.Bottom - guide.Top;
            var work = info.Work;
            int x = app.Right + 10 + width <= work.Right ? app.Right + 10 : app.Left - width - 10;
            SetWindowPos(self, 0, Math.Max(work.Left, Math.Min(x, work.Right - width)),
                Math.Max(work.Top, Math.Min(app.Top, work.Bottom - height)), 0, 0, 0x15);
        };
        return dialog;
    }
}

internal sealed class SettingsWindow : Window
{
    private readonly Dictionary<string, TextBox> entries = new();
    internal Dictionary<string, string> Paths => entries.ToDictionary(pair => pair.Key, pair => pair.Value.Text);
    internal string Theme { get; private set; } = App.Dark ? "dark" : "light";

    internal SettingsWindow(Window owner, Dictionary<string, string> paths, Func<Task<Dictionary<string,string>>> detect)
    {
        var (actions, body) = Dialogs.Layout(this, owner, "设置", 760, 580);
        var themes = new StackPanel { Orientation = Orientation.Horizontal };
        themes.Children.Add(Dialogs.Text("外观"));
        foreach (var (key, label) in new[] { ("dark", "深色"), ("light", "浅色") })
        {
            var option = new RadioButton { Content = label, IsChecked = Theme == key, Margin = new Thickness(30,0,0,0) };
            option.Checked += (_, _) => Theme = key;
            themes.Children.Add(option);
        }
        body.Children.Add(Dialogs.Card(themes));
        var row = new DockPanel { Margin = new Thickness(0,4,0,12) };
        var redo = new Button { Content = "重新自动检测路径", ToolTip = "只回填检测结果，点击保存后生效" };
        DockPanel.SetDock(redo, Dock.Right);
        row.Children.Add(redo);
        row.Children.Add(new TextBlock { Text = "路径设置", Style = (Style)FindResource("Heading") });
        body.Children.Add(row);
        foreach (var (key, label) in new[] { ("wechat", "微信数据目录"), ("qq","QQ 数据目录"),
                                               ("dingtalk","钉钉数据目录"), ("dismpp","Dism++ 程序") })
        {
            var line = new DockPanel { Margin = new Thickness(0,0,0,12) };
            var name = Dialogs.Text(label);
            name.Width = 117;
            name.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(name);
            var field = new TextBox { Text = paths[key], VerticalContentAlignment = VerticalAlignment.Center };
            System.Windows.Automation.AutomationProperties.SetName(field, label);
            entries[key] = field;
            var browse = new Button { Content = "浏览", Margin = new Thickness(10,0,0,0), MinWidth = 65 };
            browse.Click += (_, _) =>
            {
                if (key == "dismpp")
                {
                    var file = new OpenFileDialog { Title = "选择 Dism++.exe", Filter = "Dism++|Dism++*.exe|可执行文件|*.exe" };
                    if (file.ShowDialog(this) == true) field.Text = file.FileName;
                }
                else
                {
                    var dir = new OpenFolderDialog { Title = label };
                    if (dir.ShowDialog(this) == true) field.Text = dir.FolderName;
                }
            };
            DockPanel.SetDock(browse, Dock.Right);
            line.Children.Add(browse);
            line.Children.Add(field);
            body.Children.Add(line);
        }
        var hint = Dialogs.Text("路径留空时自动查找。微信可选择 xwechat_files 或 WeChat Files 目录。\n点击「保存」才会将路径和外观写入当前用户的注册表。", "Muted");
        body.Children.Add(hint);
        var save = Dialogs.Action("保存", true);
        save.Click += (_, _) => DialogResult = true;
        var cancel = Dialogs.Action("取消");
        cancel.IsCancel = true;
        var about = Dialogs.Action("关于与许可");
        about.Click += (_, _) => Legal.Show(this);
        actions.Children.Add(about);
        actions.Children.Add(save);
        actions.Children.Add(cancel);
        redo.Click += async (_, _) =>
        {
            redo.IsEnabled = save.IsEnabled = false;
            try
            {
                int found = 0;
                foreach (var (key, value) in await detect())
                    if (value.Length > 0) { entries[key].Text = value; ++found; }
                hint.Text = $"已刷新 {found} 项，点击「保存」后生效。";
            }
            catch (Exception error) { hint.Text = error.Message; }
            finally { redo.IsEnabled = save.IsEnabled = true; }
        };
    }
}
