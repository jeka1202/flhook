param([Parameter(Mandatory=$true)][string]$Root,[switch]$Verify)
$ErrorActionPreference='Stop'
$ascii=[Text.Encoding]::ASCII
$folder=Join-Path $Root 'accounts\fixture'
$encoded=Join-Path $folder 'pilot2.fl'
function Transform([byte[]]$bytes,[bool]$encode) {
    $key=$ascii.GetBytes('Gene')
    if($encode){$res=New-Object byte[] ($bytes.Length+4);[Array]::Copy($ascii.GetBytes('FLS1'),$res,4);$start=4;$offset=0}
    else{$res=New-Object byte[] ($bytes.Length-4);$start=0;$offset=4}
    for($i=0;$i -lt ($bytes.Length-$offset);$i++){
        $res[$i+$start]=[byte]($bytes[$i+$offset] -bxor ((($key[$i%4]+$i) -band 255) -bor 128))
    }
    return ,$res
}
if($Verify){
    $b=[IO.File]::ReadAllBytes($encoded)
    if($ascii.GetString($b,0,4) -ne 'FLS1'){throw 'Encoding changed'}
    $plain=$ascii.GetString((Transform $b $false))
    if($plain.Contains('tstamp = 0,0') -or !$plain.Contains('name = CI Pilot 2') -or !$plain.Contains('money = 54321')){throw 'Encoded save refresh failed'}
    $backups=Get-ChildItem -LiteralPath (Join-Path $Root 'FLHook.NET\Data\MiscellaneousCommands\MiscellaneousCommands\refresh-backups') -Recurse -Filter 'pilot2.fl'
    if(@($backups).Count -lt 1){throw 'No encoded original backup'}
    $old=$ascii.GetString((Transform ([IO.File]::ReadAllBytes($backups[0].FullName)) $false))
    if(!$old.Contains('tstamp = 0,0')){throw 'Original backup modified'}
    Write-Host 'PASS: encoded FLS1 preserved, timestamp updated, original backup retained'
    exit 0
}
[IO.File]::WriteAllBytes($encoded,(Transform ($ascii.GetBytes("[Player]`r`nname = CI Pilot 2`r`ntstamp = 0,0`r`nmoney = 54321`r`n[flhook]`r`nold_count = 99`r`n")) $true))
# Synthetic BINI v1 initialworld.ini with one Group, two entries.
$strings=$ascii.GetBytes("Group`0nickname`0ids_name`0ci_faction`0")
$mem=New-Object IO.MemoryStream
$w=New-Object IO.BinaryWriter($mem)
$w.Write($ascii.GetBytes('BINI'));$w.Write([int]1);$w.Write([int]32)
$w.Write([uint16]0);$w.Write([uint16]2)
$w.Write([uint16]6);$w.Write([byte]1);$w.Write([byte]3);$w.Write([int]24)
$w.Write([uint16]15);$w.Write([byte]1);$w.Write([byte]1);$w.Write([int]0)
if($mem.Position -ne 32){throw 'Bad synthetic BINI offset'}
$w.Write($strings);$w.Flush()
[IO.File]::WriteAllBytes((Join-Path (Split-Path $Root -Parent) 'DATA\initialworld.ini'),$mem.ToArray())
$w.Dispose();$mem.Dispose()

# Enable the candidate modules only in this isolated fixture. Original configs
# are never shipped over the administrator's EXE\flhook_plugins directory.
$plugins=Join-Path $Root 'flhook_plugins'
$data=Join-Path (Split-Path $Root -Parent) 'DATA\equipment'
@'
MarketFucker
PlayerControl
BalanceMagic
Cloak
Alley
NpcControl
DroneBays
MobileDocking
PlayerBases
Events
'@ | Set-Content -Encoding ASCII (Join-Path $Root 'FLHook.NET\PORTS_ENABLED.txt')
@'
[items]
item = fixture_watched
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'alley_mf.cfg')
@'
[BaseGood]
base = li01_01_base
MarketGood = fixture_ore, 0, -1, 150, 500, 0, 1
MarketGood = wh_internal, 0, -1, 150, 500, 0, 1
MarketGood = wh_external, 0, -1, 150, 500, 0, 1
MarketGood = wh_weapon, 0, -1, 150, 500, 0, 1
MarketGood = wh_ammo, 0, -1, 150, 500, 0, 1
'@ | Set-Content -Encoding ASCII (Join-Path $data 'market_commodities.ini')
@'
[Commodity]
nickname = fixture_ore
[Engine]
nickname = wh_internal
[ShieldGenerator]
nickname = wh_external
[Gun]
nickname = wh_weapon
[Munition]
nickname = wh_ammo
ammo_limit = 50
'@ | Set-Content -Encoding ASCII (Join-Path $data 'select_equip.ini')
@'
[Good]
nickname = fixture_watched
category = equipment
[Good]
nickname = fixture_ammo
category = equipment
[Good]
nickname = fixture_nobuy
category = equipment
'@ | Set-Content -Encoding ASCII (Join-Path $data 'goods.ini')
@'
[General]
LocalChatRange = 6000
[NoBuy]
li01_01_base = fixture_nobuy
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'playercntl.cfg')
@'
[Cloak]
nickname = fixture_gun
warmup_time = 0
cooldown_time = 0
hold_size_limit = 0
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'cloak.cfg')
@'
[npcs]
npc = fixture_npc, fixture_ship, fixture_loadout, ci_faction, 0
[fleet]
fleetname = fixture_fleet
fleetmember = fixture_npc, 2
[names]
name = 100
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'alley_npc.cfg')
@'
[DroneArch]
aliasName = fixture_drone
archetype = fixture_ship
loadout = fixture_loadout
[BayArch]
equipmentId = fixture_gun
launchtime = 10
availabledrone = fixture_drone
validtarget = 6
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'dronebays.cfg')
@'
[Config]
allowedmodule = fixture_gun
cargo_capacity_limit = 300
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'dockingmodules.cfg')
@'
[recipe]
nickname = fixture_recipe
produced_item = fixture_ammo
infotext = fixture_recipe
cooking_rate = 3
reqlevel = 0
consumed = fixture_ore, 7
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'base_recipe_items.cfg')
@'
[config]
enabled = 1
[CombatEvent]
id = fixture_event
name = Test Event
objectivemax = 10
system = li01
allowedid = fixture_gun
targetid = fixture_gun
bonusplayer = 100, 2
'@ | Set-Content -Encoding ASCII (Join-Path $plugins 'events.cfg')
