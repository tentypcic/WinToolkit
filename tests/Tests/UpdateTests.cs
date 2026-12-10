using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class UpdateTests
{
    private static string Release(byte[] bytes,string? digest = null,bool prerelease = false) => JsonSerializer.Serialize(new
    {
        draft = false,prerelease,tag_name = "v0.7.1",body = "Release notes",
        assets = new[]{new { id = 42,name = "WinToolkit-0.7.1-win-x64.zip",size = bytes.Length,
            digest = digest ?? "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() }}
    });
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancel) => Task.FromResult(respond(request));
    }

    [Fact]
    public void ReleaseParsingRequiresStableVersionDigestAndComparesNormalizedVersions()
    {
        var release = GitHubUpdates.ParseRelease(Release([1,2,3]));
        Assert.True(release.IsNewerThan(new Version(0,7,0)));
        Assert.False(release.IsNewerThan(new Version(0,7,1)));
        Assert.False(release.IsNewerThan(new Version(0,8,0,0)));
        Assert.Throws<InvalidDataException>(() => GitHubUpdates.ParseRelease(Release([1],digest: "md5:bad")));
        Assert.Throws<InvalidDataException>(() => GitHubUpdates.ParseRelease(Release([1],prerelease: true)));
    }

    [Fact]
    public async Task PrivateReleaseAndDownloadVerifyBytesAndDoNotForwardTokenToAssetHost()
    {
        byte[] zip = Encoding.UTF8.GetBytes("example release payload");
        int assetCalls = 0;
        using var client = new HttpClient(new Handler(request =>
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/latest"))
            {
                Assert.Equal("session-token",request.Headers.Authorization?.Parameter);
                return new(HttpStatusCode.OK) { Content = new StringContent(Release(zip)) };
            }
            if (request.RequestUri.Host == "api.github.com")
            {
                assetCalls++;
                Assert.Equal("session-token",request.Headers.Authorization?.Parameter);
                var redirect = new HttpResponseMessage(HttpStatusCode.Found);
                redirect.Headers.Location = new Uri("https://release-assets.githubusercontent.com/example.zip");
                return redirect;
            }
            Assert.Null(request.Headers.Authorization);
            return new(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) };
        }));
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var service = new GitHubUpdates(client);
            var release = await service.CheckAsync("session-token",default);
            string target = Path.Combine(dir.FullName,"release.zip");
            await service.DownloadAsync(release,"session-token",target,null,default);
            Assert.Equal(zip,await File.ReadAllBytesAsync(target));
            Assert.Equal(1,assetCalls);
            Assert.Empty(dir.EnumerateFiles("*.partial"));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task CorruptOrCancelledDownloadsPreserveAnExistingPackage()
    {
        byte[] expected = [1,2,3];
        using var client = new HttpClient(new Handler(_ => new(HttpStatusCode.OK) { Content = new ByteArrayContent([3,2,1]) }));
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            string target = Path.Combine(dir.FullName,"release.zip");
            await File.WriteAllTextAsync(target,"previous");
            var service = new GitHubUpdates(client);
            var release = GitHubUpdates.ParseRelease(Release(expected));
            await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadAsync(release,"",target,null,default));
            Assert.Equal("previous",await File.ReadAllTextAsync(target));
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.DownloadAsync(release,"",target,null,new CancellationToken(true)));
            Assert.Equal("previous",await File.ReadAllTextAsync(target));
            Assert.Empty(dir.EnumerateFiles("*.partial"));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    public async Task ChangedStagedExecutableCannotReplaceTheOriginal()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var staging = root.CreateSubdirectory(".WinToolkit-update-test");
            string destination = Path.Combine(root.FullName,"WinToolkit.exe");
            string candidate = Path.Combine(staging.FullName,"WinToolkit.exe");
            string backup = destination + ".previous.exe";
            string planPath = Path.Combine(staging.FullName,"update.json");
            await File.WriteAllTextAsync(destination,"original");
            await File.WriteAllTextAsync(candidate,"changed");
            var plan = new PortableUpdatePlan(int.MaxValue,0,destination,candidate,backup,new string('0',64),"0.7.0.0");
            await File.WriteAllTextAsync(planPath,JsonSerializer.Serialize(plan));
            await Assert.ThrowsAsync<InvalidDataException>(() => PortableUpdates.ApplyAsync(planPath));
            Assert.Equal("original",await File.ReadAllTextAsync(destination));
            Assert.False(File.Exists(backup));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public async Task UnexpectedRedirectCannotReceiveTheTokenOrPackageRequest()
    {
        int calls = 0;
        using var client = new HttpClient(new Handler(_ =>
        {
            calls++;
            var response = new HttpResponseMessage(HttpStatusCode.Found);
            response.Headers.Location = new Uri("https://example.com/update.zip");
            return response;
        }));
        await Assert.ThrowsAsync<InvalidDataException>(() => new GitHubUpdates(client).DownloadAsync(
            GitHubUpdates.ParseRelease(Release([1])),"secret",Path.Combine(Path.GetTempPath(),Guid.NewGuid() + ".zip"),null,default));
        Assert.Equal(1,calls);
    }
}
