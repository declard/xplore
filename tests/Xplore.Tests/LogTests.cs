using Xplore.Core.Logging;
using Xunit;

namespace Xplore.Tests;

[Collection("Log")]
public sealed class LogTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "xplore-log-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        Log.Configure(LogLevel.Off, 1, Path.Combine(Path.GetTempPath(), "xplore-log-unused"));
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private string Text() => string.Concat(Directory.GetFiles(_folder, "xplore-*.log").Select(File.ReadAllText));

    [Fact]
    public void EntriesBelowTheLevelAreNotWritten()
    {
        Log.Configure(LogLevel.Warning, 14, _folder);
        Log.Info("quiet");
        Log.Warning("loud");
        Assert.DoesNotContain("quiet", Text());
        Assert.Contains("WARNING", Text());
        Assert.Contains("loud", Text());
    }

    [Fact]
    public void ExceptionsAreWrittenWithTheirStack()
    {
        Log.Configure(LogLevel.Info, 14, _folder);
        Log.Error("failed", new InvalidOperationException("boom"));
        Assert.Contains("InvalidOperationException: boom", Text());
    }

    [Fact]
    public void OffWritesNothing()
    {
        Log.Configure(LogLevel.Off, 14, _folder);
        Log.Error("failed");
        Assert.False(Directory.Exists(_folder));
    }

    [Fact]
    public void FilesOlderThanTheRetentionAreDeleted()
    {
        Directory.CreateDirectory(_folder);
        var old = Path.Combine(_folder, "xplore-20200101.log");
        var recent = Path.Combine(_folder, "xplore-20990101.log");
        File.WriteAllText(old, "x");
        File.WriteAllText(recent, "x");
        File.SetLastWriteTime(old, DateTime.Now.AddDays(-30));
        Log.Configure(LogLevel.Info, 14, _folder);
        Assert.False(File.Exists(old));
        Assert.True(File.Exists(recent));
    }
}
