using System.Globalization;

namespace FLTestClient;

/// <summary>Severity of a log message; decides e.g. the colour in the GUI.</summary>
public enum LogLevel
{
    /// <summary>Normal progress (login, packets).</summary>
    Info,
    /// <summary>Notable event (docked, landed, chat sent).</summary>
    Event,
    /// <summary>Success (launched, in space).</summary>
    Success,
    /// <summary>Error (rejected, disconnected, failed).</summary>
    Error,
}

/// <summary>
/// Translatable texts of the core (bot log, command line, error messages).
/// English is the default and fallback, German the second language.
/// </summary>
/// <remarks>
/// Texts are composite format strings (<see cref="string.Format(IFormatProvider, string, object[])"/>).
/// A missing key returns the key itself so that gaps are easy to spot.
/// </remarks>
public static class Texts
{
    /// <summary>Supported languages as ISO codes.</summary>
    public static readonly IReadOnlyList<string> Languages = new[] { "en", "de" };

    private static string language = "en";

    /// <summary>Active language (<c>en</c> or <c>de</c>). Unknown codes fall back to English.</summary>
    public static string Language
    {
        get => language;
        set => language = value?.ToLowerInvariant() == "de" ? "de" : "en";
    }

    /// <summary>Culture of the active language for number and time formats.</summary>
    public static CultureInfo Culture
    {
        get
        {
            try
            {
                return CultureInfo.GetCultureInfo(Language == "de" ? "de-DE" : "en-US");
            }
            catch (CultureNotFoundException)
            {
                // Globalization-invariant hosts only know the invariant culture.
                return CultureInfo.InvariantCulture;
            }
        }
    }

    private static readonly Dictionary<string, (string En, string De)> Table = new()
    {
        // Bot log
        ["Bot.Connecting"] = ("connecting to {0}:{1} (account {2})", "verbinde mit {0}:{1} (Account {2})"),
        ["Bot.Connected"] = ("DirectPlay connected, waiting for CONNECTRESPONSE", "DirectPlay verbunden, warte auf CONNECTRESPONSE"),
        ["Bot.WrongPassword"] = ("connection rejected: server password missing or wrong", "Verbindung abgelehnt: Server-Passwort fehlt oder ist falsch"),
        ["Bot.ConnectFailed"] = ("connection failed: HRESULT 0x{0:X8}", "Verbindung fehlgeschlagen: HRESULT 0x{0:X8}"),
        ["Bot.ServerOnOtherPort"] = ("a Freelancer server answers on {0} port {1}, not on the configured port {2} - change the port",
                                     "ein Freelancer-Server antwortet auf {0} Port {1}, nicht auf dem eingestellten Port {2} - Port ändern"),
        ["Bot.NoServerFound"] = ("no Freelancer server answers on {0}, ports {1}-{2} (server running? address? firewall?)",
                                 "kein Freelancer-Server antwortet auf {0}, Ports {1}-{2} (läuft der Server? Adresse? Firewall?)"),
        ["Bot.ServerDisconnected"] = ("disconnected by server (0x{0:X8})", "Verbindung vom Server getrennt (0x{0:X8})"),
        ["Bot.DecodeError"] = ("decode error {0}: {1}", "Dekodierfehler {0}: {1}"),
        ["Bot.ConnectResponse"] = ("CONNECTRESPONSE: client ID {0}", "CONNECTRESPONSE: Client-ID {0}"),
        ["Bot.SetStartRoom"] = ("SETSTARTROOM: base 0x{0:X8}, room 0x{1:X8}", "SETSTARTROOM: Basis 0x{0:X8}, Raum 0x{1:X8}"),
        ["Bot.NewsDestroy"] = ("GFDESTROYNEWSBROADCAST base 0x{0:X8} key {1}", "GFDESTROYNEWSBROADCAST Basis 0x{0:X8} Key {1}"),
        ["Bot.ShipDestroyed"] = ("own ship destroyed", "eigenes Schiff zerstört"),
        ["Bot.AccountBusy"] = ("account still logged in, retrying in 10 s", "Account noch angemeldet, neuer Versuch in 10 s"),
        ["Bot.LoginRejected"] = ("login rejected (status {0})", "Login abgelehnt (Status {0})"),
        ["Bot.LoggedIn"] = ("logged in", "eingeloggt"),
        ["Bot.CharacterInfo"] = ("CHARACTERINFO: {0} character(s){1}", "CHARACTERINFO: {0} Charakter(e){1}"),
        ["Bot.CreateFailed"] = ("character was not created (name taken or invalid?)", "Charakter wurde nicht angelegt (Name vergeben oder ungültig?)"),
        ["Bot.Creating"] = ("creating character '{0}' ({1}, {2}, {3}, {4})", "lege Charakter '{0}' an ({1}, {2}, {3}, {4})"),
        ["Bot.Selecting"] = ("selecting character '{0}' ({1})", "wähle Charakter '{0}' ({1})"),
        ["Bot.CharSelectVerified"] = ("CHARSELECTVERIFIED (server time {0:F1})", "CHARSELECTVERIFIED (Serverzeit {0:F1})"),
        ["Bot.ServerCharSelect"] = ("character selection by server (beam?)", "Charakterwahl vom Server (Beam?)"),
        ["Bot.Docked"] = ("docked at {0}", "angedockt auf {0}"),
        ["Bot.Launching"] = ("launching (REQUESTCREATESHIP)", "starte (REQUESTCREATESHIP)"),
        ["Bot.SavedInSpace"] = ("character is in space ({0}), REQUESTCREATESHIP", "Charakter ist im All ({0}), REQUESTCREATESHIP"),
        ["Bot.CreateShipRejected"] = ("REQUESTCREATESHIP rejected", "REQUESTCREATESHIP abgelehnt"),
        ["Bot.Launched"] = ("LAUNCH: ship {0}, position ({1:F0}, {2:F0}, {3:F0})", "LAUNCH: Schiff {0}, Position ({1:F0}, {2:F0}, {3:F0})"),
        ["Bot.Landed"] = ("LAND at {0}", "LAND auf {0}"),
        ["Bot.JumpOut"] = ("SYSTEM_SWITCH_OUT through {0} to {1}{2}", "SYSTEM_SWITCH_OUT durch {0} nach {1}{2}"),
        ["Bot.JumpOutFromServer"] = (" (system from the packet, RandomJumps)", " (System aus dem Paket, RandomJumps)"),
        ["Bot.JumpDestinationUnknown"] = ("destination system of jump object {0} unknown (no DATA folder loaded and no system in the packet)",
                                          "Zielsystem von Sprungobjekt {0} unbekannt (kein DATA-Ordner geladen und kein System im Paket)"),
        ["Bot.JumpOutComplete"] = ("jump tunnel done, SYSTEM_SWITCH_OUT_COMPLETE sent", "Sprungtunnel fertig, SYSTEM_SWITCH_OUT_COMPLETE gesendet"),
        ["Bot.JumpIn"] = ("SYSTEM_SWITCH_IN in {0}: position ({1:F0}, {2:F0}, {3:F0})", "SYSTEM_SWITCH_IN in {0}: Position ({1:F0}, {2:F0}, {3:F0})"),
        ["Bot.JumpInComplete"] = ("jump-in done, JUMPINCOMPLETE sent", "Sprung-Ankunft fertig, JUMPINCOMPLETE gesendet"),
        ["Bot.JumpArrived"] = ("system switch done, in space in {0}", "Systemwechsel fertig, im All in {0}"),
        ["Bot.JumpInMissing"] = ("no SYSTEM_SWITCH_IN {0:F0} s after SYSTEM_SWITCH_OUT_COMPLETE", "kein SYSTEM_SWITCH_IN {0:F0} s nach SYSTEM_SWITCH_OUT_COMPLETE"),
        ["Bot.Says"] = ("says: {0}", "sagt: {0}"),
        ["Bot.GroupInvited"] = ("group invitation from {0}", "Gruppeneinladung von {0}"),
        ["Bot.GroupJoined"] = ("joined the group of {0}", "Gruppe von {0} beigetreten"),
        ["Bot.GroupLeft"] = ("left the group", "Gruppe verlassen"),
        ["Bot.GroupInviting"] = ("inviting {0} to the group", "lade {0} in die Gruppe ein"),
        ["Bot.GroupJoinFailed"] = ("could not join the group (type {0})", "Gruppenbeitritt fehlgeschlagen (Typ {0})"),
        ["Bot.SendFailed"] = ("send failed (not connected)", "Senden fehlgeschlagen (nicht verbunden)"),
        ["Bot.Respawn"] = ("respawning (character selection)", "Respawn (Charakterwahl)"),
        ["Bot.CycleLogout"] = ("session cycle: logging out, back in {0:F0} s", "Sitzungszyklus: melde mich ab, zurück in {0:F0} s"),
        ["Bot.Damaged"] = ("hit by object {0} (cause {1}), hit points per part: {2}", "Treffer von Objekt {0} (Ursache {1}), Trefferpunkte je Teil: {2}"),
        ["Bot.DamagedDestroyed"] = ("hit by object {0} (cause {1}), destroyed, hit points per part: {2}",
                                    "Treffer von Objekt {0} (Ursache {1}), zerstört, Trefferpunkte je Teil: {2}"),
        ["Bot.GuidedIncoming"] = ("guided munition {0} from object {1} (small archetype ID {2}) targets this bot; a bot does not report guided hits",
                                  "Lenkwaffe {0} von Objekt {1} (kleine Archetyp-ID {2}) zielt auf diesen Bot; ein Bot meldet Lenkwaffentreffer nicht"),
        ["Bot.HitReported"] = ("MUNCOLLISION sent: target {0}, munition 0x{1:X8}, part {2}", "MUNCOLLISION gesendet: Ziel {0}, Munition 0x{1:X8}, Teil {2}"),
        ["Bot.HitNotInSpace"] = ("cannot report a hit: not in space", "kann keinen Treffer melden: nicht im All"),
        ["Bot.KnownObject"] = ("object {0} at ({1:F0}, {2:F0}, {3:F0}), {4:F0} m away", "Objekt {0} bei ({1:F0}, {2:F0}, {3:F0}), {4:F0} m entfernt"),
        ["Bot.NoKnownObjects"] = ("no other player ship known yet (the server only forwards position updates of players)",
                                  "noch kein anderes Spielerschiff bekannt (der Server leitet nur Positionen von Spielern weiter)"),
        ["Bot.NoTarget"] = ("no target: {0}", "kein Ziel: {0}"),
        ["Bot.Guns"] = ("{0} gun(s): {1}; power plant {2:F0} capacity, {3:F0}/s", "{0} Geschütz(e): {1}; Reaktor {2:F0} Kapazität, {3:F0}/s"),
        ["Bot.NoGuns"] = ("no usable guns mounted (or gun data missing)", "keine nutzbaren Geschütze montiert (oder Waffendaten fehlen)"),
        ["Bot.NoWeaponData"] = ("cannot fire: no DATA folder set, gun data unknown", "kann nicht feuern: kein DATA-Ordner gesetzt, Waffendaten unbekannt"),
        ["Bot.FireStarted"] = ("firing at object {0}: {1} volley(s) from {2} gun(s)", "feuere auf Objekt {0}: {1} Salve(n) aus {2} Geschütz(en)"),
        ["Bot.FireDone"] = ("last volley at object {0} fired", "letzte Salve auf Objekt {0} abgefeuert"),
        ["Bot.OutOfRange"] = ("target out of range for {0}: {1:F0} m, reach {2:F0} m; no hit reported",
                              "Ziel außer Reichweite für {0}: {1:F0} m, Reichweite {2:F0} m; kein Treffer gemeldet"),
        ["Bot.StartFailed"] =("start failed: {0}", "Start fehlgeschlagen: {0}"),
        ["Bot.TickError"] = ("error in tick: {0}", "Fehler im Takt: {0}"),
        ["Manager.Error"] = ("error: {0}", "Fehler: {0}"),

        // Core error messages
        ["Error.HResult"] = ("{0} failed: HRESULT 0x{1:X8}", "{0} fehlgeschlagen: HRESULT 0x{1:X8}"),
        ["Error.NoDirectPlay"] = ("CoCreateInstance(DirectPlay8Client) - is the Windows feature DirectPlay enabled?",
                                  "CoCreateInstance(DirectPlay8Client) - ist DirectPlay als Windows-Feature aktiv?"),
        ["Error.UniverseMissing"] = ("universe.ini not found", "universe.ini nicht gefunden"),
        ["Error.AdminRejected"] = ("FLHook login rejected: {0}", "FLHook-Anmeldung abgelehnt: {0}"),
        ["Error.AdminTimeout"] = ("(timeout)", "(Zeitüberschreitung)"),

        // Bot states (short, for lists)
        ["State.Offline"] = ("Waiting", "Wartet"),
        ["State.Connecting"] = ("Connecting", "Verbinde"),
        ["State.LoggingIn"] = ("Login", "Login"),
        ["State.CharacterMenu"] = ("Character menu", "Charakterwahl"),
        ["State.Selecting"] = ("Loading character", "Lade Charakter"),
        ["State.InBase"] = ("Docked", "Gedockt"),
        ["State.Launching"] = ("Launching", "Startet"),
        ["State.InSpace"] = ("In space", "Im All"),
        ["State.Jumping"] = ("Jumping", "Springt"),
        ["State.Disconnected"] = ("Disconnected", "Getrennt"),
        ["State.Failed"] = ("Error", "Fehler"),

        // Command line
        ["Cli.Usage"] = (
            """
            FLTestClient - headless Freelancer client for testing a local FLServer/FLHook

              FLTestClient [options]

              --server HOST[:PORT]   server (default: first local IPv4 address, port 2302)
              --password PW          session password of the server
              --flserver-cfg FILE    read the session password from FLServer.cfg (Accts\MultiPlayer\FLServer.cfg)
              --count N              number of bots (default 1)
              --start K              first bot number (default 1)
              --account PREFIX       account prefix (default fltest -> fltest-001, ...)
              --name PREFIX          character prefix (default TestBot -> TestBot01, ...)
              --launch               launch automatically after every docking
              --say TEXT             say once after login (e.g. "/help"), may be repeated
              --duration SEC         disconnect and exit after SEC seconds (default: interactive)
              --stagger SEC          delay between connections (default 0.5)
              --data FOLDER          DATA folder of the server for base/system names (universe.ini)
              --faction/--base/--package/--pilot NICK   values for new characters (newcharacter.ini)
              --circle [R[:S]]       fly a circle in space, radius R m, speed S m/s (default 600:80)
              --cycle MIN-MAX:OFF    log out after MIN..MAX s online, back after OFF s (e.g. 120-300:30)
              --chat-interval SEC    send a random chat-script line every SEC seconds
              --chat-line TEXT       a line of the chat script (text or FLHook command), may be repeated
              --no-group-join        do not accept group invitations
              --no-replies           do not answer players in chat
              --reply-chance PCT     chance to answer local/system chat without a mention (default 30)
              --reply-line TEXT      an answer instead of the built-in ones ({name} = sender), may be repeated
              --greet                one bot greets real players privately when they log in
              --approach SEC         one bot writes to a random real player about every SEC seconds
              --invite               the bot that writes also invites the player to its group
              --contact-line TEXT    a line for --greet/--approach ({name} = player), may be repeated
              --lang en|de           language of the output (default en)
              --verbose              log every received packet
              --commands FILE        run new lines of this file as commands (for background use)
              --hash NICK            print the FL hash (CreateID) of a nickname

            Commands (TARGET = bot number or "all"):
              list | say TARGET TEXT | tell TARGET CLIENT TEXT | launch TARGET | reconnect TARGET | stop TARGET | quit
              objects TARGET                     list the other player ships the bot knows (ID, distance)
              fire TARGET VICTIM [VOLLEYS] [shield]  fire the mounted guns at VICTIM (needs --data);
                                                 shield = report hits on the shield instead of the hull
              hit TARGET VICTIM MUNITION [COUNT] report COUNT hits of MUNITION (nickname of a [Munition]
                                                 or 0x hash) on VICTIM = object ID, "bot:N" or "nearest",
                                                 as the client of a shooter does for gun hits (PvP tests)
            """,
            """
            FLTestClient - kopfloser Freelancer-Client für Tests gegen einen lokalen FLServer/FLHook

              FLTestClient [Optionen]

              --server HOST[:PORT]   Server (Standard: erste lokale IPv4-Adresse, Port 2302)
              --password PW          Session-Passwort des Servers
              --flserver-cfg DATEI   Session-Passwort aus FLServer.cfg lesen (Accts\MultiPlayer\FLServer.cfg)
              --count N              Anzahl Bots (Standard 1)
              --start K              erste Bot-Nummer (Standard 1)
              --account PREFIX       Account-Präfix (Standard fltest -> fltest-001, ...)
              --name PREFIX          Charakter-Präfix (Standard TestBot -> TestBot01, ...)
              --launch               nach jedem Andocken automatisch starten
              --say TEXT             nach dem Einloggen einmal sagen (z.B. "/help"), mehrfach erlaubt
              --duration SEK         nach SEK Sekunden trennen und beenden (Standard: interaktiv)
              --stagger SEK          Abstand zwischen Verbindungen (Standard 0.5)
              --data ORDNER          DATA-Ordner des Servers für Basis-/Systemnamen (universe.ini)
              --faction/--base/--package/--pilot NICK   Werte für neue Charaktere (newcharacter.ini)
              --circle [R[:S]]       im All im Kreis fliegen, Radius R m, Tempo S m/s (Standard 600:80)
              --cycle MIN-MAX:OFF    nach MIN..MAX s online abmelden, nach OFF s zurück (z.B. 120-300:30)
              --chat-interval SEK    alle SEK Sekunden eine zufällige Chat-Skript-Zeile senden
              --chat-line TEXT       eine Zeile des Chat-Skripts (Text oder FLHook-Befehl), mehrfach erlaubt
              --no-group-join        Gruppeneinladungen nicht annehmen
              --no-replies           Spielern im Chat nicht antworten
              --reply-chance PROZ    Chance, im Lokal-/Systemchat ohne Erwähnung zu antworten (Standard 30)
              --reply-line TEXT      Antwort statt der eingebauten ({name} = Absender), mehrfach erlaubt
              --greet                ein Bot begrüßt echte Spieler beim Einloggen privat
              --approach SEK         ein Bot schreibt etwa alle SEK Sekunden einen zufälligen echten Spieler an
              --invite               der schreibende Bot lädt den Spieler auch in seine Gruppe ein
              --contact-line TEXT    eine Zeile für --greet/--approach ({name} = Spieler), mehrfach erlaubt
              --lang en|de           Sprache der Ausgabe (Standard en)
              --verbose              jedes empfangene Paket protokollieren
              --commands DATEI       neue Zeilen dieser Datei als Befehle ausführen (für Hintergrundbetrieb)
              --hash NICK            FL-Hash (CreateID) eines Nicknames ausgeben

            Befehle (ZIEL = Bot-Nummer oder "all"):
              list | say ZIEL TEXT | tell ZIEL CLIENT TEXT | launch ZIEL | reconnect ZIEL | stop ZIEL | quit
              objects ZIEL                       die anderen Spielerschiffe auflisten, die der Bot kennt (ID, Abstand)
              fire ZIEL OPFER [SALVEN] [shield]  mit den montierten Geschützen auf OPFER feuern (braucht --data);
                                                 shield = Treffer auf den Schild statt die Hülle melden
              hit ZIEL OPFER MUNITION [ANZAHL]   ANZAHL Treffer von MUNITION (Nickname einer [Munition]
                                                 oder 0x-Hash) auf OPFER = Objekt-ID, "bot:N" oder "nearest"
                                                 melden, wie es der Client eines Schützen bei Geschütztreffern tut (PvP-Tests)
            """),
        ["Cli.Commands"] = ("Commands: list | say TARGET TEXT | tell TARGET CLIENT TEXT | launch TARGET | reconnect TARGET | stop TARGET | objects TARGET | fire TARGET VICTIM [VOLLEYS] [shield] | hit TARGET VICTIM MUNITION [COUNT] | quit",
                            "Befehle: list | say ZIEL TEXT | tell ZIEL CLIENT TEXT | launch ZIEL | reconnect ZIEL | stop ZIEL | objects ZIEL | fire ZIEL OPFER [SALVEN] [shield] | hit ZIEL OPFER MUNITION [ANZAHL] | quit"),
        ["Cli.NeedsValue"] = ("{0} needs a value", "{0} braucht einen Wert"),
        ["Cli.UnknownOption"] = ("Unknown option {0}", "Unbekannte Option {0}"),
        ["Cli.NotFlserverCfg"] = ("{0} is not an FLServer.cfg", "{0} ist keine FLServer.cfg"),
        ["Cli.Chat"] = ("chat (from 0x{0:X}): {1}", "Chat (von 0x{0:X}): {1}"),
        ["Cli.Finished"] = ("Finished: {0}/{1} bots without errors.", "Beendet: {0}/{1} Bots ohne Fehler."),
    };

    /// <summary>Returns a translated, formatted text in the active language.</summary>
    /// <param name="key">Key, e.g. <c>Bot.Connecting</c>.</param>
    /// <param name="args">Values for the placeholders.</param>
    /// <returns>The text; the key itself if it is unknown.</returns>
    public static string Get(string key, params object?[] args)
    {
        if (!Table.TryGetValue(key, out var t))
            return key;
        string format = Language == "de" && t.De.Length > 0 ? t.De : t.En;
        return args.Length == 0 ? format : string.Format(Culture, format, args);
    }

    /// <summary>Short text for a bot state.</summary>
    /// <param name="state">State.</param>
    /// <returns>For example "In space" or "Im All".</returns>
    public static string StateLabel(BotState state) => Get($"State.{state}");
}
