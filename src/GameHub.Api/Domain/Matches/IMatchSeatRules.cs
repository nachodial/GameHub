namespace GameHub.Domain.Matches;

using GameHub.Domain.Entities;

public interface IMatchSeatRules
{
    bool IsSeatAvailable(Match match, int seat);
    int? GetNextAvailableSeat(Match match);
}
