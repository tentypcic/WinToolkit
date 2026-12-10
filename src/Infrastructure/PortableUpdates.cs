using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public static class PortableUpdates
{
    public const string HelperName = "WinToolkit.UpdateHelper.exe";

    public static async Task<string> PrepareAsync(string zipPath,AppUpdate update,string executable,CancellationToken token)
    {
        await GitHubUpdates.VerifyAsync(zipPath,update,token);
        var directory = Path.GetDirectoryName(Path.GetFullPath(executable))!;
        var staging = Directory.CreateDirectory(Path.Combine(directory,".WinToolkit-update-" + Guid.NewGuid().ToString("N")));
        try
        {
            using var zip = ZipFile.OpenRead(zipPath);
            if (zip.Entries.Count != 1 || zip.Entries[0].FullName != "WinToolkit.exe" || zip.Entries[0].Length is <= 0 or > GitHubUpdates.MaxPackageSize)
                throw new InvalidDataException("The update ZIP must contain only WinToolkit.exe.");
            string candidate = Path.Combine(staging.FullName,"WinToolkit.exe");
            using (var input = zip.Entries[0].Open())
            using (var output = new FileStream(candidate,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                await input.CopyToAsync(output,token);
            if (!Version.TryParse(FileVersionInfo.GetVersionInfo(candidate).FileVersion,out var version) || AppUpdate.Normalize(version) != update.Version)
                throw new InvalidDataException("Executable version does not match the release.");
            using var file = File.OpenRead(candidate);
            string hash = Convert.ToHexString(await SHA256.HashDataAsync(file,token));
            using var parent = Process.GetCurrentProcess();
            var plan = new PortableUpdatePlan(parent.Id,parent.StartTime.ToUniversalTime().Ticks,Path.GetFullPath(executable),candidate,
                executable + ".previous-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N") + ".exe",hash,update.Version.ToString());
            File.Copy(executable,Path.Combine(staging.FullName,HelperName));
            string path = Path.Combine(staging.FullName,"update.json");
            await File.WriteAllTextAsync(path,JsonSerializer.Serialize(plan),token);
            token.ThrowIfCancellationRequested();
            return path;
        }
        catch { staging.Delete(true); throw; }
    }

    public static void StartHelper(string planFile)
    {
        var start = new ProcessStartInfo(Path.Combine(Path.GetDirectoryName(planFile)!,HelperName)) { UseShellExecute = false };
        start.ArgumentList.Add("--apply-update");
        start.ArgumentList.Add(planFile);
        using var process = Process.Start(start) ?? throw new IOException("Update helper did not start.");
    }

    public static async Task ApplyAsync(string planFile)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(planFile))!;
        var plan = JsonSerializer.Deserialize<PortableUpdatePlan>(await File.ReadAllTextAsync(planFile))
            ?? throw new InvalidDataException("Invalid update plan.");
        string candidate = Path.GetFullPath(plan.Candidate), destination = Path.GetFullPath(plan.Destination), backup = Path.GetFullPath(plan.Backup);
        if (Path.GetDirectoryName(candidate) != folder || Path.GetFileName(candidate) != "WinToolkit.exe" ||
            Path.GetDirectoryName(folder) != Path.GetDirectoryName(destination) || Path.GetDirectoryName(backup) != Path.GetDirectoryName(destination) ||
            string.Equals(destination,backup,StringComparison.OrdinalIgnoreCase) || !File.Exists(destination) || File.Exists(backup))
            throw new InvalidDataException("Invalid portable update paths.");
        await WaitForParent(plan);
        using (var input = File.OpenRead(candidate))
        {
            string digest = Convert.ToHexString(await SHA256.HashDataAsync(input));
            if (!digest.Equals(plan.ExpectedSha256,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Staged executable changed.");
        }
        if (FileVersionInfo.GetVersionInfo(candidate).FileVersion is not { } text || !Version.TryParse(text,out var version) ||
            AppUpdate.Normalize(version) != Version.Parse(plan.Version)) throw new InvalidDataException("Staged version changed.");
        // Both files live on the same volume. Preserve the running version before moving the candidate into place.
        File.Move(destination,backup);
        bool installed = false;
        try
        {
            File.Move(candidate,destination);
            installed = true;
            using var process = Process.Start(new ProcessStartInfo(destination) { UseShellExecute = false,WorkingDirectory = Path.GetDirectoryName(destination)! })
                ?? throw new IOException("Updated application did not start.");
            await Task.Delay(5000);
            if (process.HasExited && process.ExitCode != 0) throw new IOException($"Updated application exited with {process.ExitCode}.");
            await WriteResult(folder,process.Id,backup);
        }
        catch
        {
            if (installed && File.Exists(destination)) File.Move(destination,Path.Combine(folder,"failed.exe"));
            File.Move(backup,destination);
            using var restored = Process.Start(new ProcessStartInfo(destination) { UseShellExecute = false,WorkingDirectory = Path.GetDirectoryName(destination)! });
            throw;
        }
    }

    private static async Task WriteResult(string folder,int processId,string backup)
    {
        try { await File.WriteAllTextAsync(Path.Combine(folder,"result.json"),JsonSerializer.Serialize(new { success = true, processId, backup })); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static async Task WaitForParent(PortableUpdatePlan plan)
    {
        Process parent;
        try { parent = Process.GetProcessById(plan.ParentPid); }
        catch (ArgumentException) { return; }
        using (parent)
        {
            try
            {
                if (parent.HasExited || parent.StartTime.ToUniversalTime().Ticks != plan.ParentStartedUtcTicks) return;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                await parent.WaitForExitAsync(timeout.Token);
            }
            catch (InvalidOperationException) when (parent.HasExited) { }
            catch (System.ComponentModel.Win32Exception) when (parent.HasExited) { }
        }
    }
}
