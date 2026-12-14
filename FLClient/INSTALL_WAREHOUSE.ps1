param([switch]$Remove)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $root
if (Get-Process -Name Freelancer,flserver -ErrorAction SilentlyContinue) { throw 'Close Freelancer and FLServer first.' }
$exe = Join-Path $root 'Freelancer.exe'
$ini = Join-Path $root 'dacom.ini'
$dll = Join-Path $root 'FLClientWarehouse.dll'
function HashFile($name) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($name)
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
    finally { $stream.Dispose(); $sha.Dispose() }
}
if (!(Test-Path -LiteralPath $ini -PathType Leaf)) { throw 'Extract into the client EXE folder.' }
$enc = [Text.Encoding]::GetEncoding(28591)
$text = $enc.GetString([IO.File]::ReadAllBytes($ini))
$line = '(?im)^[ \t]*FLClientWarehouse\.dll[ \t]*(?:;[^\r\n]*)?(?:\r?\n|$)'
if ($Remove) {
    $next = [regex]::Replace($text,$line,'')
    if ($next -eq $text) { Write-Host 'Warehouse is not installed.'; exit 0 }
} else {
    if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'FLClientWarehouse.dll missing.' }
    if ((HashFile $exe) -ne '74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a') { throw 'Freelancer.exe SHA256 mismatch.' }
    if ((HashFile (Join-Path $root 'dacom.dll')) -ne '1c2c809d8710a1cbedf37be750d03f1464475d7b790652b5a914b392bf297abb') { throw 'dacom.dll SHA256 mismatch.' }
        if ((HashFile (Join-Path $root 'common.dll')) -ne '4e7cf29c3166291b08b15fc51307b25fc726e7fdf502c4995c49f29bb25a485e') { throw 'common.dll SHA256 mismatch.' }
    if ((HashFile (Join-Path $root 'remoteserver.dll')) -ne 'ffc0f1025c18b99f7c5bb965d3a12da33ac4995d5276d7abcffc940b0cad5c3f') { throw 'remoteserver.dll SHA256 mismatch.' }
    # Disable the old probe in the same transaction. It owns the same UI slots.
    $text = [regex]::Replace($text,'(?im)^[ \t]*FLClientProbe\.dll[ \t]*(?:;[^\r\n]*)?(?:\r?\n|$)','')
    $text = [regex]::Replace($text,$line,'')
    $sections = [regex]::Matches($text,'(?im)^[ \t]*\[Libraries\][ \t]*(?:;[^\r\n]*)?\r?\n')
    if ($sections.Count -ne 1) { throw 'Expected exactly one DACOM Libraries section.' }
    $section = $sections[0]
    $nl = if ($section.Value.EndsWith([string]([char]13)+[char]10)) { [string]([char]13)+[char]10 } else { [string]([char]10) }
    $next = $text.Insert($section.Index+$section.Length,"FLClientWarehouse.dll"+$nl)
}
$backup = $ini+'.flclient-original'
if (!(Test-Path -LiteralPath $backup)) { [IO.File]::Copy($ini,$backup,$false) }
$operation = $ini+'.flclient-'+[Guid]::NewGuid().ToString('N')
$tmp = $operation+'.tmp'
$rollback = $operation+'.bak'
try {
    [IO.File]::WriteAllBytes($tmp,$enc.GetBytes($next))
    # Windows PowerShell can marshal a null string as an empty path.
    # Use an explicit unique backup in the same directory instead.
    [IO.File]::Replace($tmp,$ini,$rollback)
    if (Test-Path -LiteralPath $rollback) { Remove-Item -LiteralPath $rollback -Force -ErrorAction SilentlyContinue }
} finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp -Force } }
if ($Remove) { Write-Host 'Warehouse disabled. Original ini backup preserved.' }
else { Write-Host 'Warehouse installed. Launch the client and visit a dealer. See FLClientWarehouse.log.' }
