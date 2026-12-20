using System.Text.Json;
using GameHub.Domain.Entities;

namespace GameHub.Application.Common.Interfaces;

public interface IGameActionHandler
{
    Task HandleActionAsync(Match match, int userId, string connectionId, string actionType, JsonElement payload, CancellationToken ct);
}