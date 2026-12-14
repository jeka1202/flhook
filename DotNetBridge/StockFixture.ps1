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
