using ListPoker.Core.Model;

namespace ListPoker.Core.Session;

internal sealed class UndoHistory
{
    private const int Capacity = 500;

    private readonly LinkedList<Game> undo = new();
    private readonly Stack<Game> redo = new();

    public bool CanUndo => undo.Count > 0;
    public bool CanRedo => redo.Count > 0;

    public void Record(Game previous)
    {
        undo.AddLast(previous);
        if (undo.Count > Capacity)
        {
            undo.RemoveFirst();
        }

        redo.Clear();
    }

    public Game? Undo(Game current)
    {
        if (undo.Last is not { } previous)
        {
            return null;
        }

        redo.Push(current);
        undo.RemoveLast();
        return previous.Value;
    }

    public Game? Redo(Game current)
    {
        if (!redo.TryPop(out var next))
        {
            return null;
        }

        undo.AddLast(current);
        return next;
    }
}
