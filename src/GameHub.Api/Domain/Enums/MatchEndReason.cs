namespace GameHub.Domain.Enums;

/// <summary>
/// Motivo de fin de una partida
/// </summary>
public enum MatchEndReason
{
    Win = 0,
    Draw = 1,
    Abandoned = 2,
    Timeout = 3
}
