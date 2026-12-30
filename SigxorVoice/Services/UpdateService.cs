using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SigxorVoice.Services;

/// <summary>
/// 自研版本更新服务：读取 GitHub Releases 的 latest.json 清单 → 比较版本 → 下载新 exe（SHA256 校验）
/// → 交给内嵌更新器替换并重启。
/// 更新源走 github.com 的 /releases/latest/download/ 静态地址，不调用 api.github.com，
/// 避免未认证 API 的 60 次/小时限流。可用环境变量 SIGXORVOICE_UPDATE_MANIFEST 覆盖清单地址（本地联调用）。
/// </summary>
public sealed class UpdateService
{
    public const string ManifestEnvVar = "SIGXORVOICE_UPDATE_MANIFEST";
    public const string LatestManifestUrl = "https://github.com/pengcunfu/sigxor-voice/releases/latest/download/latest.json";
    public const string UpdateReadyMarkerName = ".update_ok";
    public const string BackupSuffix = ".bak";

    private static readonly HttpClient SharedHttp = CreateHttpClient();
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly string _manifestUrl;

    public UpdateService(HttpClient? http = null, string? manifestUrl = null)
    {
        _http = http ?? SharedHttp;
        _manifestUrl = manifestUrl ?? ResolveManifestUrl();
    }

    /// <summary>更新清单地址：优先环境变量（本地联调），否则 GitHub Releases 的 latest 静态地址。</summary>
    public static string ResolveManifestUrl()
    {
        string? url = Environment.GetEnvironmentVariable(ManifestEnvVar);
        return string.IsNullOrWhiteSpace(url) ? LatestManifestUrl : url.Trim();
    }

    /// <summary>检查更新；已是最新返回 null。异常带中文提示向上抛，由 UI 展示。</summary>
    public async Task<UpdateInfo?> CheckForUpdatesAsync(CancellationToken ct = default)
    {
        string json;
        try
        {
            json = await _http.GetStringAsync(_manifestUrl, ct);
        }
        catch (HttpRequestException ex)
        {
            throw new InvalidOperationException($"无法获取更新清单：{_manifestUrl}", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException($"获取更新清单超时：{_manifestUrl}", ex);
        }

        return ParseManifest(json, VersionInfo.Version);
    }

    /// <summary>
    /// 解析 latest.json，并与 currentVersion 比较：清单版本更高时返回 UpdateInfo，否则返回 null。
    /// 纯函数，供单元测试直接覆盖。
    /// </summary>
    public static UpdateInfo? ParseManifest(string json, string currentVersion)
    {
        UpdateManifest? manifest;
        try
        {
            manifest = JsonSerializer.Deserialize<UpdateManifest>(json, JsonOpts);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("更新清单格式无效", ex);
        }

        if (manifest is null)
            throw new InvalidOperationException("更新清单格式无效");

        string newVersion = manifest.Version?.Trim() ?? "";
        if (newVersion.Length == 0)
            throw new InvalidOperationException("更新清单缺少版本号");

        if (!IsNewerVersion(newVersion, currentVersion))
            return null;

        if (string.IsNullOrWhiteSpace(manifest.Url))
            throw new InvalidOperationException("更新清单缺少下载地址");

        return new UpdateInfo(newVersion, manifest.Url.Trim(), manifest.Sha256);
    }

    /// <summary>candidate 是否比 current 新（semver 数字段比较，允许 v 前缀）。非法版本号抛 InvalidOperationException。</summary>
    public static bool IsNewerVersion(string? candidate, string? current)
    {
        if (!TryParseVersion(candidate, out Version? candidateVersion) || !TryParseVersion(current, out Version? currentVersion))
            throw new InvalidOperationException($"版本号无法比较：{candidate} vs {current}");
        return candidateVersion > currentVersion;
    }

    /// <summary>解析 X.Y.Z（或 X.Y）版本号；不足三位补 0。仅接受数字段，不接受预发布后缀。</summary>
    public static bool TryParseVersion(string? text, out Version version)
    {
        version = new Version(0, 0, 0);
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string value = text.Trim();
        if (value.StartsWith('v') || value.StartsWith('V'))
            value = value[1..];

        string[] parts = value.Split('.');
        if (parts.Length is < 2 or > 3)
            return false;

        int[] numbers = new int[3];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out int number))
                return false;
            numbers[i] = number;
        }

        version = new Version(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    /// <summary>下载新版本 exe 到临时目录，SHA256 校验通过后返回本地路径；progress 为 0..100。</summary>
    public async Task<string> DownloadAsync(UpdateInfo info, IProgress<int>? progress, CancellationToken ct = default)
    {
        string dir = Path.Combine(Path.GetTempPath(), "SigxorVoice-update");
        Directory.CreateDirectory(dir);
        string dest = Path.Combine(dir, $"SigxorVoice-{info.Version}-win-x64.exe");

        try
        {
            using (HttpResponseMessage response = await _http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                long? total = response.Content.Headers.ContentLength;
                await using Stream stream = await response.Content.ReadAsStreamAsync(ct);
                await using FileStream file = File.Create(dest);
                byte[] buffer = new byte[81920];
                long read = 0;
                int n;
                while ((n = await stream.ReadAsync(buffer, ct)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, n), ct);
                    read += n;
                    if (total is > 0)
                        progress?.Report((int)Math.Min(100, read * 100 / total.Value));
                }
            }
        }
        catch (HttpRequestException ex)
        {
            TryDelete(dest);
            throw new InvalidOperationException($"下载更新失败：{ex.Message}", ex);
        }

        if (!string.IsNullOrWhiteSpace(info.Sha256))
        {
            string actual = await ComputeSha256Async(dest, ct);
            string expected = info.Sha256.Trim().ToLowerInvariant();
            if (!string.Equals(actual, expected, StringComparison.Ordinal))
            {
                TryDelete(dest);
                throw new InvalidOperationException($"SHA256 校验失败：期望 {expected}，实际 {actual}");
            }
        }

        return dest;
    }

    /// <summary>计算文件 SHA256（小写十六进制）。</summary>
    public static async Task<string> ComputeSha256Async(string path, CancellationToken ct = default)
    {
        await using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(await SHA256.HashDataAsync(stream, ct)).ToLowerInvariant();
    }

    /// <summary>启动内嵌更新器（当前 exe 的第二个进程）执行替换，随后请求本进程干净退出。</summary>
    public void ApplyAndRestart(string stagedPath, string newVersion, string fromVersion)
    {
        string exePath = Environment.ProcessPath ?? throw new InvalidOperationException("无法定位当前程序路径");
        var psi = new ProcessStartInfo(exePath) { UseShellExecute = false };
        psi.ArgumentList.Add("--updater");
        psi.ArgumentList.Add("apply");
        psi.ArgumentList.Add("--newExe");
        psi.ArgumentList.Add(stagedPath);
        psi.ArgumentList.Add("--pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        psi.ArgumentList.Add("--to");
        psi.ArgumentList.Add(newVersion);
        psi.ArgumentList.Add("--from");
        psi.ArgumentList.Add(fromVersion);

        if (Process.Start(psi) is null)
            throw new InvalidOperationException("无法启动更新器");

        App.RequestExit();
    }

    /// <summary>当前 exe 旁的上一版本备份（SigxorVoice.exe.bak）是否存在。</summary>
    public static bool HasRollbackBackup
    {
        get
        {
            string? exePath = Environment.ProcessPath;
            return !string.IsNullOrEmpty(exePath) && File.Exists(exePath + BackupSuffix);
        }
    }

    /// <summary>启动内嵌更新器恢复上一版本备份，随后请求本进程干净退出；无备份时返回 false。</summary>
    public bool RollbackAndRestart()
    {
        if (!HasRollbackBackup)
            return false;

        string exePath = Environment.ProcessPath ?? throw new InvalidOperationException("无法定位当前程序路径");
        var psi = new ProcessStartInfo(exePath) { UseShellExecute = false };
        psi.ArgumentList.Add("--updater");
        psi.ArgumentList.Add("rollback");
        psi.ArgumentList.Add("--pid");
        psi.ArgumentList.Add(Environment.ProcessId.ToString(CultureInfo.InvariantCulture));

        if (Process.Start(psi) is null)
            throw new InvalidOperationException("无法启动更新器");

        App.RequestExit();
        return true;
    }

    // ---------- 内部 ----------

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"SigxorVoice-Update/{VersionInfo.Version}");
        return client;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // 清理临时文件失败不影响主流程
        }
    }

    private sealed class UpdateManifest
    {
        [JsonPropertyName("version")] public string? Version { get; set; }
        [JsonPropertyName("url")] public string? Url { get; set; }
        [JsonPropertyName("sha256")] public string? Sha256 { get; set; }
    }
}

/// <summary>一次可用的更新：新版本号 + exe 下载地址 + 期望 SHA256（来自 latest.json 清单）。</summary>
public sealed record UpdateInfo(string Version, string DownloadUrl, string? Sha256);
