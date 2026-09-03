namespace GameHub.Application.GameEngines.ConnectFour.Services;

using GameHub.Application.GameEngines.ConnectFour.DTOs;
using GameHub.Domain.Entities.Games;
using GameHub.Domain.Enums.Games;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

public class ConnectFourService(AppDbContext context)
{
    public async Task<ConnectFourMoveResult> PlacePieceAsync(int matchId, int column, PlayerColor color, CancellationToken ct)
    {
        var state = await context.Set<ConnectFourInstance>().FirstAsync(c => c.MatchId == matchId, ct);

        var result = ConnectFourEngine.TryPlacePiece(state, column, color);
        if (result.Success)
            await context.SaveChangesAsync(ct);

        return result;
    }
}