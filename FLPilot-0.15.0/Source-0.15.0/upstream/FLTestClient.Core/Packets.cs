namespace FLTestClient;

/// <summary>Channels of the FL RPC protocol (RegisterChannel1/2/3Packets in RemoteServer.dll).</summary>
internal static class Ch
{
    /// <summary>COMMON: both directions (movement, chat, weapons).</summary>
    public const int Common = 1;
    /// <summary>SERVER: server to client.</summary>
    public const int Server = 2;
    /// <summary>CLIENT: client to server.</summary>
    public const int Client = 3;
}

/// <summary>Opcodes of the CLIENT channel (FLPACKET_CLIENT_*).</summary>
internal static class ClientOp
{
    /// <summary>LOGIN: create flag, account, password.</summary>
    public const int Login = 0x01;
    /// <summary>
    /// MUNCOLLISION: munition archetype, shooter object, object hit, u16 sub-object, hit position
    /// (FRpcMunitionCollisionPacket; IServerImpl::SPMunitionCollision).
    /// </summary>
    public const int MunCollision = 0x03;
    /// <summary>Mining result of a destroyed dynamic asteroid.</summary>
    public const int MineAsteroid = 0x20;
    /// <summary>REQUESTLAUNCH: ship ID.</summary>
    public const int RequestLaunch = 0x04;
    /// <summary>REQUESTCHARINFO: no payload.</summary>
    public const int RequestCharInfo = 0x05;
    /// <summary>SELECTCHARACTER: CHARACTER_ID (file name).</summary>
    public const int SelectCharacter = 0x06;
    /// <summary>ENTERBASE: base ID.</summary>
    public const int EnterBase = 0x07;
    /// <summary>
    /// SYSTEM_SWITCH_OUT_COMPLETE: ship ID (FRpcSystemSwitchOutCompletePacket). The client sends it once the jump
    /// tunnel is done; the server then moves the ship into the destination system (IServerImpl::SystemSwitchOutComplete).
    /// </summary>
    public const int SystemSwitchOutComplete = 0x0b;
    /// <summary>EXITBASE: base ID.</summary>
    public const int ExitBase = 0x0d;
    /// <summary>ENTERLOCATION: room ID.</summary>
    public const int EnterLocation = 0x0e;
    /// <summary>EXITLOCATION: room ID.</summary>
    public const int ExitLocation = 0x0f;
    /// <summary>REQUESTCREATESHIP: no payload.</summary>
    public const int RequestCreateShip = 0x10;
    /// <summary>CREATENEWCHAR: name, faction, base, package, pilot.</summary>
    public const int CreateNewChar = 0x39;
    /// <summary>LAUNCHCOMPLETE: base, ship.</summary>
    public const int LaunchComplete = 0x3e;
    /// <summary>
    /// JUMPINCOMPLETE: system ID, ship ID (FRpcJumpInCompletePacket). Sent when the jump-in at the arrival gate
    /// is over; the server lifts the jump invulnerability and raises the JumpInComplete event (Ship::slot_74).
    /// </summary>
    public const int JumpInComplete = 0x43;
}

/// <summary>Opcodes of the SERVER channel (FLPACKET_SERVER_*) that the bot handles.</summary>
internal static class ServerOp
{
    /// <summary>CONNECTRESPONSE: client ID.</summary>
    public const int ConnectResponse = 0x01;
    /// <summary>LOGINRESPONSE: status (3 = OK, 1 = account already logged in).</summary>
    public const int LoginResponse = 0x02;
    /// <summary>CHARACTERINFO: character list.</summary>
    public const int CharacterInfo = 0x03;
    /// <summary>CREATESHIP: object ID first, then a long variable part.</summary>
    public const int CreateShip = 0x04;
    /// <summary>
    /// DAMAGEOBJECT: object, byte destroyed, cause, inflictor, u16 count, then per entry u16 sub-object,
    /// byte fate, float hit points (FRpcServerDamageObjectPacket).
    /// </summary>
    public const int DamageObject = 0x05;
    /// <summary>DESTROYOBJECT: object ID, byte.</summary>
    public const int DestroyObject = 0x06;
    /// <summary>LAUNCH: ship, base, state, position, orientation.</summary>
    public const int Launch = 0x07;
    /// <summary>CHARSELECTVERIFIED: rep instance, server time.</summary>
    public const int CharSelectVerified = 0x08;
    /// <summary>LAND: ship, dock, base.</summary>
    public const int Land = 0x0b;
    /// <summary>SETSTARTROOM: base, room (single player only).</summary>
    public const int SetStartRoom = 0x0d;
    /// <summary>
    /// SYSTEM_SWITCH_OUT: ship, jump object, and with RandomJumps on the server optionally the destination system
    /// as a third dword (FRpcServerSystemSwitchOutPacket; the RandomJumps client hook reads it when 12 bytes remain).
    /// </summary>
    public const int SystemSwitchOut = 0x21;
    /// <summary>
    /// SYSTEM_SWITCH_IN: object, type bits of the arrival object (0x40 jump gate, 0x800 jump hole), position,
    /// orientation as four floats w, x, y, z (FRpcServerSystemSwitchInPacket).
    /// </summary>
    public const int SystemSwitchIn = 0x22;
    /// <summary>GFDESTROYNEWSBROADCAST: base, key.</summary>
    public const int GfDestroyNewsBroadcast = 0x14;
    /// <summary>REQUESTCREATESHIPRESP: success, ship ID.</summary>
    public const int RequestCreateShipResp = 0x27;
    /// <summary>Server notification of cargo objects in space.</summary>
    public const int CreateLoot = 0x28;
    /// <summary>SETCASH: money.</summary>
    public const int SetCash = 0x30;
    /// <summary>
    /// CREATEGUIDED: u16 small archetype ID, owner, u16 sub-object, target, u16 target sub-object, object,
    /// position, quaternion as four bytes (FRpcServerCreateGuidedPacket).
    /// </summary>
    public const int CreateGuided = 0x37;
    /// <summary>PLAYERLIST: kind (0 clear, 1 add, 2 remove), client ID, flag, u8 length with NUL, UTF-16 name.</summary>
    public const int PlayerList = 0x52;
}

/// <summary>Opcodes of the COMMON channel that the bot uses.</summary>
internal static class CommonOp
{
    /// <summary>UPDATEOBJECT: position and orientation of a ship.</summary>
    public const int UpdateObject = 0x01;
    /// <summary>FIREWEAPON: ship, flags, target position, gun count, gun sub-object IDs (FRpcFireWeaponPacket).</summary>
    public const int FireWeapon = 0x02;
    /// <summary>CHATMSG: RDL text, target, sender.</summary>
    public const int ChatMsg = 0x05;
}

/// <summary>
/// Types of the 8-byte records {type, player ID} on <see cref="ChatId.GroupControl"/>
/// (ChatGroup_Send on the server, NnGroupControl::HandleInviteMessage on the client).
/// </summary>
internal static class GroupMessage
{
    /// <summary>Client to server: invite the player in the record; founds a group if there is none.</summary>
    public const uint Invite = 0;
    /// <summary>Client to server: accept the invitation of the player in the record.</summary>
    public const uint Join = 2;
    /// <summary>Server to client: the player in the record invites this client.</summary>
    public const uint Invited = 4;
    /// <summary>Server to client: joined the group of the player in the record.</summary>
    public const uint Joined = 5;
    /// <summary>Server to client: this client left the group or was removed from it.</summary>
    public const uint RemovedFromGroup = 7;
    /// <summary>Server to client: the invitation is no longer valid.</summary>
    public const uint NotInvited = 0xd;
    /// <summary>Server to client: already a member of that group.</summary>
    public const uint AlreadyMember = 0xe;
    /// <summary>Server to client: blocked by a running mission.</summary>
    public const uint BlockedByMission = 0xf;
    /// <summary>Server to client: the group already has 8 members.</summary>
    public const uint GroupFull = 0x10;
}

/// <summary>Readable packet names for log output.</summary>
public static class PacketNames
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [0x0320] = "CLIENT_MINEASTEROID", [0x0303] = "CLIENT_MUNCOLLISION",
        [0x0101] = "COMMON_UPDATEOBJECT", [0x0102] = "COMMON_FIREWEAPON", [0x0104] = "COMMON_SETTARGET",
        [0x0105] = "COMMON_CHATMSG", [0x0108] = "COMMON_ACTIVATEEQUIP", [0x010e] = "COMMON_ACTIVATECRUISE",
        [0x010f] = "COMMON_GOTRADELANE", [0x0110] = "COMMON_STOPTRADELANE", [0x0111] = "COMMON_SET_WEAPON_GROUP",
        [0x0112] = "COMMON_PLAYER_TRADE", [0x0113] = "COMMON_SET_VISITED_STATE", [0x0114] = "COMMON_JETTISONCARGO",
        [0x0115] = "COMMON_ACTIVATETHRUSTERS", [0x0116] = "COMMON_REQUEST_BEST_PATH",
        [0x0117] = "COMMON_REQUEST_GROUP_POSITIONS", [0x0118] = "COMMON_REQUEST_PLAYER_STATS",
        [0x0119] = "COMMON_SET_MISSION_LOG", [0x011a] = "COMMON_REQUEST_RANK_LEVEL", [0x011b] = "COMMON_POP_UP_DIALOG",
        [0x011c] = "COMMON_SET_INTERFACE_STATE", [0x011d] = "COMMON_TRACTOROBJECTS",
        [0x0201] = "SERVER_CONNECTRESPONSE", [0x0202] = "SERVER_LOGINRESPONSE", [0x0203] = "SERVER_CHARACTERINFO",
        [0x0204] = "SERVER_CREATESHIP", [0x0205] = "SERVER_DAMAGEOBJECT", [0x0206] = "SERVER_DESTROYOBJECT",
        [0x0207] = "SERVER_LAUNCH", [0x0208] = "SERVER_CHARSELECTVERIFIED", [0x020a] = "SERVER_ACTIVATEOBJECT",
        [0x020b] = "SERVER_LAND", [0x020d] = "SERVER_SETSTARTROOM", [0x020e] = "SERVER_GFCOMPLETENEWSBROADCASTLIST",
        [0x020f] = "SERVER_GFCOMPLETECHARLIST", [0x0210] = "SERVER_GFCOMPLETEMISSIONCOMPUTERLIST",
        [0x0211] = "SERVER_GFCOMPLETESCRIPTBEHAVIORLIST", [0x0213] = "SERVER_GFCOMPLETEAMBIENTSCRIPTLIST",
        [0x0214] = "SERVER_GFDESTROYNEWSBROADCAST", [0x021e] = "SERVER_GFUPDATENEWSBROADCAST",
        [0x0221] = "SERVER_SYSTEM_SWITCH_OUT", [0x0222] = "SERVER_SYSTEM_SWITCH_IN", [0x0223] = "SERVER_SETSHIPARCH",
        [0x0224] = "SERVER_SETEQUIPMENT", [0x0225] = "SERVER_SETCARGO", [0x0226] = "SERVER_GFUPDATECHAR",
        [0x0227] = "SERVER_REQUESTCREATESHIPRESP", [0x0228] = "SERVER_CREATELOOT", [0x0229] = "SERVER_SETREPUTATION",
        [0x022a] = "SERVER_ADJUSTATTITUDE", [0x022b] = "SERVER_SETGROUPFEELINGS", [0x022c] = "SERVER_CREATEMINE",
        [0x022d] = "SERVER_CREATECOUNTER", [0x022e] = "SERVER_SETADDITEM", [0x022f] = "SERVER_SETREMOVEITEM",
        [0x0230] = "SERVER_SETCASH", [0x0237] = "SERVER_CREATEGUIDED", [0x0242] = "SERVER_CREATESOLAR",
        [0x0248] = "SERVER_SETCOLLISIONGROUPS", [0x0249] = "SERVER_SETHULLSTATUS", [0x024f] = "SERVER_SENDCOMM",
        [0x0252] = "SERVER_PLAYERLIST", [0x0253] = "SERVER_FORMATION_UPDATE", [0x0254] = "SERVER_MISCOBJUPDATE",
        [0x0255] = "SERVER_OBJECTCARGOUPDATE", [0x0256] = "SERVER_SENDNNMESSAGE", [0x0257] = "SERVER_SET_MUSIC",
    };

    /// <summary>Returns the packet name, or <c>chN/0xNN</c> if it is unknown.</summary>
    /// <param name="channel">Channel.</param>
    /// <param name="opcode">Opcode.</param>
    /// <returns>Name for output.</returns>
    public static string Name(int channel, int opcode) =>
        Names.TryGetValue((channel << 8) | opcode, out var n) ? n : $"ch{channel}/0x{opcode:x2}";
}
