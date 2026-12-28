using System.IO;
using System.Text;

namespace SigXorVoice.Infrastructure;

/// <summary>未处理异常落盘到 文档\FNSoftware\SigXorVoice\crash.log。</summary>
public static class CrashLog
{
    public static void Write(Exception? exception, string source)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            string line =
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] ({source}) {exception}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(AppPaths.CrashLogPath, line, Encoding.UTF8);
        }
        catch
        {
            // 日志写入失败不打扰用户
        }
    }
}
