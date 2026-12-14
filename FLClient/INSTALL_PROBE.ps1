param([switch]$Remove)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location -LiteralPath $root
if (Get-Process -Name Freelancer,flserver -ErrorAction SilentlyContinue) { throw 'Close Freelancer and FLServer first.' }
$exe = Join-Path $root 'Freelancer.exe'
$ini = Join-Path $root 'dacom.ini'
$dll = Join-Path $root 'FLClientProbe.dll'
function HashFile($name) {
    $sha = [Security.Cryptography.SHA256]::Create()
    $stream = [IO.File]::OpenRead($name)
    try { return [BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant() }
    finally { $stream.Dispose(); $sha.Dispose() }
}
if (!(Test-Path -LiteralPath $ini -PathType Leaf)) { throw 'Extract into the client EXE folder.' }
$enc = [Text.Encoding]::GetEncoding(28591)
$text = $enc.GetString([IO.File]::ReadAllBytes($ini))
$line = '(?im)^[ \t]*FLClientProbe\.dll[ \t]*(?:;[^\r\n]*)?(?:\r?\n|$)'
if ($Remove) {
    $next = [regex]::Replace($text,$line,'')
    if ($next -eq $text) { Write-Host 'Probe is not installed.'; exit 0 }
} else {
    if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'FLClientProbe.dll missing.' }
    if ((HashFile $exe) -ne '74e21e7ee177d605f73361149d552381ebd8693b6ac25dcc4e110677ba778f9a') { throw 'Freelancer.exe SHA256 mismatch.' }
    if ((HashFile (Join-Path $root 'dacom.dll')) -ne '1c2c809d8710a1cbedf37be750d03f1464475d7b790652b5a914b392bf297abb') { throw 'dacom.dll SHA256 mismatch.' }
    if ([regex]::IsMatch($text,$line)) { Write-Host 'Probe already installed.'; exit 0 }
    $sections = [regex]::Matches($text,'(?im)^[ \t]*\[Libraries\][ \t]*(?:;[^\r\n]*)?\r?\n')
    if ($sections.Count -ne 1) { throw 'Expected exactly one DACOM Libraries section.' }
    $section = $sections[0]
    $nl = if ($section.Value.EndsWith([string]([char]13)+[char]10)) { [string]([char]13)+[char]10 } else { [string]([char]10) }
    $next = $text.Insert($section.Index+$section.Length,"FLClientProbe.dll"+$nl)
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
if ($Remove) { Write-Host 'Probe disabled. Original ini backup preserved.' }
else { Write-Host 'Probe installed. Launch the client and visit a dealer. See FLClientProbe.log.' }
