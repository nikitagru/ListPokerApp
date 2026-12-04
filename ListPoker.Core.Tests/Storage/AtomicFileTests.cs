using System.Text;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Tests.Storage;

public sealed class AtomicFileTests : IDisposable
{
    private readonly DirectoryInfo root = Directory.CreateTempSubdirectory("listpoker-atomic-");

    [Fact]
    public async Task Writer_failure_keeps_original_and_cleans_up_temporary_file()
    {
        var path = Path.Combine(root.FullName, "game.json");
        await File.WriteAllTextAsync(path, "old");

        Func<Task> save = () => AtomicFile.WriteAsync(path, async stream =>
        {
            await WriteTextAsync(stream, "partial");
            throw new InvalidOperationException("Write failed");
        });

        await save.Should().ThrowAsync<InvalidOperationException>().WithMessage("Write failed");
        (await File.ReadAllTextAsync(path)).Should().Be("old");
        File.Exists(path + ".tmp").Should().BeFalse();

        await AtomicFile.WriteAsync(path, stream => WriteTextAsync(stream, "new"));
        (await File.ReadAllTextAsync(path)).Should().Be("new");
    }

    [Fact]
    public async Task Cancellation_before_replacement_keeps_original_and_cleans_up_temporary_file()
    {
        var path = Path.Combine(root.FullName, "game.json");
        await File.WriteAllTextAsync(path, "old");
        using var cancellation = new CancellationTokenSource();

        Func<Task> save = () => AtomicFile.WriteAsync(path, async stream =>
        {
            await WriteTextAsync(stream, "new");
            cancellation.Cancel();
        }, cancellation.Token);

        await save.Should().ThrowAsync<OperationCanceledException>();
        (await File.ReadAllTextAsync(path)).Should().Be("old");
        File.Exists(path + ".tmp").Should().BeFalse();
    }

    [Fact]
    public async Task Same_path_writes_do_not_share_a_temporary_file_and_readers_keep_seeing_old_target()
    {
        var path = Path.Combine(root.FullName, "game.json");
        await File.WriteAllTextAsync(path, "old");
        await File.WriteAllTextAsync(path + ".tmp", "stale");
        var firstEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = AtomicFile.WriteAsync(path, async stream =>
        {
            await WriteTextAsync(stream, "first");
            firstEntered.SetResult();
            await releaseFirst.Task;
        });
        Task second = Task.CompletedTask;

        try
        {
            await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            second = AtomicFile.WriteAsync(path, stream =>
            {
                secondEntered.SetResult();
                return WriteTextAsync(stream, "second");
            });
            secondEntered.Task.IsCompleted.Should().BeFalse();
            (await File.ReadAllTextAsync(path)).Should().Be("old");
        }
        finally
        {
            releaseFirst.SetResult();
            await Task.WhenAll(first, second);
        }

        (await File.ReadAllTextAsync(path)).Should().Be("second");
        File.Exists(path + ".tmp").Should().BeFalse();
    }

    public void Dispose() => root.Delete(recursive: true);

    private static Task WriteTextAsync(Stream stream, string value) =>
        stream.WriteAsync(Encoding.UTF8.GetBytes(value).AsMemory()).AsTask();
}
