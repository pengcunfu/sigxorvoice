using System.IO;
using SigxorVoice.Voice;

namespace SigxorVoice.Tests;

public class SpeechModelManagerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "SigxorVoiceModelTests_" + Guid.NewGuid().ToString("N"));

    public SpeechModelManagerTests() => Directory.CreateDirectory(_root);

    private string CreateFakeModel(string relativeDir, int modelBytes = 1024 * 1024, int tokensBytes = 2048)
    {
        string dir = Path.Combine(_root, relativeDir);
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, SpeechModelManager.ModelFileName), new byte[modelBytes]);
        File.WriteAllBytes(Path.Combine(dir, SpeechModelManager.TokensFileName), new byte[tokensBytes]);
        return dir;
    }

    [Fact]
    public void FindModelDirectory_FindsDirectModelDirectory()
    {
        string created = CreateFakeModel(SpeechModelManager.ModelDirName);

        string? found = SpeechModelManager.FindModelDirectory(_root);

        Assert.Equal(created, found);
    }

    [Fact]
    public void FindModelDirectory_SearchesNestedDirectories()
    {
        string created = CreateFakeModel(Path.Combine("nested", "sensevoice-model"));

        string? found = SpeechModelManager.FindModelDirectory(_root);

        Assert.Equal(created, found);
    }

    [Fact]
    public void FindModelDirectory_RejectsTinyOrIncompleteModel()
    {
        CreateFakeModel("tiny", modelBytes: 1024);
        string incomplete = Path.Combine(_root, "incomplete");
        Directory.CreateDirectory(incomplete);
        File.WriteAllBytes(Path.Combine(incomplete, SpeechModelManager.ModelFileName), new byte[1024 * 1024]);

        Assert.Null(SpeechModelManager.FindModelDirectory(_root));
    }

    [Fact]
    public void FindModelDirectory_ReturnsNullForMissingRoot()
    {
        Assert.Null(SpeechModelManager.FindModelDirectory(Path.Combine(_root, "missing")));
    }

    [Fact]
    public void IsModelDirectory_ValidatesFileSizes()
    {
        string valid = CreateFakeModel("valid");
        Assert.True(SpeechModelManager.IsModelDirectory(valid));

        string tokens = Path.Combine(valid, SpeechModelManager.TokensFileName);
        File.WriteAllBytes(tokens, new byte[10]);
        Assert.False(SpeechModelManager.IsModelDirectory(valid));
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(512, "512 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(1024 * 1024, "1 MB")]
    public void FormatSize_FormatsReadableSize(long bytes, string expected)
    {
        Assert.Equal(expected, SpeechModelManager.FormatSize(bytes));
    }

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch { }
    }
}
