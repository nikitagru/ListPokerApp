using System.Collections.Immutable;
using ListPoker.Core.Model;

namespace ListPoker.Core.Session;

/// <summary>Результат ввода с текстом подсказки и ячейками-виновниками при отказе.</summary>
public sealed class InputResult
{
    private InputResult(string? message, ImmutableArray<CellRef> culprits)
    {
        Message = message;
        Culprits = culprits;
    }

    public static InputResult Accepted { get; } = new(null, []);

    public static InputResult Rejected(string message, ImmutableArray<CellRef> culprits)
    {
        ArgumentNullException.ThrowIfNull(message);
        return new InputResult(message, culprits);
    }

    public bool IsAccepted => Message is null;
    public string? Message { get; }
    public ImmutableArray<CellRef> Culprits { get; }
}
