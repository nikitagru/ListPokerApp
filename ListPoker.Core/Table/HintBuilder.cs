using ListPoker.Core.Model;
using ListPoker.Core.Rules;
using ListPoker.Core.Session;

namespace ListPoker.Core.Table;

public static class HintBuilder
{
    public static string Build(GameSession session, CellRef? focus = null, int? entryBuffer = null,
        InputResult? inputResult = null)
    {
        if (inputResult?.Message is { } rejection)
        {
            return rejection;
        }

        var index = session.Edit?.RoundIndex ?? session.Summary.ActiveRoundIndex;
        if (index is null)
        {
            return FinishedText(session.Summary.Status);
        }

        var errors = session.Summary.Rounds[index.Value].Errors;
        if (!errors.IsEmpty)
        {
            return string.Join(". ", errors.Select(error => error.Message));
        }

        if (entryBuffer is { } pending && focus?.Round == index)
        {
            return $"Введите вторую цифру или подтвердите {pending} (Enter)";
        }

        if (session.Edit is { } edit)
        {
            return $"Правка раздачи {edit.Draft.Number}: Enter — применить, Esc — отменить";
        }

        var game = session.Game;
        var round = game.Rounds[index.Value];
        var phase = InputRoute.CurrentPhase(round);
        var target = focus is { } cell && cell.Round == index && cell.Player >= 0 && cell.Player < game.Players.Length &&
            (cell.Kind == CellKind.Bid || phase == CellKind.Tricks)
            ? cell : InputRoute.Initial(game)!.Value;
        if (target.Kind == CellKind.Bid)
        {
            return BidHint(round, target.Player, game.Players[target.Player].Name);
        }

        if (InputRoute.SuggestedTricks(round) is { } suggestion && suggestion.Player == target.Player)
        {
            return $"Подтвердите взятки игрока «{game.Players[target.Player].Name}»: {suggestion.Value} (Enter)";
        }

        var remaining = round.Cards - round.Entries.Sum(entry => entry.Tricks ?? 0);
        return remaining < 0 ? $"Введено лишних взяток: {-remaining}" : $"Осталось распределить взяток: {remaining}";
    }

    public static string TopBar(GameSession session)
    {
        if (session.Summary.ActiveRoundIndex is not { } index)
        {
            return FinishedText(session.Summary.Status);
        }

        var game = session.Game;
        var round = game.Rounds[index];
        var stage = round.Stage switch
        {
            RoundStage.Ascent => "подъём",
            RoundStage.Plateau => "плато",
            RoundStage.Descent => "спуск",
            RoundStage.FinalPlateau => "финал",
            _ => throw new ArgumentOutOfRangeException(nameof(session)),
        };
        return $"Раздача {round.Number} из {game.Rounds.Length} · карт: {round.Cards} · сдаёт {game.Players[round.DealerIndex].Name} · {stage}";
    }

    private static string BidHint(Round round, int player, string name)
    {
        var dealer = player == round.DealerIndex;
        if (dealer && BidRules.DealerMustWait(round))
        {
            return "Раздающий заказывает после остальных игроков";
        }

        var qualifier = (dealer, round.Entries[player].Dark) switch
        {
            (true, true) => " (раздающий, в тёмную)",
            (true, false) => " (раздающий)",
            (false, true) => " (в тёмную)",
            _ => string.Empty,
        };
        var hint = $"Заказывает {name}{qualifier}";
        if (!dealer || BidRules.ForbiddenDealerBid(round) is not { } forbidden)
        {
            return hint;
        }

        return forbidden == 0 ? $"{hint}. Пас запрещён." : $"{hint}. Нельзя заказать {forbidden}.";
    }

    private static string FinishedText(GameStatus status) =>
        status == GameStatus.FinishedEarly ? "Игра завершена досрочно" : "Игра завершена";
}
