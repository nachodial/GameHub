namespace GameHub.Domain.Matches;

using GameHub.Domain.Enums;

public sealed record MatchResult
{
    public MatchEndReason Reason { get; }
    public IReadOnlyList<int> WinnerSeats { get; }

    public MatchResult(MatchEndReason reason, IReadOnlyList<int> winnerSeats)
    {
        if (reason == MatchEndReason.Draw && winnerSeats.Count != 0)
            throw new ArgumentException("Un empate no tiene ganadores.", nameof(winnerSeats));
        if (reason == MatchEndReason.Win && winnerSeats.Count == 0)
            throw new ArgumentException("Una victoria requiere un ganador.", nameof(winnerSeats));
        if (winnerSeats.Any(seat => seat < 1) || winnerSeats.Distinct().Count() != winnerSeats.Count)
            throw new ArgumentException("Los asientos ganadores deben ser positivos y únicos.", nameof(winnerSeats));

        Reason = reason;
        WinnerSeats = Array.AsReadOnly(winnerSeats.ToArray());
    }

    public bool Equals(MatchResult? other)
        => other is not null && Reason == other.Reason && WinnerSeats.SequenceEqual(other.WinnerSeats);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Reason);
        foreach (var seat in WinnerSeats)
            hash.Add(seat);
        return hash.ToHashCode();
    }
}
