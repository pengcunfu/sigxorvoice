namespace SigxorVoice.Voice;

public readonly record struct ModelDownloadProgress(int Percent, string Message)
{
    public bool IsIndeterminate => Percent < 0;
}
