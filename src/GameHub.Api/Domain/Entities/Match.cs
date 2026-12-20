namespace GameHub.Domain.Entities;

using GameHub.Domain.Enums;
using GameHub.Domain.Matches;

public sealed class Match
{
    private readonly List<Participant> _participants = [];
    private readonly List<MatchConfiguration> _configurations = [];
    private int[] _winnerSeats = [];
    private Participant? _owner;

    private Match()
    {
        Participants = _participants.AsReadOnly();
        Configurations = _configurations.AsReadOnly();
    }

    public int Id { get; private set; }
    public int GameId { get; private set; }
    public string GameModule { get; private set; } = "";
    public int GameVersion { get; private set; }
    public int EngineVersion { get; private set; }
    public int MinPlayers { get; private set; }
    public int? MaxPlayers { get; private set; }
    public TimeSpan? MaxDuration { get; private set; }
    public Game Game { get; private set; } = null!;
    public bool IsCustomMatch { get; private set; }
    public int? CreatorUserId { get; private set; }
    public int? OwnerId { get; private set; }
    public Participant? Owner => _owner ?? _participants.FirstOrDefault(player =>
        OwnerId.HasValue ? player.Id == OwnerId : player.UserId == CreatorUserId);
    public IReadOnlyCollection<Participant> Participants { get; }
    public IReadOnlyCollection<MatchConfiguration> Configurations { get; }
    public MatchStatus Status { get; private set; } = MatchStatus.Pending;
    public MatchVisibility Visibility { get; private set; }
    public string? JoinCode { get; private set; }
    public string? PasswordHash { get; private set; }
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;
    public DateTime? EndedAt { get; private set; }
    public int Revision { get; private set; }
    public MatchEndReason? EndReason { get; private set; }
    public int[] WinnerSeats => [.. _winnerSeats];

    public bool IsPending => Status == MatchStatus.Pending;
    public bool IsStarted => Status == MatchStatus.Started;
    public bool IsClosed => Status is MatchStatus.Finished or MatchStatus.Canceled;
    public bool IsFull => MaxPlayers is int maximum && PlayerCount >= maximum;

    private int PlayerCount => _participants.Count(participant => participant.IsPlayer);

    public static Match? TryCreateCustom(
        Game game, User creator, IMatchSeatRules seatRules,
        MatchVisibility visibility = MatchVisibility.Public,
        int? requestedSeat = null, string? passwordHash = null,
        IEnumerable<(GameConfiguration Setting, string Value)>? configurations = null)
    {
        if (visibility is not (MatchVisibility.Public or MatchVisibility.Private))
            throw new ArgumentOutOfRangeException(nameof(visibility));
        if (visibility == MatchVisibility.Private && string.IsNullOrWhiteSpace(passwordHash))
            throw new ArgumentException("Una partida privada requiere contraseña.", nameof(passwordHash));
        if (game.MinPlayers < 1 || game.MinPlayers > game.MaxPlayers)
            throw new ArgumentException("Los límites de jugadores son inválidos.", nameof(game));

        var match = new Match
        {
            Game = game,
            GameId = game.Id,
            GameModule = game.GameModule,
            GameVersion = game.Version,
            EngineVersion = game.EngineVersion,
            MinPlayers = game.MinPlayers,
            MaxPlayers = game.MaxPlayers,
            MaxDuration = game.MaxDuration,
            IsCustomMatch = true,
            CreatorUserId = creator.Id,
            Visibility = visibility,
            PasswordHash = visibility == MatchVisibility.Private ? passwordHash : null,
            JoinCode = Guid.NewGuid().ToString("N")
        };

        foreach (var (setting, value) in configurations ?? [])
        {
            if (setting.GameId != game.Id || setting.Configuration.Scope != ConfigurationScope.Match
                || match._configurations.Any(item => item.GameConfigurationId == setting.Id))
                throw new ArgumentException("Configuración inválida o repetida.", nameof(configurations));

            match._configurations.Add(new MatchConfiguration(match, setting, value));
        }
        return match.AddPlayer(creator, seatRules, requestedSeat) is null ? null : match;
    }

    // El id del participante se genera al insertar la sala y su creador.
    public void LinkInitialOwner()
    {
        if (!IsPending || OwnerId.HasValue || Owner is not { IsPlayer: true, Id: > 0 } creator)
            throw new InvalidOperationException("No se puede vincular al dueño inicial.");

        _owner = creator;
        OwnerId = creator.Id;
    }

    public bool IsOwner(int userId) => Owner is { IsPlayer: true } owner && owner.UserId == userId;

    public Participant? AddPlayer(User user, IMatchSeatRules seatRules, int? requestedSeat = null)
    {
        if (!IsPending || IsFull || _participants.Any(player => player.UserId == user.Id))
            return null;

        var seat = requestedSeat ?? seatRules.GetNextAvailableSeat(this);
        if (seat is null or < 1 || _participants.Any(player => player.Seat == seat)
            || !seatRules.IsSeatAvailable(this, seat.Value))
            return null;

        var player = new Participant(this, user, seat.Value);
        _participants.Add(player);
        return player;
    }

    public void RemoveParticipant(Participant participant)
    {
        if (IsClosed || (IsStarted && participant.IsPlayer))
            throw new InvalidOperationException("No se puede quitar al participante en este estado.");

        var wasOwner = Owner == participant;
        if (!_participants.Remove(participant))
            throw new InvalidOperationException("El participante no pertenece a esta partida.");
        if (!wasOwner)
            return;

        // Las altas se serializan por sala. El id conserva el orden de ingreso.
        _owner = _participants.Where(player => player.IsPlayer).MinBy(player => player.Id);
        OwnerId = _owner?.Id;
        if (_owner is null)
            CancelMatch();
        else
            JoinCode = Guid.NewGuid().ToString("N");
    }

    public bool CanStart()
    {
        if (!IsPending || PlayerCount < MinPlayers || PlayerCount > MaxPlayers)
            return false;

        var occupiedSeats = new HashSet<int>();
        foreach (var player in _participants.Where(participant => participant.IsPlayer))
        {
            if (player.Seat is not int seat || seat < 1 || !occupiedSeats.Add(seat))
                return false;
        }
        return true;
    }

    public void MarkStarted()
    {
        if (!CanStart())
            throw new InvalidOperationException("La partida no está lista para iniciar.");

        Status = MatchStatus.Started;
        Revision = 1;
        JoinCode = null;
    }

    public void RecordAbandonment(Participant player)
    {
        if (!IsStarted || !_participants.Contains(player))
            throw new InvalidOperationException("El jugador no participa en una partida en curso.");

        player.MarkAbandoned();
    }

    public void ApplyGameChange(MatchResult? result)
    {
        if (!IsStarted)
            throw new InvalidOperationException("La partida no está en curso.");

        if (result is not null)
        {
            foreach (var seat in result.WinnerSeats)
            {
                if (!_participants.Any(player => player.IsPlayer && player.Seat == seat))
                    throw new InvalidOperationException("El asiento ganador no pertenece a un jugador.");
            }

            Status = MatchStatus.Finished;
            EndedAt = DateTime.UtcNow;
            EndReason = result.Reason;
            _winnerSeats = [.. result.WinnerSeats];
        }
        Revision++;
    }

    public void CancelMatch()
    {
        if (IsClosed)
            throw new InvalidOperationException("La partida ya está cerrada.");

        if (IsStarted)
            Revision++;

        Status = MatchStatus.Canceled;
        EndedAt = DateTime.UtcNow;
        JoinCode = null;
    }
}
