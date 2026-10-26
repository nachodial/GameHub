namespace GameHub.Application.Matches.Services;

using GameHub.Application.GameEngines;
using GameHub.Domain.Entities;
using GameHub.Domain.Enums;

public static class MatchLifecycle
{
    /// <summary>
    /// Marca la partida como terminada aplicando el resultado genérico. no guarda a base.
    /// </summary>
    public static void ApplyResult(Match match, MatchResult result)
    {
        match.Status = MatchStatus.Finished;
        match.EndedAt = DateTime.UtcNow;
        match.EndReason = result.Reason;
        match.WinnerSeats = result.WinnerSeats;
    }
}
