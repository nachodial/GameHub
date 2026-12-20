namespace GameHub.Infrastructure.RealTime;

using GameHub.Application.Matches.Services;
using GameHub.Application.Realtime;
using GameHub.Domain.Enums;
using GameHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

public sealed class MatchDisconnectWorker(
    IServiceScopeFactory scopes,
    MatchPresence presence,
    IOptions<DisconnectOptions> options,
    ILogger<MatchDisconnectWorker> logger) : BackgroundService
{
    public override async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var openMatches = await context.Matches.AsNoTracking().Include(match => match.Participants)
            .Where(match => match.Status == MatchStatus.Pending || match.Status == MatchStatus.Started)
            .ToListAsync(cancellationToken);

        foreach (var match in openMatches)
            presence.Update(match);

        await base.StartAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.CheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            foreach (var matchId in presence.GetDueMatchIds())
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    var lifecycle = scope.ServiceProvider.GetRequiredService<MatchLifecycleService>();
                    await lifecycle.ExpireDisconnectedAsync(matchId, stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Error procesando desconexiones de la partida {MatchId}", matchId);
                }
            }
        }
    }
}
