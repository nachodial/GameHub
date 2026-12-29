namespace GameHub.Application.Realtime;

using GameHub.Domain.Entities;
using GameHub.Domain.Enums;
using Microsoft.Extensions.Options;

public sealed class DisconnectOptions
{
    public TimeSpan CheckInterval { get; init; } = TimeSpan.FromSeconds(10);
    public TimeSpan Pending { get; init; } = TimeSpan.FromMinutes(2);
    public TimeSpan Started { get; init; } = TimeSpan.FromMinutes(1);
}

public sealed record MatchReconnectStatus(double GracePeriodMs, double? RemainingMs);

public enum ConnectionChange { Unchanged, Reconnected, Expired }

// Una sola instancia de API. La presencia pertenece al asiento ocupado en una fase
// concreta. Cambiar de fase o volver a ingresar crea un plazo independiente.
public sealed class MatchPresence(TimeProvider clock, IOptions<DisconnectOptions> options)
{
    private sealed class PlayerPresence(DateTimeOffset deadline)
    {
        public HashSet<string> Connections { get; } = [];
        public DateTimeOffset? Deadline { get; set; } = deadline;
        public bool WasConnected { get; set; }
    }

    private sealed class Room(MatchStatus status)
    {
        public MatchStatus Status { get; } = status;
        public Dictionary<int, PlayerPresence> Players { get; } = [];
    }

    private readonly Lock _gate = new();
    private readonly Dictionary<int, Room> _rooms = [];

    private DateTimeOffset Deadline(MatchStatus status)
        => clock.GetUtcNow() + (status == MatchStatus.Pending ? options.Value.Pending : options.Value.Started);

    public void Remove(int matchId)
    {
        lock (_gate)
            _rooms.Remove(matchId);
    }

    public void Update(Match match)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(match.Id, out var room) || room.Status != match.Status)
                _rooms[match.Id] = room = new Room(match.Status);

            var current = match.Participants.Where(p => p.IsPlayer && !p.HasAbandoned).Select(p => p.Id).ToHashSet();
            foreach (var id in room.Players.Keys.Where(id => !current.Contains(id)).ToArray())
                room.Players.Remove(id);

            var deadline = Deadline(match.Status);
            foreach (var id in current)
                room.Players.TryAdd(id, new PlayerPresence(deadline));
        }
    }

    public ConnectionChange Connect(int matchId, int participantId, MatchStatus phase, string connectionId)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(matchId, out var room) || room.Status != phase ||
                !room.Players.TryGetValue(participantId, out var player))
                return ConnectionChange.Expired;

            // En espera la plaza sigue disponible para su titular hasta que se procese la salida.
            if (phase == MatchStatus.Started && player.Deadline <= clock.GetUtcNow())
                return ConnectionChange.Expired;

            var returning = player.WasConnected && player.Connections.Count == 0;
            player.Connections.Add(connectionId);
            player.WasConnected = true;
            player.Deadline = null;
            return returning ? ConnectionChange.Reconnected : ConnectionChange.Unchanged;
        }
    }

    public bool Disconnect(int matchId, int participantId, string connectionId)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(matchId, out var room) ||
                !room.Players.TryGetValue(participantId, out var player) ||
                !player.Connections.Remove(connectionId) || player.Connections.Count > 0)
                return false;

            player.Deadline = Deadline(room.Status);
            return true;
        }
    }

    public MatchReconnectStatus? GetReconnectStatus(int matchId, int participantId)
    {
        lock (_gate)
        {
            if (!_rooms.TryGetValue(matchId, out var room) || room.Status != MatchStatus.Started ||
                !room.Players.TryGetValue(participantId, out var player))
                return null;

            var remainingMs = player.Deadline is { } deadline
                ? Math.Max(0, (deadline - clock.GetUtcNow()).TotalMilliseconds)
                : (double?)null;
            return new MatchReconnectStatus(options.Value.Started.TotalMilliseconds, remainingMs);
        }
    }

    public int[] GetDueMatchIds()
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            return _rooms.Where(pair => Due(pair.Value, now)).Select(pair => pair.Key).ToArray();
        }
    }

    private static bool Due(Room room, DateTimeOffset now)
    {
        var players = room.Players.Values;
        if (!players.Any(player => player.Deadline <= now))
            return false;

        // Sin nadie en el tablero esperamos al último plazo antes de cancelar.
        return room.Status == MatchStatus.Pending || players.Any(player => player.Deadline is null)
            || players.All(player => player.Deadline <= now);
    }

    // Revalidar bajo el bloqueo de la partida antes de aplicar un vencimiento.
    public Participant[] GetExpiredPlayers(Match match)
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            if (!_rooms.TryGetValue(match.Id, out var room) || room.Status != match.Status || !Due(room, now))
                return [];

            return match.Participants
                .Where(p => p.IsPlayer && !p.HasAbandoned && room.Players.TryGetValue(p.Id, out var player)
                    && player.Deadline <= now)
                .OrderBy(p => room.Players[p.Id].Deadline)
                .ThenBy(p => p.Id)
                .ToArray();
        }
    }
}
