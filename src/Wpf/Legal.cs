using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Cleaner;

internal static class Legal
{
    private static readonly string[] Files =
    [
        "LICENSE", "THIRD-PARTY-NOTICES.md",
        "licenses/dotnet/LICENSE.txt", "licenses/dotnet/THIRD-PARTY-NOTICES.txt",
        "licenses/wpf/LICENSE.txt", "licenses/wpf/THIRD-PARTY-NOTICES.txt",
        "licenses/python/LICENSE.txt", "licenses/python/libffi.txt",
        "licenses/python/liblzma.txt", "licenses/python/libmpdec.txt",
        "licenses/python/zlib.txt", "licenses/openssl/LICENSE.txt",
        "licenses/pyinstaller/COPYING.txt"
    ];
    private static readonly Dictionary<string, string> Resources = typeof(Legal).Assembly
        .GetManifestResourceNames().Where(n => n.StartsWith("Legal/", StringComparison.Ordinal))
        .ToDictionary(n => n[6..].Replace('\\', '/'));

    private static string Read(string file)
    {
        using var reader = new StreamReader(typeof(Legal).Assembly.GetManifestResourceStream(Resources[file])!);
        return reader.ReadToEnd();
    }

    internal static string Export() => string.Join("\r\n\r\n", Files.Select(f => $"===== {f} =====\r\n{Read(f)}"));

    internal static void Verify(Window owner)
    {
        if (!Resources.Keys.ToHashSet().SetEquals(Files) || Files.Any(f => Read(f).Length < 500)
            || !Export().Contains("Python Software Foundation"))
            throw new InvalidDataException("内嵌许可文件缺失或不完整。");
        var dialog = Create(owner, out var picker, out var viewer);
        for (int i = 0; i < Files.Length; i++)
        {
            picker.SelectedIndex = i;
            if (viewer.Text.ReplaceLineEndings() != Read(Files[i]).ReplaceLineEndings())
                throw new InvalidDataException(Files[i]);
        }
        dialog.Close();
    }

    internal static void Show(Window owner)
        => Create(owner, out _, out _).ShowDialog();

    private static Window Create(Window owner, out ComboBox pickerControl, out TextBox viewer)
    {
        var dialog = new Window();
        var version = typeof(Legal).Assembly.GetName().Version!.ToString(3);
        var (actions, body) = Dialogs.Layout(dialog, owner, $"电脑清理工具  v{version} · 关于与许可", 790, 640);
        var scroll = (ScrollViewer)body.Parent;
        var panel = new DockPanel();
        scroll.Content = panel;
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var home = Dialogs.Text("https://github.com/Wujilun06/pc-cleanup-tool", "Muted");
        var select = new ComboBox { Margin = new Thickness(0, 12, 0, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
        select.Items.Add("项目许可 · MIT");
        select.Items.Add("第三方组件声明");
        foreach (var file in Files.Skip(2)) select.Items.Add(file[9..]);
        var text = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12),
            IsUndoEnabled = false, FontSize = 14 };
        select.SelectionChanged += (_, _) =>
        {
            if (select.SelectedIndex < 0) return;
            text.Text = Read(Files[select.SelectedIndex]);
            text.ScrollToHome();
        };
        DockPanel.SetDock(home, Dock.Top);
        DockPanel.SetDock(select, Dock.Top);
        panel.Children.Add(home);
        panel.Children.Add(select);
        panel.Children.Add(text);
        select.SelectedIndex = 1;
        var save = Dialogs.Action("导出全部", true);
        save.Click += (_, _) =>
        {
            var picker = new SaveFileDialog { FileName = $"PC-Cleaner-{version}-licenses.txt",
                Filter = "文本文件|*.txt", DefaultExt = ".txt" };
            if (picker.ShowDialog(dialog) != true) return;
            try { File.WriteAllText(picker.FileName, Export(), new UTF8Encoding(true)); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { MessageBox.Show(dialog, ex.Message, "导出失败"); }
        };
        actions.Children.Add(save);
        actions.Children.Add(new Button { Content = "关闭", IsCancel = true, MinWidth = 94,
            Height = 35, Margin = new Thickness(10, 16, 0, 0) });
        pickerControl = select;
        viewer = text;
        return dialog;
    }
}
