using System.Reflection;

namespace SigxorVoice;

/// <summary>
/// 版本信息单一来源：运行时从程序集元数据读取（由 csproj 的 Version / InformationalVersion 构建时注入），
/// 避免代码里再维护一份手写常量与 csproj / VERSION 不同步。
/// </summary>
public static class VersionInfo
{
    /// <summary>当前版本号（semver，如 "0.1.0"）。</summary>
    public static string Version
    {
        get
        {
            Assembly assembly = typeof(VersionInfo).Assembly;
            string? informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(informational))
            {
                int plus = informational.IndexOf('+');
                string value = (plus > 0 ? informational[..plus] : informational).Trim();
                if (value.Length > 0)
                    return value;
            }

            Version? version = assembly.GetName().Version;
            if (version is null)
                return "0.0.0";
            return $"{version.Major}.{version.Minor}.{Math.Max(version.Build, 0)}";
        }
    }
}
