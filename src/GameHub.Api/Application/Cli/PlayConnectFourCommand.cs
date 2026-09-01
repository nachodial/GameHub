namespace GameHub.Application.Cli;

using GameHub.Application.Common.interfaces;
using GameHub.Infrastructure.Extensions;
using Serilog;

public class PlayConnectFourCommand : ICliCommand
{
    public string CommandName => "play:connect-four";

    public async Task ExecuteAsync(CliArguments args)
    {
        // args contains all system arguments. 
        // e.g., dotnet run -- --cmd:create-admin admin@gamehub.com Password123
        if (args.Length < 4)
        {
            Log.Error("Missing arguments. Usage: --cmd:create-admin [email] [password]");
            return;
        }

        string email = args[2];
        string password = args[3];

        Log.Information("Creating administrative user for {Email}...", email);
        // Direct database or service logic here
        await Task.Delay(1000);

        Log.Information("Admin user {Email} created successfully.", email);
    }
}
