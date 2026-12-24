using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Cleaner;

public partial class MainWindow : Window
{
    private readonly EngineClient engine = new();
    private readonly List<string> lines = [];
    private bool busy, running, closed;
    private string defaultHelp = "";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, string> Icons = new()
    {
        ["temp"] = "\uE74D", ["wechat"] = "\uE8F2", ["qq"] = "\uE8BD",
        ["dingtalk"] = "\uE724", ["cleanmgr"] = "\uEDA2", ["dismpp"] = "\uE90F"
    };

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width - 20);
        Height = Math.Min(Height, SystemParameters.WorkArea.Height - 20);
        SourceInitialized += (_, _) => App.ThemeTitle(this);
        Body.SizeChanged += (_, _) => {
            Tiles.Columns = Body.ActualWidth < 795 ? 2 : 3;
            FitLog();
        };
        Tiles.SizeChanged += (_, _) => FitLog();
        engine.Log += Append;
        SetBusy("正在启动清理引擎…");
    }

    private void FitLog()
    {
        double taken = ContentGrid.RowDefinitions.Take(5).Sum(row => row.ActualHeight);
        LogCard.Height = Math.Max(118, Body.ActualHeight - taken - 9);
    }

    private void SetBusy(string? message = null)
    {
        busy = message != null;
        Tiles.IsEnabled = Settings.IsEnabled = RunAll.IsEnabled = Clear.IsEnabled = !busy;
        Status.Text = message ?? "●  就绪";
        Status.SetResourceReference(ForegroundProperty, busy ? "Muted" : "OK");
        Progress.Visibility = busy ? Visibility.Visible : Visibility.Hidden;
    }

    private async Task InitializeAsync()
    {
        await Task.Run(engine.Start);
        Display(await engine.Send(new { op = "init" }));
        SetBusy("正在检测数据目录…");
        Display(await engine.Send(new { op = "refresh" }));
        SetBusy();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (App.Verify) return;
        try { await InitializeAsync(); }
        catch (Exception ex)
        {
            if (!closed) Dialogs.Error(this, "清理引擎启动失败", ex, lines);
            if (!closed) Close();
        }
    }

    private void Display(JsonElement state)
    {
        VersionText.Text = "v" + state.GetProperty("version").GetString();
        bool admin = state.GetProperty("admin").GetBoolean();
        Admin.Text = admin ? "管理员权限已获取" : "未获管理员权限";
        AdminGlyph.Text = admin ? "\uE73E" : "\uE7BA";
        foreach (var label in new[] { Admin, AdminGlyph })
            label.SetResourceReference(ForegroundProperty, admin ? "OK" : "WARN");
        defaultHelp = state.GetProperty("help").GetString()!;
        Help.Text = defaultHelp;
        Tiles.Children.Clear();
        foreach (var task in state.GetProperty("tasks").Deserialize<CleanerTask[]>(Json)!)
            Tiles.Children.Add(Tile(task));
    }

    private FrameworkElement Tile(CleanerTask task)
    {
        var row = new DockPanel();
        var icon = new TextBlock { Text = Icons.GetValueOrDefault(task.Key, task.Icon),
            FontFamily = (FontFamily)FindResource("Symbols"), FontSize = 22, Width = 38,
            VerticalAlignment = VerticalAlignment.Center };
        icon.SetResourceReference(ForegroundProperty, "Accent");
        row.Children.Add(icon);
        var arrow = new TextBlock { Text = "\uE76C", FontFamily = icon.FontFamily, FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center, Visibility = task.Enabled ? Visibility.Visible : Visibility.Collapsed };
        arrow.SetResourceReference(ForegroundProperty, "Muted");
        DockPanel.SetDock(arrow, Dock.Right);
        row.Children.Add(arrow);
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = task.Name, FontSize = 15, FontWeight = FontWeights.SemiBold,
                                         TextWrapping = TextWrapping.Wrap });
        if (!task.Enabled)
        {
            var reason = new TextBlock { Text = task.Reason, TextWrapping = TextWrapping.NoWrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                FontSize = 12, Margin = new Thickness(0, 3, 0, 0) };
            reason.SetResourceReference(ForegroundProperty, "Muted");
            text.Children.Add(reason);
        }
        row.Children.Add(text);
        var button = new Button { Content = row, Style = (Style)FindResource("Tile"),
            MinHeight = 76, IsEnabled = task.Enabled, Cursor = Cursors.Hand };
        System.Windows.Automation.AutomationProperties.SetName(button, task.Name);
        button.Click += async (_, _) => await Run(task.Key, task.Name);
        var holder = new Border { Child = button, Margin = new Thickness(5), Background = Brushes.Transparent };
        void Explain()
        {
            Help.Text = task.Desc + (task.Enabled ? "" : "\n当前不可用：" + task.Reason);
            HelpScroll.ScrollToTop();
        }
        holder.MouseEnter += (_, _) => Explain();
        button.GotKeyboardFocus += (_, _) => Explain();
        return holder;
    }

    private void LeaveTiles(object sender, MouseEventArgs e)
    {
        Help.Text = defaultHelp;
        HelpScroll.ScrollToTop();
    }

    private async void RunAllClick(object sender, RoutedEventArgs e) => await Run("all", "一键清理全部");

    private async Task Run(string key, string name)
    {
        if (busy) return;
        SetBusy($"正在扫描：{name}");
        try
        {
            var proposal = await engine.Send(new { op = "prepare", key });
            if (closed) return;
            var token = proposal.GetProperty("token").GetString();
            bool confirm = Dialogs.Confirm(this, proposal.GetProperty("title").GetString()!,
                                           proposal.GetProperty("body").GetString()!);
            if (closed) return;
            running = confirm;
            SetBusy(confirm ? $"正在执行：{name} …" : "正在取消…");
            var result = await engine.Send(new { op = confirm ? "execute" : "cancel", token });
            if (result.TryGetProperty("hwnd", out var handle))
            {
                var guide = Dialogs.Guide(this, (nint)handle.GetInt64(),
                    result.GetProperty("steps").Deserialize<string[]>()!);
                guide.Show();
                try
                {
                    while (guide.IsVisible)
                    {
                        await Task.Delay(800);
                        if (guide.IsVisible && (await engine.Send(new { op = "poll" })).GetProperty("closed").GetBoolean())
                        {
                            guide.Close();
                            return;
                        }
                    }
                    await engine.Send(new { op = "dismiss" });
                }
                finally { if (guide.IsVisible) guide.Close(); }
            }
        }
        catch (Exception ex) { if (!closed) Dialogs.Error(this, name + "失败", ex, lines); }
        finally { running = false; SetBusy(); }
    }

    private async void OpenSettings(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        SetBusy("正在读取设置…");
        try
        {
            async Task<Dictionary<string,string>> ReadPaths() =>
                (await engine.Send(new { op = "paths" })).Deserialize<Dictionary<string,string>>()!;
            var paths = await ReadPaths();
            if (closed) return;
            var settings = new SettingsWindow(this, paths, ReadPaths);
            if (settings.ShowDialog() != true) return;
            SetBusy("正在保存并重新检测目录…");
            running = true;
            var state = await engine.Send(new { op = "save", paths = settings.Paths, theme = settings.Theme });
            App.Apply(state.GetProperty("theme").GetString() != "light");
            Display(state);
        }
        catch (Exception ex) { if (!closed) Dialogs.Error(this, "设置失败", ex, lines); }
        finally { running = false; SetBusy(); }
    }

    private bool scrolling;
    private void Append(string line, string level)
    {
        if (lines.Count == 5000) { lines.RemoveAt(0); Log.Items.RemoveAt(0); }
        lines.Add(line);
        var item = new TextBlock { Text = line, TextWrapping = TextWrapping.Wrap };
        item.SetResourceReference(ForegroundProperty, level == "INFO" ? "Ink" : level);
        Log.Items.Add(item);
        if (scrolling) return;
        scrolling = true;
        Dispatcher.InvokeAsync(() =>
        {
            scrolling = false;
            if (Log.Items.Count > 0) Log.ScrollIntoView(Log.Items[Log.Items.Count - 1]);
        }, DispatcherPriority.Background);
    }

    private void CopyLog(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.C || Keyboard.Modifiers != ModifierKeys.Control || Log.SelectedItems.Count == 0) return;
        try { Clipboard.SetText(string.Join(Environment.NewLine, Log.SelectedItems.Cast<TextBlock>().Select(t => t.Text))); }
        catch (System.Runtime.InteropServices.COMException) { System.Media.SystemSounds.Beep.Play(); }
        e.Handled = true;
    }

    private async void ClearLog(object sender, RoutedEventArgs e)
    {
        if (busy) return;
        SetBusy("正在清空日志…");
        try { await engine.Send(new { op = "clear" }); lines.Clear(); Log.Items.Clear(); }
        catch (Exception ex) { if (!closed) Dialogs.Error(this, "清空失败", ex, lines); }
        finally { SetBusy(); }
    }

    private void Quit(object sender, RoutedEventArgs e) => Close();

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (running)
        {
            e.Cancel = true;
            MessageBox.Show(this, "请等待当前操作结束，或先关闭 Dism++ 引导窗。", Title);
            return;
        }
        closed = true;
        engine.Dispose();
    }

    // Read-only deployment check, also run from an isolated folder by build.py.
    internal async Task CheckAsync()
    {
        int result = 1;
        try
        {
            await InitializeAsync();
            result = 2;
            if (Tiles.Children.Count < 6 || lines.Count < 3) return;
            var request = await engine.Send(new { op = "prepare", key = "temp" });
            await engine.Send(new { op = "cancel", token = request.GetProperty("token").GetString() });
            if (!lines.Last().Contains("用户取消")) return;
            result = 3;
            var paths = (await engine.Send(new { op = "paths" })).Deserialize<Dictionary<string,string>>()!;
            var settings = new SettingsWindow(this, paths, () => Task.FromResult(paths));
            Legal.Verify(settings);
            if (settings.Paths.Count != 4) return;
            settings.Close();
            foreach (bool dark in new[] { false, true })
            {
                App.Apply(dark);
                var panel = (FrameworkElement)Content;
                var compact = new Size(600, 440);
                panel.Measure(compact);
                panel.Arrange(new Rect(compact));
                panel.UpdateLayout();
                if (Tiles.Columns != 2 || RunAll.ActualHeight < 30) return;
                var size = new Size(960, 720);
                panel.Measure(size);
                panel.Arrange(new Rect(size));
                panel.UpdateLayout();
                FitLog();
                panel.UpdateLayout();
                var bitmap = new RenderTargetBitmap(960, 720, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(panel);
                if (Tiles.Columns != 3 || RunAll.ActualHeight < 30 || Log.ActualHeight < 60) return;
#if DEBUG
                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using var output = File.Create(dark ? "check-dark.png" : "check-light.png");
                encoder.Save(output);
#endif
            }
            result = 0;
        }
        catch (Exception error)
        {
            Debug.WriteLine(error);
#if DEBUG
            File.WriteAllText("check-error.log", error.ToString());
#endif
        }
        finally { Application.Current.Shutdown(result); }
    }
}
