namespace ListPoker.Core.Storage;

/// <summary>Запись файла с заменой после сохранения временной копии на диск.</summary>
public static class AtomicFile
{
    // Пути делят ограниченный набор блокировок. Число блокировок не растёт вместе с историей игр.
    private static readonly SemaphoreSlim[] WriteLocks =
        Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1, 1)).ToArray();

    public static async Task WriteAsync(string path, Func<Stream, Task> write, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(write);
        path = Path.GetFullPath(path);
        var tempPath = path + ".tmp";
        var hash = unchecked((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(path));
        var gate = WriteLocks[hash % WriteLocks.Length];

        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var ownsTempFile = false;
            try
            {
                await using (var stream = new FileStream(
                    tempPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 4096,
                    FileOptions.Asynchronous))
                {
                    ownsTempFile = true;
                    await write(stream).ConfigureAwait(false);
                    ct.ThrowIfCancellationRequested();
                    stream.Flush(flushToDisk: true);
                }

                ct.ThrowIfCancellationRequested();
                File.Move(tempPath, path, overwrite: true);
                ownsTempFile = false;
            }
            finally
            {
                if (ownsTempFile)
                {
                    DeleteTemporaryFile(tempPath);
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private static void DeleteTemporaryFile(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Сохраняем исходную ошибку записи. Загрузка игнорирует оставшийся .tmp.
        }
    }
}
