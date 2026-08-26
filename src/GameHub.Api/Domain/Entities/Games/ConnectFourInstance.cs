using Api.Enums;

public class ConnectFourInstance
{
    public int MatchId { get; set; }              // PK = FK, relación 1:1
    public Match Match { get; set; } = default!;
    public int[][] BoardState { get; set; } = [];
    public PlayerColor Turn { get; set; }
    public PlayerColor? Winner { get; set; }
}