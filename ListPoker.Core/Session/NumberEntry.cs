namespace ListPoker.Core.Session;

public enum NumberEntryOutcome
{
    NoInput,
    Wait,
    Commit,
    Reject,
}

public readonly record struct NumberEntryResult(NumberEntryOutcome Outcome, int? Value = null);

/// <summary>Буфер цифр для одной ячейки с допустимыми значениями от 0 до K.</summary>
public sealed class NumberEntry
{
    public int? PendingValue { get; private set; }

    public NumberEntryResult Digit(int digit, int k)
    {
        if (digit is < 0 or > 9)
        {
            Reset();
            return new(NumberEntryOutcome.Reject);
        }

        if (PendingValue is null && digit == 1 && k >= 10)
        {
            PendingValue = digit;
            return new(NumberEntryOutcome.Wait);
        }

        var value = PendingValue.GetValueOrDefault() * 10 + digit;
        Reset();
        return value <= k ? new(NumberEntryOutcome.Commit, value) : new(NumberEntryOutcome.Reject);
    }

    /// <summary>Подтверждает буфер. При пустом буфере таблица может подтвердить предложенное значение.</summary>
    public NumberEntryResult Enter()
    {
        if (PendingValue is not { } value)
        {
            return new(NumberEntryOutcome.NoInput);
        }

        Reset();
        return new(NumberEntryOutcome.Commit, value);
    }

    /// <summary>Возвращает <c>true</c>, если удалена цифра из буфера.</summary>
    public bool Backspace()
    {
        var hadInput = PendingValue.HasValue;
        Reset();
        return hadInput;
    }

    public void Reset() => PendingValue = null;
}
