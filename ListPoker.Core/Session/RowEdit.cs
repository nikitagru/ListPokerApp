using ListPoker.Core.Model;

namespace ListPoker.Core.Session;

/// <summary>Черновик закрытой раздачи и её индекс в таблице, от 0.</summary>
public sealed record RowEdit(int RoundIndex, Round Draft);
