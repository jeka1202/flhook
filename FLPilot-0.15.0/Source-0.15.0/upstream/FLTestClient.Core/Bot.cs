using System.Numerics;
using System.Text;

namespace FLTestClient;

/// <summary>State of a <see cref="Bot"/>.</summary>
public enum BotState
{
    /// <summary>Not started yet.</summary>
    Offline,
    /// <summary>DirectPlay connection in progress.</summary>
    Connecting,
    /// <summary>Connected, login in progress.</summary>
    LoggingIn,
    /// <summary>Logged in, character list requested.</summary>
    CharacterMenu,
    /// <summary>Character selected, waiting for CHARSELECTVERIFIED.</summary>
    Selecting,
    /// <summary>Docked at a base.</summary>
    InBase,
    /// <summary>Launch into space in progress.</summary>
    Launching,
    /// <summary>In space.</summary>
    InSpace,
    /// <summary>System switch through a jump gate or jump hole in progress (SYSTEM_SWITCH_OUT to JUMPINCOMPLETE).</summary>
    Jumping,
    /// <summary>Disconnected cleanly.</summary>
    Disconnected,
    /// <summary>Connection rejected or dropped by the server.</summary>
    Failed,
}

/// <summary>A character from the character list (FLPACKET_SERVER_CHARACTERINFO).</summary>
/// <param name="Id">CHARACTER_ID, the character's file name (e.g. <c>09-234edf23.fl</c>).</param>
/// <param name="Name">Character name.</param>
/// <param name="Ship">Ship archetype (hash).</param>
/// <param name="Money">Money.</param>
/// <param name="System">System ID (hash) where the character was saved.</param>
/// <param name="Base">Base ID (hash); 0 = saved in space.</param>
/// <param name="Location">Room ID (hash) or 0.</param>
/// <param name="Rank">Rank.</param>
/// <param name="Equipment">Equipment of the ship as the server sent it.</param>
public sealed record CharacterEntry(string Id, string Name, uint Ship, uint Money, uint System, uint Base, uint Location, uint Rank,
    IReadOnlyList<EquipmentEntry> Equipment);

/// <summary>One piece of equipment of a character (FRpcServerEquipRecord in CHARACTERINFO).</summary>
/// <param name="Id">Sub-object ID of the equipment; FIREWEAPON names guns by it.</param>
/// <param name="Archetype">Nickname hash of the equipment archetype.</param>
/// <param name="Hardpoint">Hardpoint it is mounted on, empty for internal equipment.</param>
/// <param name="Mounted">Whether it is mounted (not cargo).</param>
public sealed record EquipmentEntry(ushort Id, uint Archetype, string Hardpoint, bool Mounted);

/// <summary>A received chat message.</summary>
/// <param name="From">Sender CHAT_ID (0x10000 = server/console, otherwise a client ID).</param>
/// <param name="To">Receiver CHAT_ID.</param>
/// <param name="Text">Plain text extracted from the RDL.</param>
/// <param name="TextColor">Colour 0xRRGGBB of the text or null; with FLHook it shows the chat channel.</param>
public sealed record ChatMessage(uint From, uint To, string Text, uint? TextColor = null);

/// <summary>Immutable state of a bot at one point in time, safe to read from any thread.</summary>
/// <param name="Index">Bot number.</param>
/// <param name="Name">Character name.</param>
/// <param name="Account">Account name.</param>
/// <param name="State">State.</param>
/// <param name="ClientId">Client ID on the server.</param>
/// <param name="SystemId">System ID (hash) or 0 if unknown.</param>
/// <param name="BaseId">Base ID (hash) or 0.</param>
/// <param name="ShipId">Object ID of the ship in space or 0.</param>
/// <param name="Cash">Money.</param>
/// <param name="PingMs">Last measured ping in ms or -1.</param>
/// <param name="UnknownPackets">Number of packets that could not be decoded.</param>
/// <param name="Position">Position in space.</param>
/// <param name="MiningStatus">Client-side mining route status.</param>
public sealed record BotSnapshot(int Index, string Name, string Account, BotState State, uint ClientId, uint SystemId,
    uint BaseId, uint ShipId, uint Cash, int PingMs, int UnknownPackets, Vector3 Position, string MiningStatus = "")
{
    /// <summary>Current field display for the pilot, if active.</summary>
    public RockInspectionSnapshot? RockField {get;init;}
    /// <summary>Recent nearby cargo spawns received by this client, independent of mining mode.</summary>
    public IReadOnlyList<ServerCargo> Cargo {get;init;}=Array.Empty<ServerCargo>();
}

/// <summary>How a bot moves while it is in space.</summary>
public enum MovementPattern
{
    /// <summary>Stays at the launch point.</summary>
    Stationary,
    /// <summary>Flies a horizontal circle that starts at the launch point.</summary>
    Circle,
}

/// <summary>Settings shared by all bots of a session.</summary>
/// <remarks>
/// The behaviour settings (movement, session cycle, chat script) are read on every tick and may be changed
/// while the bots are running; simple value assignments are safe across threads here.
/// </remarks>
public sealed class BotOptions
{
    /// <summary>Existing stock client account, populated only by the explicit local mode.</summary>
    public NativeAccount? NativeProfile { get; set; }

    /// <summary>Permit creation only after loading the server profile.</summary>
    public bool AllowRegistration { get; set; }
    /// <summary>Local directory for persistent pilot identity checks.</summary>
    public string? ProfileDirectory { get; set; }
    /// <summary>Server address. FLServer does not bind to 127.0.0.1, so use the LAN address.</summary>
    public string Host { get; set; } = "";

    /// <summary>UDP port of the server.</summary>
    public int Port { get; set; } = 2302;

    /// <summary>Session password of the server or empty.</summary>
    public string Password { get; set; } = "";

    /// <summary>Account prefix; bot n uses the account <c>{prefix}-{n:D3}</c>.</summary>
    public string AccountPrefix { get; set; } = "fltest";

    /// <summary>Character prefix; bot n is called <c>{prefix}{n:D2}</c>.</summary>
    public string NamePrefix { get; set; } = "TestBot";

    /// <summary>Faction for new characters (<c>[Faction]</c> in newcharacter.ini).</summary>
    public string Faction { get; set; } = "new_player";

    /// <summary>Start base for new characters.</summary>
    public string Base { get; set; } = "li01_01_base";

    /// <summary>Ship package for new characters (<c>[Package]</c>).</summary>
    public string Package { get; set; } = "ge_fighter";

    /// <summary>Pilot for new characters (<c>[Pilot]</c>).</summary>
    public string Pilot { get; set; } = "trent";

    /// <summary>Launch automatically 3 s after every docking.</summary>
    public bool AutoLaunch { get; set; }

    /// <summary>Interval of the position updates in space, in seconds.</summary>
    public double UpdateInterval { get; set; } = 0.5;

    /// <summary>Log every received packet.</summary>
    public bool Verbose { get; set; }

    /// <summary>Optional name lookup so the bot knows the system of a base after landing.</summary>
    public UniverseNames? Universe { get; set; }

    /// <summary>Guns and power plants from the server data; needed to fire guns (<see cref="Bot.Fire"/>).</summary>
    public WeaponData? Weapons { get; set; }

    /// <summary>Movement in space.</summary>
    public MovementPattern Movement { get; set; } = MovementPattern.Stationary;

    /// <summary>Radius of the circle flight in metres.</summary>
    public double CircleRadius { get; set; } = 600;

    /// <summary>Speed of the circle flight in metres per second (normal FL cruise is 300).</summary>
    public double CircleSpeed { get; set; } = 80;

    /// <summary>Log out and in again periodically (tests saving, disconnect delay and login load).</summary>
    public bool SessionCycle { get; set; }

    /// <summary>Shortest time online per cycle, in seconds.</summary>
    public double OnlineMinSeconds { get; set; } = 120;

    /// <summary>Longest time online per cycle, in seconds.</summary>
    public double OnlineMaxSeconds { get; set; } = 300;

    /// <summary>Time offline between two sessions, in seconds.</summary>
    public double OfflineSeconds { get; set; } = 30;

    /// <summary>Interval of the chat script in seconds; 0 switches it off.</summary>
    public double ChatIntervalSeconds { get; set; }

    /// <summary>Lines of the chat script; a random one is sent per interval (text or FLHook command).</summary>
    public IReadOnlyList<string> ChatLines { get; set; } = Array.Empty<string>();

    /// <summary>Accept group invitations automatically.</summary>
    public bool AutoJoinGroups { get; set; } = true;

    /// <summary>Answer players in chat with a random line of <see cref="ChatReplyLines"/>.</summary>
    public bool ChatReplies { get; set; } = true;

    /// <summary>
    /// Chance in percent to answer a local or system message that does not mention the bot. Private and group
    /// messages and mentions are always answered; the chance keeps a crowd of bots from all talking at once.
    /// </summary>
    public int ChannelReplyPercent { get; set; } = 30;

    /// <summary>Answers to pick from; <c>{name}</c> stands for the sender.</summary>
    public IReadOnlyList<string> ChatReplyLines { get; set; } = DefaultReplyLines;

    /// <summary>Answers used unless others are configured.</summary>
    public static IReadOnlyList<string> DefaultReplyLines { get; } = new[]
    {
        "Hello {name}!",
        "Copy that, {name}.",
        "Sorry, I am only a test bot.",
        "Anyone seen a cheap load of Cardamine around here?",
        "Watch out, Rheinland patrol ahead.",
        "My shields are at 100 %, how about yours?",
        "Trade lane is clear.",
        "Does anybody know the way to Manhattan?",
        "Beep boop.",
        "Interesting, tell me more, {name}.",
        "I will be right back, docking first.",
        "Roger, {name}, standing by.",
    };

    /// <summary>One bot greets real players with a private message when they log in.</summary>
    public bool GreetPlayers { get; set; }

    /// <summary>Average time between two random private messages to real players, in seconds; 0 = off.</summary>
    public double ApproachIntervalSeconds { get; set; }

    /// <summary>The bot that contacts a player also invites the player to its group.</summary>
    public bool InvitePlayers { get; set; }

    /// <summary>Lines for greetings and random contacts; <c>{name}</c> stands for the player.</summary>
    public IReadOnlyList<string> ContactLines { get; set; } = DefaultContactLines;

    /// <summary>Contact lines used unless others are configured.</summary>
    public static IReadOnlyList<string> DefaultContactLines { get; } = new[]
    {
        "Hi {name}, good to see you!",
        "Hey {name}, anything going on around here?",
        "{name}, do you know a good trade route?",
        "Greetings {name}, need a wingman?",
        "Hello {name}, I am a test bot. Say something!",
    };
}

/// <summary>
/// A simulated player without graphics that speaks the real network protocol.
/// </summary>
/// <remarks>
/// <para>The flow follows the original client (login_mgr, menu_universe_base, space_state):
/// connect, CONNECTRESPONSE, LOGIN, LOGINRESPONSE, REQUESTCHARINFO, CHARACTERINFO, optionally CREATENEWCHAR,
/// SELECTCHARACTER, CHARSELECTVERIFIED, ENTERBASE; to launch EXITBASE, REQUESTCREATESHIP,
/// REQUESTCREATESHIPRESP, REQUESTLAUNCH, LAUNCH, LAUNCHCOMPLETE; a system switch is SYSTEM_SWITCH_OUT,
/// SYSTEM_SWITCH_OUT_COMPLETE, SYSTEM_SWITCH_IN, JUMPINCOMPLETE.</para>
/// <para>The class is not thread-safe: all methods must run on the same thread, normally the network thread
/// of <see cref="BotManager"/>. Other threads use <see cref="Snapshot"/>.</para>
/// </remarks>
public sealed partial class Bot : IDisposable
{
    private readonly BotOptions opt;
    private DPlayConnection? net;
    private Quaternion orientation = Quaternion.Identity;
    private bool createAttempted;
    private double checkAt;
    private int checks;
    private bool stopping;
    private CharacterEntry? selected;
    private bool launchWanted;
    private readonly TimeProvider clock;
    private readonly long started;
    private double lastPing, lastUpdate, spaceStart;
    private double launchAt = -1;
    private double reconnectAt = -1;
    private int loginRetries;
    private bool pingOutstanding;
    private readonly Random random;
    private double cycleLogoutAt = -1;
    private double respawnAt = -1;
    private double nextChatAt = -1;
    private double joinAt = -1, inviteExpires = -1;
    private uint joinInviter;
    private double replyAt = -1;
    private double nextReplyAllowedAt;
    private uint replyTarget;
    private string replyText = "";
    private readonly Dictionary<uint, string> players = new();
    private Task<IReadOnlyList<int>>? portSearch;
    private bool portSearchStarted;
    private double connectStartedAt;
    private Vector3 circleCenter, circleU, circleV, departureDirection;
    private double circleRadius, circleAngle, lastMoveTime, departureLeft;
    // Last position of every object the server forwarded an UPDATEOBJECT for (other players' ships).
    private readonly Dictionary<uint, Vector3> knownObjects = new();
    // Firing: mounted guns of the current ship, the power plant, the energy model and the pending work.
    private readonly List<(ushort Id, string Hardpoint, GunInfo Gun)> guns = new();
    private PowerInfo? power;
    private double energy, lastEnergyTime, nextVolleyAt;
    private uint fireTarget;
    private int volleysLeft;
    private bool fireAtShield, rangeWarned;
    private readonly List<(double Due, uint Target, uint Munition, ushort SubObject)> pendingHits = new();
    // System switch: destination system, when the tunnel ends (SYSTEM_SWITCH_OUT_COMPLETE), when the jump-in
    // ends (JUMPINCOMPLETE) and since when the bot waits for SYSTEM_SWITCH_IN.
    private uint jumpDestination;
    private double switchOutAt = -1, jumpInAt = -1, switchInWaitSince = -1;
    private bool switchInWarned;

    /// <summary>Bot number; determines account and character name.</summary>
    public int Index { get; }

    /// <summary>Account name, e.g. <c>fltest-001</c>.</summary>
    public string Account { get; }

    /// <summary>Character name, e.g. <c>TestBot01</c>.</summary>
    public string CharName { get; }

    /// <summary>Current state.</summary>
    public BotState State { get; private set; } = BotState.Offline;

    /// <summary>Client ID from CONNECTRESPONSE.</summary>
    public uint ClientId { get; private set; }

    /// <summary>Base ID (hash) of the current or last base.</summary>
    public uint BaseId { get; private set; }

    /// <summary>System ID (hash) or 0 if unknown.</summary>
    public uint SystemId { get; private set; }

    /// <summary>Room ID (hash) on the base or 0.</summary>
    public uint RoomId { get; private set; }

    /// <summary>Object ID of the own ship in space.</summary>
    public uint ShipId { get; private set; }

    /// <summary>Money from the character list or SETCASH.</summary>
    public uint Cash { get; private set; }

    /// <summary>Last ping round trip in milliseconds or -1.</summary>
    public int PingMs { get; private set; } = -1;

    /// <summary>Position in space (start point from LAUNCH; the bot does not fly).</summary>
    public Vector3 Position { get; private set; }

    /// <summary>Character list of the account from the last CHARACTERINFO.</summary>
    public List<CharacterEntry> Characters { get; } = new();

    /// <summary>Number of packets whose format the bot does not know.</summary>
    public int UnknownPackets { get; private set; }

    /// <summary>Log line of this bot (already translated, without timestamp).</summary>
    public event Action<Bot, LogLevel, string>? Logged;

    /// <summary>Received chat message.</summary>
    public event Action<Bot, ChatMessage>? ChatReceived;

    /// <summary>Creates a bot; it connects only when <see cref="Start"/> is called.</summary>
    /// <param name="index">Bot number.</param>
    /// <param name="options">Shared settings.</param>
    public Bot(int index, BotOptions options) : this(index, options, TimeProvider.System) { }

    internal Bot(int index,BotOptions options,TimeProvider time)
    {
        clock=time;
        started=clock.GetTimestamp();
        Index = index;
        opt = options;
        Account = options.NativeProfile?.Account ?? $"{options.AccountPrefix}-{index:D3}";
        CharName = options.NativeProfile?.Character ?? $"{options.NamePrefix}{index:D2}";
        // Different seed per bot so that cycles and chat lines do not run in lockstep.
        random = new Random(unchecked(index * 7919 + Environment.TickCount));
    }

    private double Now => clock.GetElapsedTime(started).TotalSeconds;

    /// <summary>Raises <see cref="Logged"/> with a translated text from <see cref="Texts"/>.</summary>
    /// <param name="level">Severity.</param>
    /// <param name="key">Text key, e.g. <c>Bot.Connecting</c>.</param>
    /// <param name="args">Values for the placeholders.</param>
    public void Log(LogLevel level, string key, params object?[] args) => Logged?.Invoke(this, level, Texts.Get(key, args));

    /// <summary>Creates a snapshot of the current state.</summary>
    /// <returns>Immutable copy for other threads.</returns>
    public BotSnapshot Snapshot() =>
        new(Index, CharName, Account, State, ClientId, SystemId, BaseId, ShipId, Cash, PingMs, UnknownPackets, Position, localStatus.Length>0 ? localStatus : MiningStatus){RockField=inspectionView,Cargo=RecentCargo()};

    /// <summary>(Re)connects. An existing connection is discarded.</summary>
    public void Start()
    {
        FinishComparison("переподключение");
        ResetMiningFlight();
        ResetLocalRocks();
        ClearTravel(false);
        ResetWorldContacts();
        net?.Dispose();
        net = new DPlayConnection();
        stopping = false;
        State = BotState.Connecting;
        createAttempted = false;
        ClearGroupInvite();
        replyAt = -1;
        portSearch = null;
        portSearchStarted = false;
        connectStartedAt = Now;
        players.Clear();
        Log(LogLevel.Info, "Bot.Connecting", opt.Host, opt.Port, "***" + Account[^4..]);
        net.Connect(opt.Host, opt.Port, opt.Password);
    }

    /// <summary>Disconnects cleanly; the server logs the player out normally.</summary>
    public void Stop()
    {
        CancelMapTravel();
        FinishComparison("отключение");
        ResetMiningFlight();
        ResetLocalRocks();
        ClearTravel(true);
        ResetWorldContacts();
        stopping = true;
        reconnectAt = -1;
        net?.Close();
        if (State != BotState.Failed)
            State = BotState.Disconnected;
    }

    /// <summary>Releases the DirectPlay connection.</summary>
    public void Dispose() => net?.Dispose();

    /// <summary>
    /// One tick: process network events, send the ping, run a scheduled launch and report the position in
    /// space. Should be called about 20 times per second.
    /// </summary>
    public void Tick()
    {
        if (net == null)
            return;
        if (reconnectAt >= 0 && Now >= reconnectAt)
        {
            reconnectAt = -1;
            Start();
            return;
        }
        while (net.Events.TryDequeue(out var ev))
            HandleNetEvent(ev);
        ReportPortSearch();

        double now = Now;
        if (net.Connected && !pingOutstanding && now - lastPing >= 1.0)
        {
            // CDPClient::DispatchMsgs: 1-byte ping (value 1) once per second.
            lastPing = now;
            pingOutstanding = net.Send(new byte[] { 1 });
        }

        if (State == BotState.CharacterMenu && createAttempted && now >= checkAt)
        {
            if (checks >= 2)
            {
                State = BotState.Failed;
                Logged?.Invoke(this, LogLevel.Error, "После двух проверок персонаж отсутствует. Проверьте журнал FLServer и параметры создания.");
            }
            else
            {
                checks++;
                checkAt = now + 3;
                Logged?.Invoke(this, LogLevel.Info, $"Проверка списка персонажей {checks}/2");
                Send(new PacketWriter(Ch.Client, ClientOp.RequestCharInfo));
            }
        }
        if (respawnAt >= 0 && now >= respawnAt)
        {
            // Respawn: request the character list again; the normal selection flow docks the bot at the base
            // the server put the dead character on.
            respawnAt = -1;
            Log(LogLevel.Event, "Bot.Respawn");
            State = BotState.CharacterMenu;
            Send(new PacketWriter(Ch.Client, ClientOp.RequestCharInfo));
        }

        if (State == BotState.InBase && launchAt >= 0 && now >= launchAt)
        {
            launchAt = -1;
            Launch();
        }

        CheckMiningState(now);
        TickMapTravel(now);
        TickComparison(now);
        if(!DefenceActive(now)) TickLocalRocks(now);
        if (State == BotState.InSpace && now - lastUpdate >= (inspectionField is null ? opt.UpdateInterval : Math.Min(.1,opt.UpdateInterval)))
        {
            lastUpdate = now;
            Move(now);
            if(lastMiningUpdate!=now)SendObjUpdate(now - spaceStart);
        }
        if (State == BotState.InSpace)
        {
            TickFiring(now);
            TickDefensiveFire(now);
        }
        if (State == BotState.Jumping)
            TickJump(now);

        bool active = State is BotState.InBase or BotState.InSpace;
        TickSessionCycle(now, active);
        TickChatScript(now, active);
        TickGroupJoin(now, active);
        TickChatReply(now, active);
    }

    // After a failed connection: tells where the server really listens. A server that answers on the
    // configured port refused for another reason, so there is nothing to add to the HRESULT.
    private void ReportPortSearch()
    {
        // DirectPlay keeps trying for about a minute before it reports a failure, while a server that is
        // there answers within a second: look for it as soon as the connection is overdue.
        if (State == BotState.Connecting && Now - connectStartedAt >= ConnectOverdueSeconds)
            StartPortSearch();
        if (portSearch is not { IsCompleted: true } search)
            return;
        portSearch = null;
        if (State is not (BotState.Connecting or BotState.Failed) || !search.IsCompletedSuccessfully)
            return;
        var ports = search.Result;
        if (ports.Count == 0)
            Log(LogLevel.Error, "Bot.NoServerFound", opt.Host, ServerPortFinder.FirstPort, ServerPortFinder.LastPort);
        else if (!ports.Contains(opt.Port))
            Log(LogLevel.Error, "Bot.ServerOnOtherPort", opt.Host, string.Join(", ", ports), opt.Port);
    }

    private const double ConnectOverdueSeconds = 5;

    // Once per connection attempt, and not for an attempt the user cancelled.
    private void StartPortSearch()
    {
        if (portSearchStarted || stopping)
            return;
        portSearchStarted = true;
        portSearch = ServerPortFinder.FindAsync(opt.Host);
    }

    // Accepts a pending invitation after a short "reaction time"; a bot that left the game meanwhile drops it.
    private void TickGroupJoin(double now, bool active)
    {
        uint inviter = TakeGroupInvite(now, active, false);
        if (inviter != 0) SendGroupAcceptance(inviter);
    }

    private void TickChatReply(double now, bool active)
    {
        if (replyAt < 0 || now < replyAt)
            return;
        replyAt = -1;
        if (active && opt.ChatReplies)
            Say(replyText, replyTarget);
    }

    // Session cycle: after a random time online, log out cleanly and come back after OfflineSeconds.
    private void TickSessionCycle(double now, bool active)
    {
        if (!opt.SessionCycle)
        {
            cycleLogoutAt = -1;
            return;
        }
        if (cycleLogoutAt < 0)
        {
            if (active)
            {
                double min = Math.Max(5, opt.OnlineMinSeconds), max = Math.Max(min, opt.OnlineMaxSeconds);
                cycleLogoutAt = now + min + random.NextDouble() * (max - min);
            }
            return;
        }
        if (now < cycleLogoutAt)
            return;

        double offline = Math.Max(5, opt.OfflineSeconds);
        Log(LogLevel.Event, "Bot.CycleLogout", offline);
        stopping = true;
        net?.Close();
        State = BotState.Disconnected;
        cycleLogoutAt = -1;
        nextChatAt = -1;
        reconnectAt = now + offline;
    }

    // Chat script: a random line every ChatIntervalSeconds (scattered by +-50 %).
    private void TickChatScript(double now, bool active)
    {
        var lines = opt.ChatLines;
        if (!active || opt.ChatIntervalSeconds <= 0 || lines.Count == 0)
        {
            nextChatAt = -1;
            return;
        }
        if (nextChatAt < 0)
        {
            nextChatAt = now + opt.ChatIntervalSeconds * (0.5 + random.NextDouble());
            return;
        }
        if (now < nextChatAt)
            return;
        Say(lines[random.Next(lines.Count)]);
        nextChatAt = now + opt.ChatIntervalSeconds * (0.5 + random.NextDouble());
    }

    // Circle flight like a player leaving a base: first a straight leg of DepartureDistance along the launch
    // direction (away from the dock, which avoids crashing into the station or planet), then a horizontal
    // circle that starts at the end of the leg and lies further out. Y is up in FL; ships look along -Z.
    private const double DepartureDistance = 1000;

    private void Move(double now)
    {
        double dt = Math.Clamp(now - lastMoveTime, 0, 2);
        lastMoveTime = now;
        if(inspectionSettings is not null && DefenceActive(now)) StopRockInspection();
        if(MoveCombat(now,dt))return;
        if(now<defensiveHoldUntil&&travelGate is null&&miningFlight is not null)
        {
            routeDeadline+=dt;
            return;
        }
        if (MoveRockInspection(now,dt) || MoveMining(now, dt) || MoveTravel(now,dt)) return;
        if (opt.Movement != MovementPattern.Circle || circleRadius <= 0)
            return;
        double step = Math.Max(0, opt.CircleSpeed) * dt;

        if (departureLeft > 0)
        {
            double d = Math.Min(step, departureLeft);
            departureLeft -= d;
            Position += departureDirection * (float)d;
            orientation = Facing(departureDirection);
            return;
        }

        circleAngle += step / circleRadius;
        var radial = circleU * (float)Math.Cos(circleAngle) + circleV * (float)Math.Sin(circleAngle);
        Position = circleCenter + radial * (float)circleRadius;
        orientation = Facing(-circleU * (float)Math.Sin(circleAngle) + circleV * (float)Math.Cos(circleAngle));
    }

    // Prepares the departure leg and the circle from the launch position and orientation.
    private void PlanCircle()
    {
        circleRadius = Math.Max(50, opt.CircleRadius);
        var forward = Vector3.Transform(-Vector3.UnitZ, orientation);
        forward.Y = 0;
        forward = forward.LengthSquared() < 1e-4f ? -Vector3.UnitZ : Vector3.Normalize(forward);
        departureDirection = forward;
        departureLeft = DepartureDistance;
        // Circle through the end of the leg, centre one radius further out: angle 0 is the leg's end point.
        var legEnd = Position + forward * (float)DepartureDistance;
        circleCenter = legEnd + forward * (float)circleRadius;
        circleU = -forward;
        circleV = new Vector3(forward.Z, 0, -forward.X);
        circleAngle = 0;
    }

    private static Quaternion Facing(Vector3 direction) =>
        Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(-direction.X, -direction.Z));

    private void HandleNetEvent(NetEvent ev)
    {
        switch (ev.Kind)
        {
            case NetEventKind.Connected:
                Log(LogLevel.Info, "Bot.Connected");
                State = BotState.LoggingIn;
                break;
            case NetEventKind.ConnectFailed:
                // connect_handshake.cpp: the client treats 0x80158410 as "password required/wrong".
                if (ev.Result == DP8.DPNERR_INVALIDPASSWORD)
                    Log(LogLevel.Error, "Bot.WrongPassword");
                else
                {
                    Log(LogLevel.Error, "Bot.ConnectFailed", ev.Result);
                    StartPortSearch();
                }
                State = BotState.Failed;
                break;
            case NetEventKind.Disconnected:
                ResetMiningFlight();
                ResetLocalRocks();
                FinishComparison("разрыв соединения");
                ResetWorldContacts();
                if (stopping)
                {
                    State = BotState.Disconnected;
                    break;
                }
                Log(LogLevel.Error, "Bot.ServerDisconnected", ev.Result);
                State = BotState.Failed;
                break;
            case NetEventKind.Ping:
                pingOutstanding = false;
                PingMs = (int)((Now - lastPing) * 1000);
                break;
            case NetEventKind.Data:
                Dispatch(Codec.MaybeInflate(ev.Data!));
                break;
        }
    }

    // RpcDispatchMsgs: a message may hold several packets. An unknown packet has no known length,
    // so the rest of the message is dropped.
    private void Dispatch(byte[] data)
    {
        var r = new PacketReader(data);
        while (r.Remaining >= 2)
        {
            int opcode = r.U8();
            int channel = r.U8();
            int start = r.Pos;
            bool known;
            try
            {
                known = HandlePacket(channel, opcode, r);
            }
            catch (EndOfStreamException e)
            {
                Log(LogLevel.Error, "Bot.DecodeError", PacketNames.Name(channel, opcode), e.Message);
                return;
            }
            if (opt.Verbose)
                Logged?.Invoke(this, LogLevel.Info, $"<- {PacketNames.Name(channel, opcode)} ({(known ? r.Pos - start : data.Length - start)} B)");
            if (!known)
            {
                UnknownPackets++;
                if (opt.Verbose && (channel < 1 || channel > 3))
                    Logged?.Invoke(this, LogLevel.Info, $"   hex: {Convert.ToHexString(data, start - 2, Math.Min(64, data.Length - start + 2))}");
                return;
            }
        }
    }

    private bool HandlePacket(int channel, int opcode, PacketReader r)
    {
        if (channel == Ch.Server)
        {
            switch (opcode)
            {
                case ServerOp.ConnectResponse:
                    ClientId = r.U32();
                    Log(LogLevel.Info, "Bot.ConnectResponse", ClientId);
                    SendLogin();
                    return true;
                case ServerOp.LoginResponse:
                    OnLoginResponse(r.U8());
                    return true;
                case ServerOp.CharacterInfo:
                    OnCharacterInfo(r);
                    return true;
                case ServerOp.CharSelectVerified:
                    r.U32(); // rep instance
                    OnCharSelectVerified(r.F64());
                    return true;
                case ServerOp.SetStartRoom:
                    BaseId = r.U32();
                    RoomId = r.U32();
                    Log(LogLevel.Info, "Bot.SetStartRoom", BaseId, RoomId);
                    EnterBase(BaseId);
                    return true;
                case ServerOp.RequestCreateShipResp:
                {
                    byte ok = r.U8();
                    uint ship = r.U32();
                    OnCreateShipResp(ok != 0, ship);
                    return true;
                }
                case ServerOp.Launch:
                {
                    uint ship = r.U32();
                    uint baseId = r.U32();
                    r.U32(); // state
                    Position = r.Vec();
                    orientation = r.Quat();
                    OnLaunch(ship, baseId);
                    return true;
                }
                case ServerOp.Land:
                {
                    // FServerLandInfo: ship, dock, base (RemoteClient SendServerLand). Also sent for NPCs in the
                    // same system, so only the own ship counts.
                    uint ship = r.U32();
                    r.U32();
                    uint baseId = r.U32();
                    if (ship == ShipId)
                        OnLand(baseId);
                    return true;
                }
                case ServerOp.SystemSwitchOut:
                {
                    // RandomJumps appends the destination system only to a packet that ends the message; its
                    // client hook takes it when exactly 12 bytes are left for the packet.
                    bool withSystem = r.Remaining == 12;
                    uint ship = r.U32();
                    uint gate = r.U32();
                    uint system = withSystem ? r.U32() : 0;
                    OnSystemSwitchOut(ship, gate, system);
                    return true;
                }
                case ServerOp.SystemSwitchIn:
                {
                    uint obj = r.U32();
                    uint typeBits = r.U32();
                    var position = r.Vec();
                    var rotation = r.Quat();
                    OnSystemSwitchIn(obj, typeBits, position, rotation);
                    return true;
                }
                case ServerOp.GfDestroyNewsBroadcast:
                {
                    // The retail client reads through null for an unknown base ID (FUN_0043a750).
                    uint baseId = r.U32();
                    uint key = r.U32();
                    Log(LogLevel.Info, "Bot.NewsDestroy", baseId, key);
                    return true;
                }
                case ServerOp.CreateShip:
                    // Decode only the fixed spawn prefix. Variable inventory still follows the inherited fallback.
                    if(ObservationWire.Spawn(r) is { } spawn)
                        SaveCombatContact(spawn.Id,spawn.Position,Now);
                    return false;
                case ServerOp.CreateLoot:
                    if(!ObserveLoot(r))return false;
                    return true;
                case ServerOp.SetCash:
                    Cash = r.U32();
                    return true;
                case ServerOp.DamageObject:
                    OnDamageObject(r);
                    return true;
                case TravelWire.ReturnedOp:
                    OnTravelReturned(r);
                    return true;
                case ServerOp.CreateGuided:
                    OnCreateGuided(r);
                    return true;
                case ServerOp.PlayerList:
                    OnPlayerList(r);
                    return true;
                case ServerOp.DestroyObject:
                {
                    uint obj = r.U32();
                    r.U8();
                    knownObjects.Remove(obj);
                    cargoHistory.Remove(obj);
                    ForgetAttacker(obj);
                    if (obj == ShipId && State is BotState.InSpace or BotState.Jumping)
                    {
                        ClearTravel(false);
                        ResetMiningFlight();
                        switchOutAt = jumpInAt = switchInWaitSince = -1;
                        // Like a player after death: respawn at the last base a few seconds later.
                        Log(LogLevel.Error, "Bot.ShipDestroyed");
                        State = BotState.Launching;
                        ShipId = 0;
                        respawnAt = Now + 5.0;
                    }
                    return true;
                }
            }
        }
        else if (channel == Ch.Common)
        {
            switch (opcode)
            {
                case CommonOp.UpdateObject:
                {
                    // Position updates of other players' ships (StarSystem::sp_obj_update forwards them);
                    // remembered as targets for ReportHit.
                    r.U8();
                    uint obj = r.U32();
                    var pos = r.Vec();
                    r.Skip(4 + 1 + 4);
                    if (obj != ShipId)
                    {
                        knownObjects[obj] = pos;
                        SaveCombatContact(obj,pos,Now);
                    }
                    if (opt.Verbose)
                        Logged?.Invoke(this, LogLevel.Info, $"   object {obj} at ({pos.X:F0}, {pos.Y:F0}, {pos.Z:F0})");
                    return true;
                }
                case CommonOp.FireWeapon:
                {
                    if(IncomingFire.Read(r) is not { } fire)return false;
                    OnEnemyVolley(fire.Shooter,fire.Aim);
                    return true;
                }
                case CommonOp.ChatMsg:
                {
                    int size = (int)r.U32();
                    byte[] rdl = r.Bytes(size);
                    uint target = r.U32();
                    uint from = r.U32();
                    if (from == ChatId.GroupControl)
                    {
                        OnGroupControl(rdl);
                        return true;
                    }
                    string text = Rdl.ExtractText(rdl);
                    if (text.Trim().Length > 0)
                    {
                        var message = new ChatMessage(from, target, text, Rdl.LastColor(rdl));
                        ChatReceived?.Invoke(this, message);
                        ScheduleChatReply(message);
                    }
                    return true;
                }
            }
        }
        return false;
    }

    // ---------------------------------------------------------------- login and character

    private static string Digest(string value) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    private string? Binding => opt.ProfileDirectory is null ? null : Path.Combine(opt.ProfileDirectory,
        Digest($"{opt.Host.ToLowerInvariant()}:{opt.Port}/{CharName.ToUpperInvariant()}")+".txt");
    private bool canCreate;
    private void RejectProfile(string reason)
    {
        canCreate=false;
        State=BotState.Failed;
        Logged?.Invoke(this,LogLevel.Error,"FLPROFILE "+reason);
    }
    private bool CheckProfile(string? file=null)
    {
        if(Binding is not string path)return true;
        try
        {
            string fingerprint=Digest(Account.ToLowerInvariant());
            if(File.Exists(path)){
                canCreate=false;
                var lines=File.ReadAllLines(path);
                if(lines.Length!=2||lines[0]!=fingerprint||(file!=null&&!string.Equals(lines[1],file,StringComparison.OrdinalIgnoreCase))){
                    RejectProfile("Изменился аккаунт или файл персонажа. Проверьте профиль, префикс и test.id.");
                    return false;
                }
            }else if(file!=null){
                Directory.CreateDirectory(opt.ProfileDirectory!);
                using var w=new StreamWriter(File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None));
                w.WriteLine(fingerprint);w.WriteLine(file);
            }
            return true;
        }catch(Exception e){RejectProfile(e.Message);return false;}
    }
    private void SendLogin()
    {
        // FRpcClientLoginPacket: create flag, u8 account length, u8 password length, then UTF-16.
        // The MP client sends bCreateAccount = 1; FLServer then creates the account when needed.
        canCreate=opt.AllowRegistration && opt.NativeProfile is null && !stopping;
        if(!CheckProfile()||stopping)return;
        string account = Account.ToLowerInvariant();
        var w = new PacketWriter(Ch.Client, ClientOp.Login)
            .U8((byte)(canCreate ? 1 : 0)).U8((byte)account.Length).U8(0)
            .Bytes(Encoding.Unicode.GetBytes(account));
        Send(w);
    }

    private void OnLoginResponse(byte status)
    {
        if (status == 1 && loginRetries < 6)
        {
            // Account still logged in (stale session after a hard abort, until the server drops it).
            loginRetries++;
            Log(LogLevel.Info, "Bot.AccountBusy");
            net?.Close();
            reconnectAt = Now + 10.0;
            return;
        }
        // CLoginMgr::Login only treats status 3 as success.
        if (status != 3)
        {
            Log(LogLevel.Error, "Bot.LoginRejected", status);
            State = BotState.Failed;
            return;
        }
        Log(LogLevel.Info, "Bot.LoggedIn");
        State = BotState.CharacterMenu;
        Send(new PacketWriter(Ch.Client, ClientOp.RequestCharInfo));
    }

    private void OnCharacterInfo(PacketReader r)
    {
        Characters.Clear();
        int count = r.U8();
        for (int i = 0; i < count; i++)
        {
            string id = r.Ascii(r.U16());
            r.U8();
            r.U8();
            string name = r.Wide(r.U16());
            r.Wide(r.U16());
            // 15 dwords in wire order (rpc_server_channel_receive: +0x224, +0x22c, +0x228, ship, money, system,
            // base, location, voice, rank, ?, hull, kills, mission failures, mission successes).
            var f = new uint[15];
            for (int k = 0; k < f.Length; k++)
                f[k] = r.U32();
            SkipIdBlock(r);
            SkipIdBlock(r);
            // FRpcServerEquipListPacketBase::EncodeEquipment: count, health, archetype, u16 ID, mounted, pad,
            // u16 hardpoint size (with NUL), hardpoint.
            int equip = r.U8();
            var equipment = new List<EquipmentEntry>(equip);
            for (int e = 0; e < equip; e++)
            {
                r.Skip(4 + 4);
                uint archetype = r.U32();
                ushort equipId = r.U16();
                bool mounted = r.U8() != 0;
                r.U8();
                string hardpoint = r.Ascii(r.U16()).TrimEnd('\0');
                equipment.Add(new EquipmentEntry(equipId, archetype, hardpoint, mounted));
            }
            uint groups = r.U32();
            r.Skip((int)groups * 6);
            Characters.Add(new CharacterEntry(id, name, f[3], f[4], f[5], f[6], f[7], f[9], equipment));
        }
        uint failures=r.U32();
        if(stopping)return;
        if(failures!=0){
            RejectProfile($"Сервер сообщил об ошибках сохранения ({failures}). Проверьте сохранения FLServer.");
            return;
        }
        Log(LogLevel.Info, "Bot.CharacterInfo", count, count > 0 ? ": " + string.Join(", ", Characters.Select(c => c.Name)) : "");

        // After CREATENEWCHAR the list may arrive twice (answer plus our own request).
        if (State != BotState.CharacterMenu)
            return;
        var mine = Characters.FirstOrDefault(c => string.Equals(c.Name, CharName, StringComparison.OrdinalIgnoreCase))
                   ;
        if (mine != null)
        {
            createAttempted = false;
            canCreate=false;
            if(!CheckProfile(mine.Id))return;
            Logged?.Invoke(this,LogLevel.Info,$"FLPROFILE LOAD {mine.Name} {mine.Id} credits={mine.Money} ship={mine.Ship}");
            SelectCharacter(mine);
            return;
        }
        if (createAttempted)
        {
            // Do not create a second character while waiting.
            return;
        }
        if (!CheckProfile())return;
        if (!canCreate || Characters.Count > 0)
        {
            Logged?.Invoke(this, LogLevel.Error, "FLPROFILE Персонаж не найден. Создание заблокировано. Проверьте сервер, режим входа и имя.");
            State = BotState.Failed;
            return;
        }
        Logged?.Invoke(this, LogLevel.Info, $"CREATE IDs {FLHash.CreateID(opt.Faction):X8} {FLHash.CreateID(opt.Base):X8} {FLHash.CreateID(opt.Package):X8} {FLHash.CreateID(opt.Pilot):X8}");
        canCreate=false;
        CreateCharacter();
    }

    private static void SkipIdBlock(PacketReader r)
    {
        if (r.U8() == 0)
            return;
        r.Skip(16);
        r.Skip((int)r.U32() * 4);
    }

    private void CreateCharacter()
    {
        createAttempted = true;
        checks = 0;
        checkAt = Now + 1.5;
        Log(LogLevel.Event, "Bot.Creating", CharName, opt.Faction, opt.Base, opt.Package, opt.Pilot);
        // SCreateCharacterInfo: faction, base, package, pilot (in this order on the wire).
        var w = new PacketWriter(Ch.Client, ClientOp.CreateNewChar)
            .WideString(CharName)
            .U32(FLHash.CreateID(opt.Faction))
            .U32(FLHash.CreateID(opt.Base))
            .U32(FLHash.CreateID(opt.Package))
            .U32(FLHash.CreateID(opt.Pilot));
        Send(w);

    }

    private void SelectCharacter(CharacterEntry c)
    {
        State = BotState.Selecting;
        selected = c;
        Cash = c.Money;
        SystemId = c.System;
        Log(LogLevel.Info, "Bot.Selecting", c.Name, c.Id);
        var w = new PacketWriter(Ch.Client, ClientOp.SelectCharacter).U16((ushort)c.Id.Length)
            .Bytes(Encoding.ASCII.GetBytes(c.Id));
        Send(w);
    }

    private void OnCharSelectVerified(double serverTime)
    {
        Log(LogLevel.Info, "Bot.CharSelectVerified", serverTime);
        if (State != BotState.Selecting && BaseId != 0)
        {
            // Character selection triggered by the server, e.g. an FLHook beam into another system
            // (HkBeam then emulates an F1 character load). The client enters the base again.
            Log(LogLevel.Event, "Bot.ServerCharSelect");
            EnterBase(BaseId);
        }
        else if (selected != null && State == BotState.Selecting)
        {
            // In MP there is no SETSTARTROOM: the client enters the base from CHARACTERINFO.
            RoomId = selected.Location;
            if (selected.Base != 0)
                EnterBase(selected.Base);
            else
                SpawnInSpace();
        }
    }

    // ---------------------------------------------------------------- base and space

    private string NameOf(uint id) => opt.Universe?.Name(id) ?? $"0x{id:X8}";

    private void EnterBase(uint baseId)
    {
        ClearTravel(false);
        ResetMiningFlight();
        ResetWorldContacts();
        BaseId = baseId;
        uint system = opt.Universe?.SystemOfBase(baseId) ?? 0;
        if (system != 0)
            SystemId = system;
        State = BotState.InBase;
        Send(new PacketWriter(Ch.Client, ClientOp.EnterBase).U32(baseId));
        if (RoomId != 0)
            Send(new PacketWriter(Ch.Client, ClientOp.EnterLocation).U32(RoomId));
        Log(LogLevel.Event, "Bot.Docked", NameOf(baseId));
        // Wait briefly like a player in the base menu; with AutoLaunch launch again after every docking.
        launchAt = launchWanted || opt.AutoLaunch ? Now + 3.0 : -1;
    }

    /// <summary>
    /// Launches from the current base into space. If the bot is not docked right now, the launch is
    /// remembered and runs the next time it enters a base.
    /// </summary>
    public void Launch()
    {
        if (State != BotState.InBase)
        {
            launchWanted = true;
            return;
        }
        launchWanted = false;
        State = BotState.Launching;
        if (RoomId != 0)
            Send(new PacketWriter(Ch.Client, ClientOp.ExitLocation).U32(RoomId));
        Send(new PacketWriter(Ch.Client, ClientOp.ExitBase).U32(BaseId));
        Send(new PacketWriter(Ch.Client, ClientOp.RequestCreateShip));
        Log(LogLevel.Info, "Bot.Launching");
    }

    // Character was saved in space (base 0): the client goes straight to the space state without a base.
    // The server would answer ENTERBASE(0) with a kick.
    private void SpawnInSpace()
    {
        launchWanted = false;
        BaseId = 0;
        State = BotState.Launching;
        Send(new PacketWriter(Ch.Client, ClientOp.RequestCreateShip));
        Log(LogLevel.Info, "Bot.SavedInSpace", NameOf(SystemId));
    }

    private void OnCreateShipResp(bool ok, uint ship)
    {
        if (!ok)
        {
            Log(LogLevel.Error, "Bot.CreateShipRejected");
            EnterBase(BaseId);
            return;
        }
        ShipId = ship;
        Send(new PacketWriter(Ch.Client, ClientOp.RequestLaunch).U32(ship));
    }

    private void OnLaunch(uint ship, uint baseId)
    {
        ShipId = ship;
        Log(LogLevel.Success, "Bot.Launched", ship, Position.X, Position.Y, Position.Z);
        Send(new PacketWriter(Ch.Client, ClientOp.LaunchComplete).U32(baseId).U32(ship));
        State = BotState.InSpace;
        spaceStart = Now;
        lastUpdate = 0;
        lastMoveTime = spaceStart;
        RoomId = 0;
        knownObjects.Clear();
        ResetWorldContacts();
        PrepareGuns();
        PlanCircle();
        if (minerLaunchPending)
        {
            var f = Vector3.Transform(-Vector3.UnitZ, orientation);
            Vector3? departure = f.LengthSquared() > 0.01f ? Position + Vector3.Normalize(f) * 1000 : null;
            if(mapLaunching&&mapItinerary!=null){
                mapLaunching=false;
                mapDeparture=departure;
                try{BeginMapLeg(Now);}finally{mapDeparture=null;}
            }else PlanMiningFlight(departure);
        }
    }

    private void OnLand(uint baseId)
    {
        Log(LogLevel.Event, "Bot.Landed", NameOf(baseId));
        EnterBase(baseId);
    }

    // ---------------------------------------------------------------- system switch

    // Time in the jump tunnel before SYSTEM_SWITCH_OUT_COMPLETE, and time of the jump-in before JUMPINCOMPLETE.
    // The real client plays the gate animation and the tunnel first; the server waits for the client either way.
    private const double JumpTunnelSeconds = 2.0;
    private const double JumpInSeconds = 1.0;
    // Warn when the server does not answer SYSTEM_SWITCH_OUT_COMPLETE with SYSTEM_SWITCH_IN in this time.
    private const double SwitchInTimeoutSeconds = 15.0;
    // Type bits of jump gates (0x40) and jump holes (0x800): arrival with a jump-in instead of an airlock.
    private const uint JumpObjectTypes = 0x40 | 0x800;

    // IClientImpl::SendServerSystemSwitchOut: the server sends this for every ship that jumps out, also for a
    // jump the server forces (pub::Player::InstantDock to a jump object, FLHook beam into another system). The
    // client plays the jump out, takes the destination system of the gate (CSolar DestSystem, or the system
    // RandomJumps appended) and after the tunnel sends IServer::SystemSwitchOutComplete(ship) (space_state
    // ProcessPendingSystemSwitch). Ships of other players simply leave the system.
    private void OnSystemSwitchOut(uint ship, uint gate, uint packetSystem)
    {
        if (ship != ShipId || ShipId == 0)
        {
            knownObjects.Remove(ship);
            return;
        }
        jumpDestination = packetSystem != 0 ? packetSystem : opt.Universe?.JumpDestination(gate) ?? 0;
        if (jumpDestination == 0)
            Log(LogLevel.Error, "Bot.JumpDestinationUnknown", NameOf(gate));
        Log(LogLevel.Event, "Bot.JumpOut", NameOf(gate), jumpDestination == 0 ? "?" : NameOf(jumpDestination),
            packetSystem != 0 ? Texts.Get("Bot.JumpOutFromServer") : "");
        ClearTravel(false);
        ResetMiningFlight();
        ResetWorldContacts();
        State = BotState.Jumping;
        volleysLeft = 0;
        pendingHits.Clear();
        switchOutAt = Now + JumpTunnelSeconds;
        jumpInAt = -1;
        switchInWaitSince = -1;
        switchInWarned = false;
    }

    // IClientImpl::SendServerSystemSwitchIn: the server has put the ship into the destination system at the
    // arrival object. For a jump gate or hole the client plays the jump-in and then reports JumpInComplete with
    // the id of the system it is in (LaunchAction arrival -> FClientShipGameobj::slot_74); an airlock arrival
    // (CShip::airlock_in) only places the ship and reports nothing.
    private void OnSystemSwitchIn(uint obj, uint typeBits, Vector3 position, Quaternion rotation)
    {
        if (obj != ShipId || ShipId == 0)
            return;
        Position = position;
        orientation = rotation;
        if (jumpDestination != 0)
            SystemId = jumpDestination;
        BaseId = 0;
        switchOutAt = -1;
        switchInWaitSince = -1;
        knownObjects.Clear();
        ResetWorldContacts();
        Log(LogLevel.Info, "Bot.JumpIn", SystemId == 0 ? "?" : NameOf(SystemId), position.X, position.Y, position.Z);
        if ((typeBits & JumpObjectTypes) != 0)
        {
            State = BotState.Jumping;
            jumpInAt = Now + JumpInSeconds;
        }
        else
            ArriveInSpace();
    }

    private void TickJump(double now)
    {
        if (switchOutAt >= 0 && now >= switchOutAt)
        {
            switchOutAt = -1;
            Send(new PacketWriter(Ch.Client, ClientOp.SystemSwitchOutComplete).U32(ShipId));
            Log(LogLevel.Info, "Bot.JumpOutComplete");
            switchInWaitSince = now;
        }
        if (switchInWaitSince >= 0 && !switchInWarned && now - switchInWaitSince >= SwitchInTimeoutSeconds)
        {
            switchInWarned = true;
            Log(LogLevel.Error, "Bot.JumpInMissing", SwitchInTimeoutSeconds);
        }
        if (jumpInAt >= 0 && now >= jumpInAt)
        {
            jumpInAt = -1;
            Send(new PacketWriter(Ch.Client, ClientOp.JumpInComplete).U32(SystemId).U32(ShipId));
            Log(LogLevel.Info, "Bot.JumpInComplete");
            ArriveInSpace();
        }
    }

    // End of a system switch: in space again, the circle flight starts over from the arrival point.
    private void ArriveInSpace()
    {
        State = BotState.InSpace;
        lastUpdate = 0;
        lastMoveTime = Now;
        Log(LogLevel.Success, "Bot.JumpArrived", SystemId == 0 ? "?" : NameOf(SystemId));
        PlanCircle();
    }

    private void SendObjUpdate(double elapsed)=>Send(BuildObjUpdate(elapsed));

    private PacketWriter BuildObjUpdate(double elapsed)
    {
        // FRpcUpdateObjectPacket: u8 state, ship, position, quaternion x/y/z/w * 127, throttle * 127,
        // f32 time since the ship was created (client_objdb FRemotePhysBlock::ElapsedTime).
        var q = orientation;
        var w = new PacketWriter(Ch.Common, CommonOp.UpdateObject)
            .U8(0).U32(ShipId).Vec(Position)
            .U8(Quantize(q.X)).U8(Quantize(q.Y)).U8(Quantize(q.Z)).U8(Quantize(q.W))
            .U8(0)
            .F32((float)elapsed);
        return w;
    }

    private static byte Quantize(float v) => unchecked((byte)(sbyte)(int)(v * 127.0));

    // ---------------------------------------------------------------- damage and hits

    // FRpcServerDamageObjectPacket: the server's result of a hit. Only the own ship is logged, so the log
    // shows whether a shot at the bot reached the server and what it did.
    private void OnDamageObject(PacketReader r)
    {
        uint obj = r.U32();
        bool destroyed = r.U8() != 0;
        uint cause = r.U32();
        uint inflictor = r.U32();
        int count = r.U16();
        var entries = new StringBuilder();
        for (int i = 0; i < count; i++)
        {
            ushort subObject = r.U16();
            r.U8(); // fate
            float hitPoints = r.F32();
            if (entries.Length > 0)
                entries.Append(", ");
            entries.Append(string.Format(Texts.Culture, "{0}: {1:F1}", subObject, hitPoints));
        }
        if (obj == ShipId && ShipId != 0 && !destroyed) ConfirmAttacker(inflictor,"DAMAGE_FROM");
        if (obj == ShipId && ShipId != 0)
            Log(LogLevel.Event, destroyed ? "Bot.DamagedDestroyed" : "Bot.Damaged", inflictor, cause, entries.ToString());
        else if (opt.Verbose)
            Logged?.Invoke(this, LogLevel.Info, $"   damage object {obj} by {inflictor} (cause {cause}): {entries}");
    }

    // FRpcServerCreateGuidedPacket: a missile or torpedo. In multiplayer only the client that owns the ship
    // that is hit reports the hit (FClientGuidedGameobj::Slot1ac), so a bot does not take damage from
    // guided munitions; the log line makes that visible.
    private void OnCreateGuided(PacketReader r)
    {
        ushort smallArchetype = r.U16();
        uint owner = r.U32();
        r.U16(); // owner sub-object
        uint target = r.U32();
        r.U16(); // target sub-object
        uint obj = r.U32();
        r.Vec();
        r.Skip(4); // orientation
        if (target == ShipId && ShipId != 0)
        {
            Log(LogLevel.Event, "Bot.GuidedIncoming", obj, owner, smallArchetype);
            ConfirmAttacker(owner,"GUIDED_AT_US");
        }
    }

    /// <summary>Objects whose position the server forwarded (ships of other players) and their last position.</summary>
    public IReadOnlyDictionary<uint, Vector3> KnownObjects => knownObjects;

    /// <summary>The known object closest to the own ship.</summary>
    /// <returns>Object ID or 0 if none is known.</returns>
    public uint NearestKnownObject()
    {
        uint nearest = 0;
        float best = float.MaxValue;
        foreach (var (obj, pos) in knownObjects)
        {
            float distance = Vector3.DistanceSquared(pos, Position);
            if (distance < best)
            {
                best = distance;
                nearest = obj;
            }
        }
        return nearest;
    }

    /// <summary>
    /// Reports a hit of the own munition on another object, exactly as the client of a shooter does for a gun
    /// hit (FClientBeamGameobj::Slot1ac, CLIENT MUNCOLLISION). The server then applies the damage of the
    /// munition (StarSystem::munition_collision), including player versus player damage.
    /// </summary>
    /// <remarks>
    /// The server looks the archetype up without a null check, so <paramref name="munitionId"/> must be the
    /// hash of a <c>[Munition]</c> nickname that exists in the server's data.
    /// </remarks>
    /// <param name="targetId">Object ID of the ship that is hit.</param>
    /// <param name="munitionId">Nickname hash of the munition, e.g. <c>FLHash.CreateID("li_gun01_mark01_ammo")</c>.</param>
    /// <param name="subObjectId">Sub-object that is hit; 1 is the hull (root).</param>
    /// <returns>False if the bot is not in space.</returns>
    public bool ReportHit(uint targetId, uint munitionId, ushort subObjectId = 1)
    {
        if (State != BotState.InSpace || ShipId == 0)
        {
            Log(LogLevel.Error, "Bot.HitNotInSpace");
            return false;
        }
        var hitPosition = knownObjects.TryGetValue(targetId, out var pos) ? pos : Position;
        var w = new PacketWriter(Ch.Client, ClientOp.MunCollision)
            .U32(munitionId).U32(ShipId).U32(targetId).U16(subObjectId).Vec(hitPosition);
        Send(w);
        Log(LogLevel.Event, "Bot.HitReported", targetId, munitionId, subObjectId);
        return true;
    }

    // ---------------------------------------------------------------- firing guns

    /// <summary>Sub-object ID of a ship's shield bubble, as it appears in damage lists.</summary>
    public const ushort ShieldSubObject = 0xFFF1;

    /// <summary>Mounted guns of the current ship (empty without <see cref="BotOptions.Weapons"/>).</summary>
    public IReadOnlyList<GunInfo> Guns => guns.Select(entry => entry.Gun).ToList();

    // Called at launch: mounted guns (non-guided) and the power plant of the selected character.
    private void PrepareGuns()
    {
        guns.Clear();
        pendingHits.Clear();
        volleysLeft = 0;
        power = null;
        var weapons = fieldWeaponOverride ?? opt.Weapons;
        preparedFieldWeapons=weapons;
        if (weapons == null || selected == null)
            return;
        foreach (var item in selected.Equipment)
        {
            if (!item.Mounted)
                continue;
            if (weapons.Power(item.Archetype) is { } plant)
                power = plant;
            else if (item.Hardpoint.Length > 0 && weapons.Gun(item.Archetype) is { } gun)
                guns.Add((item.Id, item.Hardpoint, gun));
        }
        energy = power?.Capacity ?? 0;
        lastEnergyTime = Now;
        nextVolleyAt = 0;
        if (guns.Count == 0)
            Log(LogLevel.Info, "Bot.NoGuns");
        else
            Log(LogLevel.Info, "Bot.Guns", guns.Count,
                string.Join(", ", guns.Select(entry => $"{entry.Gun.Nickname}@{entry.Hardpoint} ({entry.Id})")),
                power?.Capacity ?? 0, power?.ChargeRate ?? 0);
    }

    /// <summary>
    /// Fires all mounted guns at a target like a player: FIREWEAPON for every volley, honouring refire delay and
    /// energy, and after the projectile's flight time the hit report a shooter's client sends (MUNCOLLISION).
    /// Needs <see cref="BotOptions.Weapons"/>. A new call replaces volleys that are still pending.
    /// </summary>
    /// <param name="targetId">Object ID of the target ship.</param>
    /// <param name="volleys">Number of volleys.</param>
    /// <param name="hitShield">Report hits on the shield bubble instead of the hull.</param>
    /// <returns>False if the bot cannot fire (not in space, no guns or no weapon data).</returns>
    public bool Fire(uint targetId, int volleys, bool hitShield)
    {
        if (State != BotState.InSpace || ShipId == 0)
        {
            Log(LogLevel.Error, "Bot.HitNotInSpace");
            return false;
        }
        if (opt.Weapons == null)
        {
            Log(LogLevel.Error, "Bot.NoWeaponData");
            return false;
        }
        if (guns.Count == 0)
        {
            Log(LogLevel.Error, "Bot.NoGuns");
            return false;
        }
        fireTarget = targetId;
        volleysLeft = Math.Max(1, volleys);
        fireAtShield = hitShield;
        rangeWarned = false;
        Log(LogLevel.Event, "Bot.FireStarted", targetId, volleysLeft, guns.Count);
        return true;
    }

    private void TickFiring(double now)
    {
        if (power != null)
        {
            energy = Math.Min(power.Capacity, energy + power.ChargeRate * (now - lastEnergyTime));
            lastEnergyTime = now;
        }

        for (int i = pendingHits.Count - 1; i >= 0; i--)
        {
            var hit = pendingHits[i];
            if (now < hit.Due)
                continue;
            pendingHits.RemoveAt(i);
            if (knownObjects.ContainsKey(hit.Target))
                ReportHit(hit.Target, hit.Munition, hit.SubObject);
        }

        if (volleysLeft <= 0 || now < nextVolleyAt)
            return;
        if (!knownObjects.TryGetValue(fireTarget, out var targetPosition))
        {
            Log(LogLevel.Error, "Bot.NoTarget", fireTarget);
            volleysLeft = 0;
            return;
        }
        double cost = guns.Sum(entry => entry.Gun.PowerUsage);
        if (power != null && energy < cost)
            return; // wait for the power plant

        // Face the target so the guns can bear, and tell the server before the shot.
        var direction = targetPosition - Position;
        float distance = direction.Length();
        if (distance > 1)
        {
            float yaw = MathF.Atan2(-direction.X, -direction.Z);
            float pitch = MathF.Atan2(direction.Y, MathF.Sqrt(direction.X * direction.X + direction.Z * direction.Z));
            orientation = Quaternion.CreateFromYawPitchRoll(yaw, pitch, 0);
            SendObjUpdate(now - spaceStart);
        }

        // FRpcFireWeaponPacket (multiplayer): ship, flags (no compressed components; 0x40 = exactly one gun),
        // target position as three floats, gun count unless it is one, then the gun sub-object IDs.
        var w = new PacketWriter(Ch.Common, CommonOp.FireWeapon).U32(ShipId)
            .U8((byte)(guns.Count == 1 ? 0x40 : 0)).Vec(targetPosition);
        if (guns.Count != 1)
            w.U8((byte)guns.Count);
        foreach (var entry in guns)
            w.U16(entry.Id);
        Send(w);
        energy -= cost;
        volleysLeft--;
        nextVolleyAt = now + guns.Max(entry => entry.Gun.RefireDelay) * 1.05;

        ushort subObject = fireAtShield ? ShieldSubObject : (ushort)1;
        foreach (var entry in guns)
        {
            if (distance > entry.Gun.Range)
            {
                if (!rangeWarned)
                    Log(LogLevel.Error, "Bot.OutOfRange", entry.Gun.Nickname, distance, entry.Gun.Range);
                rangeWarned = true;
                continue;
            }
            double flight = entry.Gun.MuzzleVelocity > 0 ? distance / entry.Gun.MuzzleVelocity : 0;
            pendingHits.Add((now + flight, fireTarget, entry.Gun.MunitionId, subObject));
        }
        if (volleysLeft == 0)
            Log(LogLevel.Info, "Bot.FireDone", fireTarget);
    }

    // ---------------------------------------------------------------- chat

    /// <summary>
    /// Sends a chat message. FLHook commands such as <c>/help</c> also go through the chat.
    /// </summary>
    /// <param name="text">Text.</param>
    /// <param name="target">CHAT_ID of the receiver; 0x10000 = universe.</param>
    public void Say(string text, uint target = 0x10000)
    {
        byte[] rdl = Rdl.Text(text);
        var w = new PacketWriter(Ch.Common, CommonOp.ChatMsg).U32((uint)rdl.Length).Bytes(rdl).U32(target).U32(0);
        Send(w);
        Log(LogLevel.Event, "Bot.Says", text);
    }

    // Answers come 1-3 s later like from a typing player. At most one is pending, and a pause after it keeps
    // a chatty player from turning the bot into a spammer.
    private void ScheduleChatReply(ChatMessage message)
    {
        var lines = opt.ChatReplyLines;
        double now = Now;
        if (!opt.ChatReplies || lines.Count == 0 || replyAt >= 0 || now < nextReplyAllowedAt)
            return;
        var plan = ChatReply.Plan(message, CharName, opt.NamePrefix, FindPlayer);
        if (plan == null || (!plan.AlwaysAnswer && random.Next(100) >= opt.ChannelReplyPercent))
            return;
        replyTarget = plan.Target;
        replyText = lines[random.Next(lines.Count)].Replace("{name}", plan.SenderName);
        replyAt = now + 1 + random.NextDouble() * 2;
        nextReplyAllowedAt = replyAt + ReplyPauseSeconds;
    }

    private const double ReplyPauseSeconds = 3;

    private void OnPlayerList(PacketReader reader)
    {
        const uint clear = 0, add = 1, remove = 2;
        uint kind = reader.U32();
        uint clientId = reader.U32();
        reader.U8();
        string name = reader.Wide(reader.U8()).TrimEnd('\0');
        if (kind == clear)
            players.Clear();
        else if (kind == add)
            players[clientId] = name;
        else if (kind == remove)
            players.Remove(clientId);
    }

    private uint? FindPlayer(string name)
    {
        foreach (var (clientId, playerName) in players)
        {
            if (playerName.Equals(name, StringComparison.OrdinalIgnoreCase))
                return clientId;
        }
        return null;
    }

    private string PlayerName(uint clientId) => players.TryGetValue(clientId, out var name) ? name : $"#{clientId}";

    /// <summary>True while the character is in a base or in space and can chat.</summary>
    public bool IsInGame => State is BotState.InBase or BotState.InSpace;

    /// <summary>Names of all players in the player list, bots included.</summary>
    public IEnumerable<string> PlayerNames => players.Values.Where(name => name.Length > 0);

    /// <summary>Writes to a player on the bot's own initiative.</summary>
    /// <param name="name">Character name of the player.</param>
    /// <param name="text">Private message; <c>{name}</c> stands for the player.</param>
    /// <param name="invite">Also invite the player to the bot's group.</param>
    /// <returns>False if the player is not in the bot's player list.</returns>
    public bool ContactPlayer(string name, string text, bool invite)
    {
        if (FindPlayer(name) is not uint clientId)
            return false;
        Say(text.Replace("{name}", name), clientId);
        if (invite)
        {
            Log(LogLevel.Event, "Bot.GroupInviting", name);
            SendGroupControl(GroupMessage.Invite, clientId);
        }
        return true;
    }

    // ---------------------------------------------------------------- group

    private void ClearGroupInvite()
    {
        joinInviter = 0;
        inviteExpires = joinAt = -1;
    }

    internal uint TakeGroupInvite(double now, bool active, bool manual)
    {
        if (joinInviter == 0) return 0;
        if (now > inviteExpires)
        {
            ClearGroupInvite();
            return 0;
        }
        if (!active || (!manual && (!opt.AutoJoinGroups || now < joinAt))) return 0;
        var inviter = joinInviter;
        ClearGroupInvite();
        return inviter;
    }

    /// <summary>Accepts the latest pending group invitation for this pilot, once.</summary>
    public void AcceptGroupInvite()
    {
        uint inviter = TakeGroupInvite(Now, State is BotState.InBase or BotState.InSpace, true);
        if (inviter != 0) SendGroupAcceptance(inviter);
        else MinerNote(LogLevel.Info, "Нет действующего приглашения в группу.");
    }

    private void SendGroupAcceptance(uint inviter)
    {
        SendGroupControl(GroupMessage.Join, inviter);
        MinerNote(LogLevel.Info,$"Запрос на вступление отправлен: {PlayerName(inviter)}. Ждём ответа сервера.");
    }

    internal void OnGroupControl(byte[] record)
    {
        if (record.Length != 8)
            return;
        uint type = BitConverter.ToUInt32(record, 0);
        uint player = BitConverter.ToUInt32(record, 4);
        switch (type)
        {
            case GroupMessage.Invited:
                if (player == 0 || player == ClientId) break;
                joinInviter = player;
                joinAt = Now + 1 + random.NextDouble() * 2;
                inviteExpires = Now + 30;
                MinerNote(LogLevel.Event, $"Приглашение в группу от {PlayerName(player)}.");
                if (!opt.AutoJoinGroups) MinerNote(LogLevel.Info, "Выбери этого пилота и нажми «Принять группу».");

                break;
            case GroupMessage.Joined:
                ClearGroupInvite();
                Log(LogLevel.Success, "Bot.GroupJoined", PlayerName(player));
                break;
            case GroupMessage.RemovedFromGroup:
                ClearGroupInvite();
                Log(LogLevel.Event, "Bot.GroupLeft");
                break;
            case GroupMessage.NotInvited:
            case GroupMessage.AlreadyMember:
            case GroupMessage.BlockedByMission:
            case GroupMessage.GroupFull:
                Log(LogLevel.Error, "Bot.GroupJoinFailed", type);
                break;
        }
    }

    // FNnGroupWireMessage: {type, player ID} as the payload of a chat message, like NnGroupSendWireMessage.
    private void SendGroupControl(uint type, uint player)
    {
        Send(GroupCommand(type,player));
    }

    internal static PacketWriter GroupCommand(uint type,uint player) =>
        new PacketWriter(Ch.Common,CommonOp.ChatMsg).U32(8).U32(type).U32(player).U32(ChatId.GroupControl).U32(0);

    private void Send(PacketWriter w)
    {
        if (net == null || !net.Send(w.ToArray()))
            Log(LogLevel.Error, "Bot.SendFailed");
    }

    /// <summary>One-line summary for console output.</summary>
    /// <returns>Name, state, system, ship, money and ping.</returns>
    public override string ToString() =>
        $"{CharName,-10} {Texts.StateLabel(State),-16} Client {ClientId,3}  {(SystemId == 0 ? "" : NameOf(SystemId)),-12} " +
        $"Ship {ShipId,6}  Cash {Cash,9}  Ping {PingMs,4} ms  ?{UnknownPackets}";
}
