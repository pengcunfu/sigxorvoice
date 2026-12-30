using System.IO;
using SigxorVoice.Services;

namespace SigxorVoice.Tests;

public class UpdateServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SigxorVoiceUpdateTests_" + Guid.NewGuid().ToString("N"));

    public UpdateServiceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); }
        catch { /* 临时目录清理失败不影响测试结果 */ }
    }

    [Theory]
    [InlineData("0.2.0", "0.1.0", true)]
    [InlineData("0.1.10", "0.1.9", true)]
    [InlineData("v1.0.0", "0.9.9", true)]
    [InlineData("1.2", "1.1.9", true)]
    [InlineData("0.1.0", "0.1.0", false)]
    [InlineData("0.1", "0.1.0", false)]
    [InlineData("0.0.9", "0.1.0", false)]
    public void IsNewerVersion_ComparesSemver(string candidate, string current, bool expected)
    {
        Assert.Equal(expected, UpdateService.IsNewerVersion(candidate, current));
    }

    [Theory]
    [InlineData("abc", "0.1.0")]
    [InlineData("0.1.0", "")]
    [InlineData("0.1.0", "not-a-version")]
    [InlineData("1.2.3.4", "0.1.0")]
    [InlineData("1.0.0-beta", "0.1.0")]
    public void IsNewerVersion_RejectsInvalidVersions(string candidate, string current)
    {
        Assert.Throws<InvalidOperationException>(() => UpdateService.IsNewerVersion(candidate, current));
    }

    [Fact]
    public void ParseManifest_ReturnsInfo_WhenNewerVersionExists()
    {
        const string json = """
            {"version":"0.2.0","url":"https://example.com/SigxorVoice-0.2.0-win-x64.exe","sha256":"ABCDEF"}
            """;

        UpdateInfo? info = UpdateService.ParseManifest(json, "0.1.0");

        Assert.NotNull(info);
        Assert.Equal("0.2.0", info!.Version);
        Assert.Equal("https://example.com/SigxorVoice-0.2.0-win-x64.exe", info.DownloadUrl);
        Assert.Equal("ABCDEF", info.Sha256);
    }

    [Theory]
    [InlineData("0.1.0")]
    [InlineData("0.0.9")]
    public void ParseManifest_ReturnsNull_WhenNotNewer(string version)
    {
        string json = $$"""{"version":"{{version}}","url":"https://example.com/a.exe","sha256":""}""";

        Assert.Null(UpdateService.ParseManifest(json, "0.1.0"));
    }

    [Fact]
    public void ParseManifest_Throws_WhenVersionMissing()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest("""{"url":"https://example.com/a.exe"}""", "0.1.0"));

        Assert.Contains("缺少版本号", ex.Message);
    }

    [Fact]
    public void ParseManifest_Throws_WhenVersionUnparsable()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest("""{"version":"abc","url":"https://example.com/a.exe"}""", "0.1.0"));

        Assert.Contains("版本号无法比较", ex.Message);
    }

    [Fact]
    public void ParseManifest_Throws_WhenUrlMissing()
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest("""{"version":"0.2.0"}""", "0.1.0"));

        Assert.Contains("缺少下载地址", ex.Message);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("null")]
    public void ParseManifest_Throws_WhenJsonInvalid(string json)
    {
        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => UpdateService.ParseManifest(json, "0.1.0"));

        Assert.Contains("更新清单格式无效", ex.Message);
    }

    [Fact]
    public async Task ComputeSha256Async_ReturnsLowercaseKnownHash()
    {
        string file = Path.Combine(_root, "abc.txt");
        await File.WriteAllBytesAsync(file, "abc"u8.ToArray());

        string hash = await UpdateService.ComputeSha256Async(file);

        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", hash);
    }
}
