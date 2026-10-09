using System;
using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Entities;

namespace GameHub.Application.Matches.Mappers;

public class MatchMapper
{
    public static MatchResponse ToResponse(Match match)
    {
        return new MatchResponse(
            match.Id,
            match.GameId,
            match.OwnerId,
            match.IsCustomMatch,
            match.Status,
            match.Visibility,
            match.JoinCode,
            match.CreatedAt,
            match.EndedAt,
            match.Participants
                .OrderBy(p => p.Type)
                .ThenBy(p => p.Seat)
                .Select(p => new ParticipantResponse(
                    p.Id,
                    p.UserId,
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
