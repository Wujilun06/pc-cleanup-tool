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
        "LICENSE", "THIRD-PARTY-NOTICES.md", "THIRD-PARTY-TERMS.md",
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

    private const string Key = @"HKEY_CURRENT_USER\Software\PCCleaner";
    private const string Entry = "third_party_terms_sha256";
    private const int TermsIndex = 2;

    private static string TermsDigest() => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(
            Encoding.UTF8.GetBytes(Read(Files[TermsIndex]).ReplaceLineEndings("\n"))));

    private static bool RegistryUnavailable(Exception ex) =>
        ex is UnauthorizedAccessException or System.Security.SecurityException or IOException;

    internal static bool ConfirmTerms() => CheckConsent(
        () => Registry.GetValue(Key, Entry, null) as string,
        () => Create(null, out _, out _).ShowDialog(),
        digest => Registry.SetValue(Key, Entry, digest, RegistryValueKind.String));

    private static bool CheckConsent(Func<string?> load, Func<bool?> prompt, Action<string> save)
    {
        string digest = TermsDigest();
        try { if (load() == digest) return true; }
        catch (Exception ex) when (RegistryUnavailable(ex)) { }

        if (prompt() != true) return false;
        try { save(digest); }
        catch (Exception ex) when (RegistryUnavailable(ex))
        {
            MessageBox.Show("未能保存同意记录，下次启动时会再次询问。", "电脑清理工具");
        }
        return true;
    }

    internal static void Verify(Window owner)
    {
        // Exercise consent transitions in memory, without accepting for the user.
        string? accepted = null;
        bool TryChoice(bool? choice) => CheckConsent(() => accepted, () => choice, value => accepted = value);
        if (TryChoice(false) || TryChoice(null) || accepted != null ||
            !TryChoice(true) || accepted != TermsDigest() || !TryChoice(false))
            throw new InvalidDataException("条款同意状态校验失败。");
        accepted = "previous revision";
        if (TryChoice(null)) throw new InvalidDataException("条款更新未触发重新确认。");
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
        var prompt = Create(null, out var choices, out var terms);
        var accept = (Button)prompt.FindName("AcceptTerms");
        if (choices.SelectedIndex != TermsIndex || !accept.IsEnabled || accept.IsDefault ||
            !terms.Text.Contains("第三方组件使用条款") || TermsDigest().Length != 64)
            throw new InvalidDataException("条款确认窗口状态错误。");
        choices.SelectedIndex = 0;
        if (accept.IsEnabled || prompt.DialogResult == true) throw new InvalidDataException();
        choices.SelectedIndex = TermsIndex;
        if (!accept.IsEnabled) throw new InvalidDataException();
        prompt.Close();
    }

    internal static void Show(Window owner)
        => Create(owner, out _, out _).ShowDialog();

    private static Window Create(Window? owner, out ComboBox pickerControl, out TextBox viewer)
    {
        var dialog = new Window();
        var version = typeof(Legal).Assembly.GetName().Version!.ToString(3);
        var title = owner == null ? "第三方组件使用条款" : "关于与许可";
        var (actions, body) = Dialogs.Layout(dialog, owner, $"电脑清理工具  v{version} · {title}", 790, 640);
        var scroll = (ScrollViewer)body.Parent;
        var panel = new DockPanel();
        scroll.Content = panel;
        scroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        var home = Dialogs.Text(owner == null
            ? "请先阅读第三方组件使用条款。你可以切换文档或导出全文，返回条款页后再选择是否同意。"
            : "https://github.com/Wujilun06/pc-cleanup-tool", "Muted");
        var select = new ComboBox { Margin = new Thickness(0, 12, 0, 12), HorizontalAlignment = HorizontalAlignment.Stretch };
        select.Items.Add("项目许可 · MIT");
        select.Items.Add("第三方组件声明");
        select.Items.Add("第三方组件使用条款 · 中文 / English");
        foreach (var file in Files.Skip(3)) select.Items.Add(file[9..]);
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
        select.SelectedIndex = owner == null ? TermsIndex : 1;
        var save = Dialogs.Action("导出全部", owner != null);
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
        if (owner == null)
        {
            var agree = Dialogs.Action("同意并继续", true);
            NameScope.SetNameScope(dialog, new NameScope());
            dialog.RegisterName("AcceptTerms", agree);
            select.SelectionChanged += (_, _) => agree.IsEnabled = select.SelectedIndex == TermsIndex;
            agree.Click += (_, _) => dialog.DialogResult = true;
            actions.Children.Add(agree);
        }
        actions.Children.Add(new Button { Content = owner == null ? "不同意并退出" : "关闭", IsCancel = true, MinWidth = 94,
            Height = 35, Margin = new Thickness(10, 16, 0, 0) });
        pickerControl = select;
        viewer = text;
        return dialog;
    }
}
