using GameHub.Application.Matches.DTOs;
using GameHub.Domain.Entities;

namespace GameHub.Application.Matches.Mappers;

public static class MatchMapper
{
    public static MatchResponse ToResponse(Match match, int userId)
    {
        var isPlayer = match.Participants.Any(player => player.UserId == userId && player.IsPlayer
            && (match.IsClosed || !player.HasAbandoned));
        var canInvite = match.IsPending && match.IsOwner(userId);
        return new MatchResponse(
            match.Id,
            match.GameId,
            match.GameModule,
            match.GameVersion,
            match.EngineVersion,
            match.MinPlayers,
            match.MaxPlayers,
            match.MaxDuration,
            match.OwnerId,
            match.CreatorUserId,
            isPlayer ? match.Revision : null,
            match.EndReason,
            match.WinnerSeats,
            match.IsCustomMatch,
            match.Status,
            match.Visibility,
            canInvite ? match.JoinCode : null,
            match.CreatedAt,
            match.EndedAt,
            match.Participants
                .OrderBy(participant => participant.Type)
                .ThenBy(participant => participant.Seat)
                .Select(participant => new ParticipantResponse(
                    participant.Id,
                    participant.UserId,
                    participant.User?.Nickname ?? $"U-{participant.UserId}",
                    participant.User?.Avatar,
                    participant.Seat,
                    participant.Type,
                    participant.AbandonedAt))
                .ToList(),
            match.Configurations
                .OrderBy(setting => setting.Order)
                .ThenBy(setting => setting.Name)
                .Select(setting => new MatchConfigurationResponse(
                    setting.Id,
                    setting.GameConfigurationId,
                    setting.ConfigId,
                    setting.Name,
                    setting.Value,
                    setting.DisplayName,
                    setting.DataType,
                    setting.Order,
                    setting.OptionName,
                    setting.OptionDisplayName))
                .ToList());
    }
}
