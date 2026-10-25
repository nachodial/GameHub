using System;

namespace GameHub.Application.Common.Interfaces;

public interface IMatchGroupManager
{
    Task RemoveUserFromMatchAsync(int userId, int matchId);
}
