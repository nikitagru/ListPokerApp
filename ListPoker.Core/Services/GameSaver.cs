using ListPoker.Core.Model;
using ListPoker.Core.Storage;

namespace ListPoker.Core.Services;

/// <summary>Фоновая очередь сохранения неизменяемых снимков игр.</summary>
public sealed class GameSaver(IGameStore store)
{
    private readonly object sync = new();
    private readonly OrderedDictionary<Guid, Game> pending = new();
    private readonly Dictionary<Guid, Game> retry = new();
    private readonly OrderedDictionary<Guid, Exception> errors = new();
    private readonly Queue<DeleteRequest> deletions = new();
    private readonly HashSet<Guid> deleting = new();
    private Task? worker;

    public Exception? LastError
    {
        get
        {
            lock (sync)
            {
                return MostRecentError();
            }
        }
    }

    /// <summary>Событие вызывается в фоне. Обработчик интерфейса переключается в UI-поток.</summary>
    public event EventHandler? LastErrorChanged;

    public void Enqueue(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        lock (sync)
        {
            if (deleting.Contains(game.Id))
            {
                throw new InvalidOperationException("Игра удаляется.");
            }

            foreach (var (id, failedGame) in retry)
            {
                pending.TryAdd(id, failedGame);
            }

            retry.Clear();
            pending[game.Id] = game;
            StartWorker();
        }
    }

    /// <summary>Дожидается очереди. Неудачные записи ожидают следующего Enqueue.</summary>
    public Task FlushAsync()
    {
        lock (sync)
        {
            return worker ?? Task.CompletedTask;
        }
    }

    internal Task DeleteAsync(Guid id, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (sync)
        {
            if (!deleting.Add(id))
            {
                throw new InvalidOperationException("Игра уже удаляется.");
            }

            var request = new DeleteRequest(id, ct);
            deletions.Enqueue(request);
            StartWorker();
            return request.Completion.Task;
        }
    }

    // Вызывается под sync.
    private void StartWorker() => worker ??= Task.Run(DrainAsync);

    private async Task DrainAsync()
    {
        try
        {
            while (true)
            {
                Game? snapshot = null;
                DeleteRequest? deletion;
                lock (sync)
                {
                    if (!deletions.TryDequeue(out deletion))
                    {
                        if (pending.Count == 0)
                        {
                            worker = null;
                            return;
                        }

                        snapshot = pending.GetAt(0).Value;
                        pending.RemoveAt(0);
                    }
                }

                if (deletion is not null)
                {
                    await ProcessDeletionAsync(deletion).ConfigureAwait(false);
                }
                else
                {
                    await SaveAsync(snapshot!).ConfigureAwait(false);
                }
            }
        }
        catch
        {
            lock (sync)
            {
                worker = null;
                if (pending.Count > 0 || deletions.Count > 0)
                {
                    StartWorker();
                }
            }

            throw;
        }
    }

    private async Task SaveAsync(Game game)
    {
        Exception? error = null;
        try
        {
            await store.SaveAsync(game).ConfigureAwait(false);
        }
        catch (Exception failure)
        {
            error = failure;
        }

        bool changed;
        lock (sync)
        {
            if (error is not null && !pending.ContainsKey(game.Id))
            {
                retry[game.Id] = game;
            }

            changed = ChangeError(game.Id, error);
        }

        if (changed)
        {
            LastErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private async Task ProcessDeletionAsync(DeleteRequest request)
    {
        try
        {
            request.Token.ThrowIfCancellationRequested();
            await store.DeleteAsync(request.Id, request.Token).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            lock (sync)
            {
                deleting.Remove(request.Id);
            }

            if (error is OperationCanceledException && request.Token.IsCancellationRequested)
            {
                request.Completion.TrySetCanceled(request.Token);
            }
            else
            {
                request.Completion.TrySetException(error);
            }

            return;
        }

        bool changed;
        lock (sync)
        {
            pending.Remove(request.Id);
            retry.Remove(request.Id);
            changed = ChangeError(request.Id, null);
            deleting.Remove(request.Id);
        }

        request.Completion.SetResult();
        if (changed)
        {
            LastErrorChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private Exception? MostRecentError() =>
        errors.Count == 0 ? null : errors.GetAt(errors.Count - 1).Value;

    private bool ChangeError(Guid id, Exception? error)
    {
        var previous = MostRecentError();
        errors.Remove(id);
        if (error is not null)
        {
            errors.Add(id, error);
        }

        return !ReferenceEquals(previous, MostRecentError());
    }

    private sealed record DeleteRequest(Guid Id, CancellationToken Token)
    {
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
