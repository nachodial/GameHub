namespace GameHub.Domain.Entities.Games;

using GameHub.Domain.Enums.Games;

public class ConnectFourInstance
{
    public int MatchId { get; set; }              // PK = FK, relación 1:1
    public Match Match { get; set; } = default!;
    public int[][] BoardState { get; set; } = [];
    public PlayerColor Turn { get; set; }
    public PlayerColor? Winner { get; set; }

    public uint Version { get; set; }
}

/*

R R R R 0 0 0
0 0 0 0 0 0 0
0 0 0 0 0 0 0
0 0 0 0 0 0 0
0 0 0 0 0 0 0
0 0 0 0 0 0 0

[0,0] [1,0] [2,0] [3,0]  
*/