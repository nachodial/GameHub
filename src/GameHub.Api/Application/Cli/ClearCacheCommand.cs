namespace GameHub.Application.Cli;

using GameHub.Application.Common.interfaces;
using GameHub.Infrastructure.Extensions;
using Serilog;

public class ClearCacheCommand : ICliCommand
{
    // The prefix key that triggers this command
    public string CommandName => "clear-cache";

    // Inject whatever application service you need
    // private readonly ICacheService _cacheService;
    // public ClearCacheCommand(ICacheService cacheService) => _cacheService = cacheService;

    public async Task ExecuteAsync(CliArguments args)
    {
        Log.Information("Starting cache evacuation pipeline...");
        // await _cacheService.ClearAllAsync();
        await Task.Delay(500); // Simulating work
        Log.Information("Cache successfully wiped.");
    }
}