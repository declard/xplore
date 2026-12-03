using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Xplore.Core.Operations;

public enum FailureChoice
{
    // runs the operation for the element again
    Retry,

    // leaves the element and goes on to the next failure
    Skip,

    // leaves this and all the later failed elements
    Cancel,
}

// A failed element, offered for a decision: Number counts from 1 among the Total failures of the pass.
public sealed record BatchFailure<T>(T Item, Exception Error, int Number, int Total);

// What a batch did: the finished elements in their original order, with their results, and the failed ones that were left.
public sealed record BatchResult<T, TResult>(IReadOnlyList<(T Item, TResult Result)> Done, IReadOnlyList<(T Item, Exception Error)> Left);

// Runs an operation for every element of a list. A failing element does not stop the others; once all were tried, each failure is put to the caller.
public static class Batch
{
    // The failures an operation on files can be expected to have; anything else is a defect and is not swallowed.
    public static bool IsExpected(Exception ex) => ex is IOException or UnauthorizedAccessException or ArgumentException or Win32Exception or COMException;

    // Cancelling the operation (OperationCanceledException) stops the batch at once and leaves the elements not yet tried.
    public static async Task<BatchResult<T, TResult>> RunAsync<T, TResult>(
        IEnumerable<T> items,
        Func<T, Task<TResult>> operation,
        Func<BatchFailure<T>, Task<FailureChoice>> decide)
    {
        var done = new List<(int Index, T Item, TResult Result)>();
        var failed = new List<(int Index, T Item, Exception Error)>();
        var all = items.ToList();
        for (var i = 0; i < all.Count; i++)
        {
            try
            {
                done.Add((i, all[i], await operation(all[i])));
            }
            catch (OperationCanceledException)
            {
                return Result(done, failed);
            }
            catch (Exception ex) when (IsExpected(ex))
            {
                failed.Add((i, all[i], ex));
            }
        }

        var left = new List<(int Index, T Item, Exception Error)>();
        for (var f = 0; f < failed.Count; f++)
        {
            var (index, item, error) = failed[f];
            while (true)
            {
                var choice = await decide(new(item, error, f + 1, failed.Count));
                if (choice == FailureChoice.Cancel)
                    return Result(done, [.. left, (index, item, error), .. failed.Skip(f + 1)]);

                if (choice == FailureChoice.Skip)
                {
                    left.Add((index, item, error));
                    break;
                }

                try
                {
                    done.Add((index, item, await operation(item)));
                    break;
                }
                catch (OperationCanceledException)
                {
                    return Result(done, [.. left, (index, item, error), .. failed.Skip(f + 1)]);
                }
                catch (Exception ex) when (IsExpected(ex))
                {
                    error = ex;
                }
            }
        }

        return Result(done, left);
    }

    private static BatchResult<T, TResult> Result<T, TResult>(List<(int Index, T Item, TResult Result)> done, IEnumerable<(int Index, T Item, Exception Error)> left) =>
        new([.. done.OrderBy(d => d.Index).Select(d => (d.Item, d.Result))], [.. left.OrderBy(l => l.Index).Select(l => (l.Item, l.Error))]);
}
