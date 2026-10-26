using System;
using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Entities;

namespace GameHub.Application.Matches.Mappers;

public class MatchMapper
{
    /// <summary>
    /// Mapea una partida. El <c>JoinCode</c> es un secreto de invitación: sólo debe
    /// exponerse a participantes o administradores.
    /// </summary>
    public static MatchResponse ToResponse(Match match, bool includeJoinCode = false)
    {
        return new MatchResponse(
            match.Id,
            match.GameId,
            match.Game?.GameModule ?? string.Empty,
            match.OwnerId,
            match.IsCustomMatch,
            match.Status,
            match.Visibility,
            includeJoinCode ? match.JoinCode : null,
            match.CreatedAt,
            match.EndedAt,
            match.Participants
                .OrderBy(p => p.Type)
                .ThenBy(p => p.Seat)
                .Select(p => new ParticipantResponse(
                    p.Id,
                    p.UserId,
                    p.User?.Nickname ?? $"U-{p.UserId}",
                    p.User?.Avatar,
                    p.Seat,
                    p.Type))
                .ToList(),
            match.Configurations
                .OrderBy(mc => mc.GameConfiguration.Configuration.Order)
                .ThenBy(mc => mc.GameConfiguration.Configuration.Name)
                .Select(mc => new MatchConfigurationResponse(
                    mc.Id,
                    mc.GameConfigurationId,
                    mc.GameConfiguration.ConfigId,
                    mc.GameConfiguration.Configuration.Name,
                    mc.Value))
                .ToList());
    }
}
