using System.IO;
using SigxorVoice.Infrastructure;
using SigxorVoice.Voice;

namespace SigxorVoice.Tests;

public class AppPathsTests
{
    [Fact]
    public void DataDirectoryUsesNewProductIdentifier()
    {
        Assert.Equal("SigxorVoice", AppPaths.ProductName);
        Assert.EndsWith(Path.Combine("FNSoftware", "SigxorVoice"), AppPaths.DataDirectory);
    }

    [Fact]
    public void LegacyDirectoriesIncludeRenamedProductDirectory()
    {
        string oldDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            "FNSoftware",
            "SigXorVoice");

        Assert.Equal(oldDir, AppPaths.LegacyProductDataDirectory);
        Assert.Equal(Path.Combine(oldDir, "settings.json"), AppPaths.LegacyProductSettingsPath);
        Assert.Equal(Path.Combine(oldDir, "Models", "Speech"), AppPaths.LegacyProductSpeechDirectory);
        Assert.Contains(AppPaths.LegacyProductSpeechDirectory, SpeechModelManager.LegacyRoots);
    }
}
