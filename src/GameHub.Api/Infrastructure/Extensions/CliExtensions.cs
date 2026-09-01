namespace GameHub.Infrastructure.Extensions;

using System.Reflection;
using GameHub.Application.Common.interfaces;
using Serilog;


public static class CliExtensions
{
    /// <summary>
    /// Uses Reflection to automatically register all classes implementing ICliCommand.
    /// </summary>
    public static IServiceCollection AddCliCommands(this IServiceCollection services)
    {
        var commandType = typeof(ICliCommand);

        // Scan the assembly where Program is located for concrete implementations
        var assemblies = Assembly.GetExecutingAssembly().GetTypes()
            .Where(t => commandType.IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var type in assemblies)
        {
            services.AddTransient(commandType, type);
        }

        return services;
    }

    /// <summary>
    /// Intercepts incoming args, runs matching commands, and returns true if a command was handled.
    /// If a CLI execution occurs, handle it and terminate execution early.
    /// </summary>
    public static async Task<bool> HandleCliCommandsAsync(this WebApplication app, string[] args)
    {
        if (args.Length == 0 || !args[0].StartsWith("--cmd:", StringComparison.OrdinalIgnoreCase))
        {
            return false; // No command detected, proceed to boot up the web server
        }

        string targetCommand = args[0].Replace("--cmd:", "", StringComparison.OrdinalIgnoreCase).ToLower();
        Log.Information("Executing isolated CLI command: {Command}", targetCommand);

        // Resolve all registered commands from the clean DI container
        var commands = app.Services.GetServices<ICliCommand>();
        var commandExecutor = commands.FirstOrDefault(c => c.CommandName.Equals(targetCommand, StringComparison.OrdinalIgnoreCase));

        if (commandExecutor != null)
        {
            try
            {
                var parsedArgs = new CliArguments(args);
                await commandExecutor.ExecuteAsync(parsedArgs);
            }
            catch (Exception ex)
            {
                Log.Fatal(ex, "Critical failure during CLI command execution: {Command}", targetCommand);
            }
            finally
            {
                await Log.CloseAndFlushAsync();
            }
        }
        else
        {
            Log.Warning("No matching command implementation discovered for: {Command}", targetCommand);
        }

        return true; // A command intent was detected and finalized
    }
}

public class CliArguments
{
    private readonly Dictionary<string, string> _parameters = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _flags = new(StringComparer.OrdinalIgnoreCase);

    public CliArguments(string[] args)
    {
        // Skip the first argument as it is always the command name (--cmd:xyz)
        foreach (var arg in args.Skip(1))
        {
            if (arg.StartsWith("--"))
            {
                // It's a standalone flag like --dry-run
                _flags.Add(arg[2..]); // Stores "dry-run"
            }
            else if (arg.Contains('='))
            {
                // It's a named key=value pair like email=admin@gamehub.com
                var parts = arg.Split('=', 2);
                _parameters[parts[0]] = parts[1];
            }
        }
    }

    /// <summary>
    /// Gets a named argument or returns a default fallback value.
    /// </summary>
    public T? Get<T>(string key, T? defaultValue = default)
    {
        if (!_parameters.TryGetValue(key, out var rawValue))
        {
            return defaultValue;
        }

        try
        {
            // Safely converts the string to typed types (string, int, bool, Guid, etc.)
            return (T)Convert.ChangeType(rawValue, typeof(T));
        }
        catch
        {
            Log.Warning("Could not parse CLI argument '{Key}' with value '{Value}' to type {Type}", key, rawValue, typeof(T).Name);
            return defaultValue;
        }
    }

    /// <summary>
    /// Checks if a boolean modifier flag like --dry-run is present.
    /// </summary>
    public bool HasFlag(string flagName)
    {
        return _flags.Contains(flagName);
    }
}