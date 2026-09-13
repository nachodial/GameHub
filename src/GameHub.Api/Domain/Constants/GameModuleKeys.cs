namespace GameHub.Domain.Constants;

public static class GameModuleKeys
{
    public const string ConnectFour = "connect-four";
    public const string Chess = "chess";
    public const string TicTacToe = "tic-tac-toe";

    // Lista útil para validaciones en la API (ej. al crear un Game en DB)
    public static readonly IReadOnlySet<string> All = new HashSet<string>
    {
        ConnectFour,
        Chess,
        TicTacToe
    };
}
