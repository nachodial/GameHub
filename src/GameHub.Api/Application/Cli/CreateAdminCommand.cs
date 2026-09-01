namespace GameHub.Application.Cli;

using GameHub.Application.Common.interfaces;
using GameHub.Infrastructure.Extensions;
using Serilog;

//ejemplo: dotnet run -- --cmd:create-admin email=admin@gamehub.com password=SecurePassword123 retries=5 --dry-run
public class CreateAdminCommand : ICliCommand
{
    public string CommandName => "create-admin";

    public async Task ExecuteAsync(CliArguments args)
    {
        // 1. Get typed values safely with default fallbacks
        string email = args.Get<string>("email", "default@gamehub.com")!;
        string password = args.Get<string>("password")!;
        int maxRetries = args.Get<int>("retries", 3); // Automatically converted 

        // 2. Safely capture boolean modifier flags
        bool isDryRun = args.HasFlag("dry-run");

        if (string.IsNullOrEmpty(password))
        {
            Log.Error("The 'password' parameter is mandatory.");
            return;
        }

        if (isDryRun)
        {
            Log.Warning("[DRY RUN] Simulation: Would create user {Email} with max retries {Retries}", email, maxRetries);
            return;
        }

        Log.Information("Creating real administrative user: {Email}", email);
        // Your database logic here...
        await Task.Delay(1000);
        await Task.CompletedTask;
    }
}
