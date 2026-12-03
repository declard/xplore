using Xplore.Core.Operations;

namespace Xplore.Tests;

public sealed class BatchTests
{
    private static Func<BatchFailure<int>, Task<FailureChoice>> Answers(List<(int Item, int Number, int Total, string Error)> asked, params FailureChoice[] choices)
    {
        var next = 0;
        return failure =>
        {
            asked.Add((failure.Item, failure.Number, failure.Total, failure.Error.Message));
            return Task.FromResult(choices[next++]);
        };
    }

    private static Func<int, Task<int>> FailingOn(Func<int, int, bool> fails)
    {
        var tries = new Dictionary<int, int>();
        return item =>
        {
            tries[item] = tries.GetValueOrDefault(item) + 1;
            return fails(item, tries[item]) ? throw new IOException($"{item} failed ({tries[item]})") : Task.FromResult(item * 10);
        };
    }

    private static string Done(BatchResult<int, int> r) => string.Join(",", r.Done.Select(d => $"{d.Item}:{d.Result}"));

    private static string Left(BatchResult<int, int> r) => string.Join(",", r.Left.Select(l => l.Item));

    [Fact]
    public async Task NothingIsAskedWhenEverythingSucceeds()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2, 3], FailingOn((_, _) => false), Answers(asked));

        Assert.Equal("1:10,2:20,3:30", Done(result));
        Assert.Equal("", Left(result));
        Assert.Empty(asked);
    }

    [Fact]
    public async Task AFailingElementDoesNotStopTheOthers()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2, 3, 4], FailingOn((i, _) => i is 2 or 3), Answers(asked, FailureChoice.Skip, FailureChoice.Skip));

        Assert.Equal("1:10,4:40", Done(result));
        Assert.Equal("2,3", Left(result));
        Assert.Equal([(2, 1, 2, "2 failed (1)"), (3, 2, 2, "3 failed (1)")], asked);
    }

    [Fact]
    public async Task ARetriedElementKeepsItsPlaceInTheResult()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2, 3], FailingOn((i, tries) => i == 2 && tries == 1), Answers(asked, FailureChoice.Retry));

        Assert.Equal("1:10,2:20,3:30", Done(result));
        Assert.Equal("", Left(result));
    }

    [Fact]
    public async Task ARetryThatFailsAgainIsPutToTheCallerAgain()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2], FailingOn((i, _) => i == 2), Answers(asked, FailureChoice.Retry, FailureChoice.Retry, FailureChoice.Skip));

        Assert.Equal(["2 failed (1)", "2 failed (2)", "2 failed (3)"], asked.Select(a => a.Error));
        Assert.Equal("1:10", Done(result));
        Assert.Equal("2", Left(result));
    }

    [Fact]
    public async Task CancelLeavesTheFailureAndAllTheLaterOnes()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2, 3, 4, 5, 6], FailingOn((i, _) => i is 2 or 4 or 6), Answers(asked, FailureChoice.Skip, FailureChoice.Cancel));

        Assert.Equal("1:10,3:30,5:50", Done(result));
        Assert.Equal("2,4,6", Left(result));
        Assert.Equal(2, asked.Count);
    }

    [Fact]
    public async Task AnUnexpectedExceptionIsNotSwallowed()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Batch.RunAsync([1, 2], i => i == 2 ? throw new InvalidOperationException() : Task.FromResult(i), _ => Task.FromResult(FailureChoice.Skip)));
    }

    [Fact]
    public async Task CancellingTheOperationStopsTheBatchWithoutAsking()
    {
        var asked = new List<(int Item, int Number, int Total, string Error)>();

        var result = await Batch.RunAsync([1, 2, 3], i => i == 2 ? throw new OperationCanceledException() : Task.FromResult(i * 10), Answers(asked));

        Assert.Equal("1:10", Done(result));
        Assert.Empty(asked);
    }
}

public sealed class BatchFileOperationsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("xp-batch").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task AFileThatCannotBeDeletedDoesNotKeepTheOthersFromBeingDeleted()
    {
        var files = new[] { "a.txt", "locked.txt", "c.txt" }.Select(n => Path.Combine(_dir, n)).ToList();
        files.ForEach(f => File.WriteAllText(f, "x"));
        var asked = new List<string>();

        IReadOnlyList<string> deleted;
        await using (new FileStream(files[1], FileMode.Open, FileAccess.Read, FileShare.None))
        {
            deleted = await FileOperations.DeleteAsync(files, permanent: true, failure =>
            {
                asked.Add(Path.GetFileName(failure.Item));
                return Task.FromResult(FailureChoice.Skip);
            });
        }

        Assert.Equal([files[0], files[2]], deleted);
        Assert.Equal(["locked.txt"], asked);
        Assert.True(File.Exists(files[1]));
    }

    [Fact]
    public async Task ARetryAfterTheCauseIsGoneDeletesTheFile()
    {
        var file = Path.Combine(_dir, "locked.txt");
        File.WriteAllText(file, "x");
        var holder = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None);

        var deleted = await FileOperations.DeleteAsync([file], permanent: true, _ =>
        {
            holder.Dispose();
            return Task.FromResult(FailureChoice.Retry);
        });

        Assert.Equal([file], deleted);
        Assert.False(File.Exists(file));
    }
}
