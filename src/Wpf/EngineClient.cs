using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace Cleaner;

internal record CleanerTask(string Key, string Name, string Desc, string Icon, bool Enabled, string Reason);

internal sealed class EngineClient : IDisposable
{
    private readonly Process process = new();
    private readonly StringBuilder errors = new();
    private readonly SemaphoreSlim gate = new(1);
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    internal event Action<string, string>? Log;

    internal void Start()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "engine", "engine.exe");
        if (!File.Exists(file))
            throw new FileNotFoundException("缺少内置清理引擎", file);
        var utf8 = new UTF8Encoding(false);
        process.StartInfo = new ProcessStartInfo(file)
        {
            WorkingDirectory = Path.GetDirectoryName(file)!,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardInputEncoding = utf8, StandardOutputEncoding = utf8, StandardErrorEncoding = utf8
        };
        process.ErrorDataReceived += (_, e) => { lock (errors) if (errors.Length < 8192) errors.AppendLine(e.Data); };
        process.Start();
        process.BeginErrorReadLine();
    }

    internal async Task<JsonElement> Send(object request)
    {
        await gate.WaitAsync();
        try
        {
            await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(request, Options));
            while (await process.StandardOutput.ReadLineAsync() is { } line)
            {
                var response = JsonSerializer.Deserialize<JsonElement>(line);
                if (response.TryGetProperty("log", out var entry))
                    Log?.Invoke(entry.GetString()!, response.GetProperty("level").GetString()!);
                else if (response.TryGetProperty("error", out var error))
                    throw new InvalidOperationException(error.GetString());
                else return response.GetProperty("data");
            }
            lock (errors) throw new IOException("清理引擎已退出。\n" + errors);
        }
        finally { gate.Release(); }
    }

    public void Dispose()
    {
        try { process.StandardInput.Close(); }
        catch (InvalidOperationException) { }
        process.Dispose();
    }
}
