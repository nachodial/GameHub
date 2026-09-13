using GameHub.Infrastructure.Extensions;

namespace GameHub.Application.Common.Interfaces;

public interface ICliCommand
{
    // The prefix key that triggers this command
    string CommandName { get; }
    Task ExecuteAsync(CliArguments args);
}