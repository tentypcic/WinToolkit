using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using WinToolkit.Application;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed class WindowsRunner(int outputLimit = 128 * 1024, bool utf8 = false) : IRunner
{
    [DllImport("kernel32")]
    private static extern uint GetOEMCP();

    public async Task<RunResult> RunAsync(Operation operation, CancellationToken token)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var encoding = utf8 ? Encoding.UTF8 : Encoding.GetEncoding((int)GetOEMCP());
        var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, operation.Executable))
        {
            WorkingDirectory = Environment.SystemDirectory,
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = encoding, StandardErrorEncoding = encoding
        };
        foreach (var arg in operation.Arguments) start.ArgumentList.Add(arg);
        var started = DateTimeOffset.UtcNow;
        var watch = Stopwatch.StartNew();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        limit.CancelAfter(TimeSpan.FromMinutes(2));
        using var process = Process.Start(start) ?? throw new IOException("Process.Start");
        var output = ReadAsync(process.StandardOutput);
        var error = ReadAsync(process.StandardError);
        try
        {
            await process.WaitForExitAsync(limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) when (process.HasExited) { }
            await Task.WhenAll(output, error).ConfigureAwait(false);
            if (!token.IsCancellationRequested) throw new TimeoutException();
            throw;
        }
        return new(operation.Id, started, watch.Elapsed, process.ExitCode,
            await output.ConfigureAwait(false), await error.ConfigureAwait(false));
    }

    private async Task<string> ReadAsync(StreamReader stream)
    {
        int cap = outputLimit;
        var text = new StringBuilder();
        var buffer = new char[4096];
        int count;
        bool truncated = false;
        while ((count = await stream.ReadAsync(buffer).ConfigureAwait(false)) > 0)
        {
            var take = Math.Min(cap - text.Length, count);
            text.Append(buffer, 0, take);
            truncated |= take != count;
        }
        return truncated ? text.AppendLine().Append("[…]").ToString() : text.ToString();
    }
}
