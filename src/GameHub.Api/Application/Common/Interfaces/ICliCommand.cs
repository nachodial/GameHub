using GameHub.Infrastructure.Extensions;

namespace GameHub.Application.Common.interfaces;

public interface ICliCommand
{
    // The prefix key that triggers this command
    string CommandName { get; }
    Task ExecuteAsync(CliArguments args);
}