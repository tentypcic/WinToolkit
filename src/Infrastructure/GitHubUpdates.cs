using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

public sealed class GitHubUpdates(HttpClient http)
{
    public const long MaxPackageSize = 256 * 1024 * 1024;
    private const string Api = "https://api.github.com/repos/tentypcic/WinToolkit/";

    public static HttpClient CreateClient() => new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromMinutes(5) };

    public static AppUpdate ParseRelease(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (root.GetProperty("draft").GetBoolean() || root.GetProperty("prerelease").GetBoolean())
            throw new InvalidDataException("A stable published release is required.");
        string tag = root.GetProperty("tag_name").GetString() ?? "";
        if (!tag.StartsWith('v') || !Version.TryParse(tag[1..],out var version) || version.Build < 0 || version.Revision >= 0)
            throw new InvalidDataException("Invalid release version.");
        var name = $"WinToolkit-{version.ToString(3)}-win-x64.zip";
        var assets = root.GetProperty("assets").EnumerateArray().Where(a => a.GetProperty("name").GetString() == name).ToArray();
        if (assets.Length != 1) throw new InvalidDataException("The win-x64 ZIP asset is unavailable.");
        var asset = assets[0];
        string digest = asset.TryGetProperty("digest",out var hash) ? hash.GetString() ?? "" : "";
        if (!digest.StartsWith("sha256:",StringComparison.Ordinal) || digest.Length != 71 || !digest[7..].All(Uri.IsHexDigit))
            throw new InvalidDataException("The release must include GitHub's SHA-256 asset digest.");
        long size = asset.GetProperty("size").GetInt64(), id = asset.GetProperty("id").GetInt64();
        if (id <= 0 || size <= 0 || size > MaxPackageSize) throw new InvalidDataException("Invalid release asset size or ID.");
        return new(AppUpdate.Normalize(version),id,name,size,digest[7..],root.TryGetProperty("body",out var body) ? body.GetString() ?? "" : "");
    }

    public async Task<AppUpdate> CheckAsync(string token,CancellationToken cancel)
    {
        using var request = Request(new Uri(Api + "releases/latest"),token,false);
        using var response = await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel);
        EnsureSuccess(response);
        using var source = await response.Content.ReadAsStreamAsync(cancel);
        using var buffer = new MemoryStream();
        await CopyLimited(source,buffer,1024 * 1024,null,cancel);
        return ParseRelease(System.Text.Encoding.UTF8.GetString(buffer.ToArray()));
    }

    public async Task DownloadAsync(AppUpdate update,string token,string destination,IProgress<double>? progress,CancellationToken cancel)
    {
        Uri url = new(Api + $"releases/assets/{update.AssetId}");
        HttpResponseMessage? response = null;
        try
        {
            for (int redirects = 0; redirects < 5; redirects++)
            {
                using var request = Request(url,url.Host == "api.github.com" ? token : "",true);
                response = await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel);
                if ((int)response.StatusCode is not (301 or 302 or 303 or 307 or 308)) break;
                var location = response.Headers.Location ?? throw new InvalidDataException("Missing release redirect.");
                url = location.IsAbsoluteUri ? location : new Uri(url,location);
                if (url.Scheme != "https" || !string.IsNullOrEmpty(url.UserInfo) || !url.IsDefaultPort ||
                    !(url.Host == "api.github.com" || url.Host == "release-assets.githubusercontent.com" ||
                      url.Host.EndsWith(".blob.core.windows.net",StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidDataException("Unexpected release download host.");
                response.Dispose();
                response = null;
            }
            if (response == null) throw new IOException("Too many download redirects.");
            EnsureSuccess(response);
            string temp = destination + "." + Guid.NewGuid().ToString("N") + ".partial";
            try
            {
                using (var input = await response.Content.ReadAsStreamAsync(cancel))
                using (var output = new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    await CopyLimited(input,output,update.Size,progress,cancel);
                await VerifyAsync(temp,update,cancel);
                cancel.ThrowIfCancellationRequested();
                File.Move(temp,destination,true);
            }
            finally { File.Delete(temp); }
        }
        finally { response?.Dispose(); }
    }

    public static async Task VerifyAsync(string path,AppUpdate update,CancellationToken cancel)
    {
        using var file = File.OpenRead(path);
        if (file.Length != update.Size) throw new InvalidDataException("Package size does not match the release.");
        var digest = await SHA256.HashDataAsync(file,cancel);
        if (!Convert.ToHexString(digest).Equals(update.Sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Package SHA-256 does not match the release.");
    }

    private static HttpRequestMessage Request(Uri url,string token,bool binary)
    {
        var request = new HttpRequestMessage(HttpMethod.Get,url);
        request.Headers.UserAgent.ParseAdd("WinToolkit-Updater");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(binary ? "application/octet-stream" : "application/vnd.github+json"));
        request.Headers.Add("X-GitHub-Api-Version","2022-11-28");
        if (!string.IsNullOrWhiteSpace(token))
        {
            string value = token.Trim();
            if (!value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-'))
                throw new InvalidDataException("Invalid GitHub token format.");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",value);
        }
        return request;
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"GitHub HTTP {(int)response.StatusCode}.",null,response.StatusCode);
    }

    private static async Task CopyLimited(Stream input,Stream output,long limit,IProgress<double>? progress,CancellationToken cancel)
    {
        var bytes = new byte[81920];
        long total = 0;
        int read;
        while ((read = await input.ReadAsync(bytes,cancel)) > 0)
        {
            total += read;
            if (total > limit) throw new InvalidDataException("Response exceeds the expected size.");
            await output.WriteAsync(bytes.AsMemory(0,read),cancel);
            progress?.Report(total * 100d / limit);
        }
    }
}
