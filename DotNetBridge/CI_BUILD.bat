@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "DIST=%CD%\dist"
set "SMOKE=%CD%\smoke"
mkdir "%DIST%\flhook_plugins" "%DIST%\FLHook.NET\Plugins" "%DIST%\FLHook.NET\Compiled" "%SMOKE%\flhook_plugins"
cl /nologo /LD /O2 /EHsc /MD /D_WIN32_WINNT=0x0601 Bridge.cpp /link /MACHINE:X86 /DEF:Bridge.def /OUT:"%DIST%\flhook_plugins\FLBridge.dll" || exit /b 1
dumpbin /exports "%DIST%\flhook_plugins\FLBridge.dll" > "%DIST%\native-exports.txt" || exit /b 1
findstr /L /C:"?Get_PluginInfo@@YAPAUPLUGIN_INFO@@XZ" "%DIST%\native-exports.txt" >nul || exit /b 1
findstr /L /C:"FLBridge_Register" "%DIST%\native-exports.txt" >nul || exit /b 1
findstr /L /C:"FLBridge_Reply" "%DIST%\native-exports.txt" >nul || exit /b 1
dumpbin /headers "%DIST%\flhook_plugins\FLBridge.dll" | findstr /C:"14C machine (x86)" || exit /b 1
"%CSC%" /nologo /target:library /platform:x86 /optimize+ /out:"%DIST%\FLHook.NET\FLHook.NET.SDK.dll" SDK.cs Extended.cs RawHooks.cs Stock.cs Industry.cs HookExt.cs Telemetry.cs Migration.cs EconomyStore.cs || exit /b 1
"%CSC%" /nologo /target:library /platform:x86 /optimize+ /reference:"%DIST%\FLHook.NET\FLHook.NET.SDK.dll" /out:"%DIST%\FLHook.NET\FLHook.NET.dll" Core.cs RuntimeHost.cs || exit /b 1
python AcquireSqlite.py || exit /b 1
cl /nologo /TC /O2 /LD /MT /D_WIN32_WINNT=0x0601 /DWINVER=0x0601 /DSQLITE_WIN32_MIN_VERSION=0x0601 /DSQLITE_OMIT_LOAD_EXTENSION /DSQLITE_THREADSAFE=1 "/DSQLITE_API=__declspec(dllexport)" sqlite-build\sqlite3.c /link /MACHINE:X86 /SUBSYSTEM:WINDOWS,6.01 /OUT:"%DIST%\FLHook.NET\warehouse_sqlite3.dll" || exit /b 1
dumpbin /headers "%DIST%\FLHook.NET\warehouse_sqlite3.dll" | findstr /C:"14C machine (x86)" || exit /b 1
copy /Y WAREHOUSE_V01.md "%DIST%\WAREHOUSE_V01.md" >nul || exit /b 1
copy /Y WAREHOUSE_UI_PROTOCOL.md "%DIST%\WAREHOUSE_UI_PROTOCOL.md" >nul || exit /b 1
copy /Y WAREHOUSE_V02.md "%DIST%\WAREHOUSE_V02.md" >nul || exit /b 1
copy /Y Welcome.cs "%DIST%\FLHook.NET\Plugins\Welcome.cs" >nul || exit /b 1
copy /Y StockPlugins\*.cs "%DIST%\FLHook.NET\Plugins\" >nul || exit /b 1
mkdir "%DIST%\FLHook.NET\Defaults"
copy /Y DefaultsV04\*.cfg "%DIST%\FLHook.NET\Defaults\" >nul || exit /b 1
copy /Y "..\Binaries\bin-conf\flhook_plugins\laz_help.cfg" "%DIST%\FLHook.NET\Defaults\laz_help.cfg" >nul || exit /b 1
copy /Y STOCK_PLUGINS.md "%DIST%\STOCK_PLUGINS.md" >nul || exit /b 1
copy /Y V04_STOCK.md "%DIST%\V04_STOCK.md" >nul || exit /b 1
copy /Y V041_INDUSTRY.md "%DIST%\V041_INDUSTRY.md" >nul || exit /b 1
copy /Y V042_SERVICES.md "%DIST%\V042_SERVICES.md" >nul || exit /b 1
copy /Y V05_MIGRATION.md "%DIST%\V05_MIGRATION.md" >nul || exit /b 1
copy /Y PORTS_ENABLED.example.txt "%DIST%\FLHook.NET\PORTS_ENABLED.example.txt" >nul || exit /b 1
copy /Y BUILD_PLUGINS.bat "%DIST%\FLHook.NET\BUILD_PLUGINS.bat" >nul || exit /b 1
copy /Y README.md "%DIST%\README.md" >nul || exit /b 1
copy /Y API.md "%DIST%\API.md" >nul || exit /b 1
copy /Y HOOK_CATALOG.md "%DIST%\HOOK_CATALOG.md" >nul || exit /b 1
copy /Y V03_API.md "%DIST%\V03_API.md" >nul || exit /b 1
copy /Y HOOKS.example.txt "%DIST%\FLHook.NET\HOOKS.example.txt" >nul || exit /b 1
copy /Y UNBLOCK.bat "%DIST%\FLHook.NET\UNBLOCK.bat" >nul || exit /b 1
call "%DIST%\FLHook.NET\BUILD_PLUGINS.bat" || exit /b 1
cd /d "%~dp0"
"%CSC%" /nologo /platform:x86 /target:exe /main:WalletBankAdmin /reference:"%DIST%\FLHook.NET\FLHook.NET.SDK.dll" /out:"%DIST%\FLHook.NET\WalletBankAdmin.exe" StockPlugins\WalletBank.cs ..\WalletClient\WalletBankAdmin.cs || exit /b 1
"%CSC%" /nologo /platform:x86 /target:exe /main:WalletBankTests /reference:"%DIST%\FLHook.NET\FLHook.NET.SDK.dll" /out:"%DIST%\FLHook.NET\WalletBankTests.exe" StockPlugins\WalletBank.cs ..\WalletClient\WalletBankTests.cs || exit /b 1
"%DIST%\FLHook.NET\WalletBankTests.exe" || exit /b 1
del /Q "%DIST%\FLHook.NET\WalletBankTests.exe"
cd /d "%~dp0"
cl /nologo /LD /O2 /EHsc /MD SmokeHook.cpp /link /MACHINE:X86 /OUT:"%SMOKE%\FLHook.dll" || exit /b 1
cl /nologo /LD /O2 /EHsc /MD SmokeEngine.cpp /link /MACHINE:X86 /OUT:"%SMOKE%\server.dll" || exit /b 1
cl /nologo /LD /O2 /EHsc /MD SmokeCommon.cpp /link /MACHINE:X86 /OUT:"%SMOKE%\common.dll" || exit /b 1
cl /nologo /O2 /EHsc /MD Smoke.cpp /link /MACHINE:X86 /OUT:"%SMOKE%\Smoke.exe" || exit /b 1
xcopy /E /I /Y "%DIST%\FLHook.NET" "%SMOKE%\FLHook.NET" >nul || exit /b 1
python -c "import hashlib,pathlib,sys; p=pathlib.Path(sys.argv[1]); (p/'FLHook.NET'/'COMMON_SHA256.txt').write_bytes(bytes([239,187,191])+b'  '+hashlib.sha256((p/'common.dll').read_bytes()).hexdigest().upper().encode('ascii')+bytes([13,10]))" "%SMOKE%" || exit /b 1
mkdir "%CD%\DATA" "%SMOKE%\accounts\fixture" "%SMOKE%\flhook_plugins"
(
echo [Group]
echo nickname = ci_faction
echo ids_name = 0
) > "%CD%\DATA\initialworld.ini"
(
echo [Config]
echo Enabled = yes
echo [Commands]
echo help = fixture, Fixture help, ^<TEXT^>Fixture help body^</TEXT^>
echo help = rules, Rules, ^<TEXT^>Fixture rules^</TEXT^>
echo help = start, Start, ^<TEXT^>Fixture start^</TEXT^>
) > "%SMOKE%\flhook_plugins\laz_help.cfg"
(
echo [General]
echo Enabled = yes
echo TargetBase = li06_05_base
echo TargetSystem = li06
echo RestrictedSystem = iw09
) > "%SMOKE%\flhook_plugins\conn.cfg"
(
echo [config]
echo enabled = yes
echo [commodity]
echo commodity = fixture_denied
echo tag = NO_MATCH
echo [commodity]
echo commodity = fixture_allowed
echo tag = CI
) > "%SMOKE%\flhook_plugins\commodity_restrictions.cfg"
mkdir "%CD%\DATA\equipment" "%CD%\DATA\ships"
(
echo [Gun]
echo nickname = fixture_gun
echo projectile_archetype = fixture_ammo
echo [Munition]
echo nickname = fixture_ammo
echo ammo_limit = 10
) > "%CD%\DATA\equipment\weapon_equip.ini"
(
echo [BaseGood]
echo base = li01_01_base
echo MarketGood = fixture_ammo, 0, -1, 150, 500, 0, 1
) > "%CD%\DATA\equipment\market_misc.ini"
(
echo [config]
echo enabled = yes
echo managed_enabled = yes
) > "%SMOKE%\flhook_plugins\autobuy.cfg"
(
echo [MiningGeneral]
echo managed_enabled = yes
echo GenericFactor = 100
echo MaxHitsPerSecond = 8
echo [ZoneBonus]
echo fixture_zone, 100, , 0, 1000
) > "%SMOKE%\flhook_plugins\minecontrol.cfg"
(
echo [Player]
echo name = CI Pilot
echo tstamp = 0,0
echo money = 12345
echo [flhook]
echo old_count = 17
echo old_wide = 00480416
) > "%SMOKE%\accounts\fixture\pilot.fl"
(
echo [General]
echo managed_enabled = yes
echo ping = yes
echo interval_seconds = 1
echo output = player_status.json
echo include_ip = no
) > "%SMOKE%\flhook_plugins\jsonbuddy.cfg"
(
echo [Kick]
echo PingKickFrame = 2
echo LossKickFrame = 4
echo LagDetectionFrame = 2
echo LagDetectionMinimum = 1
) > "%SMOKE%\FLHook.ini"
(
echo [Ship]
echo nickname = fixture_ship
) > "%CD%\DATA\ships\shiparch.ini"
(
echo [Tractor]
echo nickname = fixture_gun
) > "%CD%\DATA\equipment\misc_equip.ini"
(
echo [General]
echo enabled = yes
echo max_transfer = 100000
echo ui_enabled = yes
echo purchase_to_warehouse = yes
echo direct_buy = yes
echo direct_sell = yes
echo sell_factor = 1, 0.5
echo sell_factor = 2, 0.5
echo sell_factor = 3, 0.5
echo sell_factor = 4, 0.5
) > "%SMOKE%\flhook_plugins\warehouse.cfg"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%CD%\StockFixture.ps1" -Root "%SMOKE%" || exit /b 1
copy /Y ApiSmokePlugin.cs "%SMOKE%\FLHook.NET\Plugins\ApiSmokePlugin.cs" >nul || exit /b 1
copy /Y ExtendedSmokePlugin.cs "%SMOKE%\FLHook.NET\Plugins\ExtendedSmokePlugin.cs" >nul || exit /b 1
copy /Y ReloadSmoke.cs "%SMOKE%\FLHook.NET\Plugins\ReloadSmoke.cs" >nul || exit /b 1
copy /Y HookExtSmoke.cs "%SMOKE%\FLHook.NET\Plugins\HookExtSmoke.cs" >nul || exit /b 1
(echo 25& echo 26& echo 27& echo 28& echo 35& echo 54& echo 66& echo 84& echo 85& echo 88& echo 100& echo 132& echo 133& echo 154& echo 177) > "%SMOKE%\FLHook.NET\HOOKS.txt"
copy /Y "..\WalletClient\walletprobe.cfg" "%SMOKE%\flhook_plugins\walletprobe.cfg" >nul || exit /b 1
copy /Y "..\WalletClient\walletbank.cfg" "%SMOKE%\flhook_plugins\walletbank.cfg" >nul || exit /b 1
"%SMOKE%\FLHook.NET\WalletBankAdmin.exe" init || exit /b 1
del /Q "%SMOKE%\FLHook.NET\Compiled\*.dll"
copy /Y "%DIST%\flhook_plugins\FLBridge.dll" "%SMOKE%\flhook_plugins\FLBridge.dll" >nul || exit /b 1
pushd "%SMOKE%"
Smoke.exe reject
if errorlevel 1 (popd & exit /b 1)
popd
cl /nologo /LD /O2 /EHsc /MD /DBRIDGE_SMOKE_TEST /D_WIN32_WINNT=0x0601 Bridge.cpp /link /MACHINE:X86 /DEF:Bridge.def /OUT:"%SMOKE%\flhook_plugins\FLBridge.dll" || exit /b 1
pushd "%SMOKE%"
Smoke.exe
set "RC=%ERRORLEVEL%"
if exist FLHook.NET\FLHook.NET.log type FLHook.NET\FLHook.NET.log
if exist flhook_plugins\FLBridge.log type flhook_plugins\FLBridge.log
popd
if not "%RC%"=="0" exit /b %RC%
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%CD%\StockFixture.ps1" -Root "%SMOKE%" -Verify || exit /b 1
pushd "%SMOKE%"
Smoke.exe cached
set "RC=%ERRORLEVEL%"
if exist FLHook.NET\FLHook.NET.log type FLHook.NET\FLHook.NET.log
popd
if not "%RC%"=="0" exit /b %RC%
findstr /L /C:"Cache hit ApiSmokePlugin" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"Cache hit Welcome" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"PROBE FAIL" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul && exit /b 1
findstr /L /C:"PROBE PASS Ship archetype: 999" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"PROBE PASS Ship mass: 250.5" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"Successfully refreshed 2 characters for CI Pilot" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"Loaded 1 factions" "%SMOKE%\FLHook.NET\FLHook.NET.log" >nul || exit /b 1
findstr /L /C:"Industry common.dll hash accepted" "%SMOKE%\flhook_plugins\FLBridge.log" >nul || exit /b 1
findstr /L /C:"Industry disabled: common.dll not approved" "%SMOKE%\flhook_plugins\FLBridge.log" >nul && exit /b 1
echo PASS: real SHA256 approval check with UTF-8 BOM and uppercase hash
python VerifyWarehouse.py "%SMOKE%\FLHook.NET\Data\Economy\economy.sqlite3" || exit /b 1
python VerifyWalletProbe.py "%SMOKE%\FLHook.NET\Data\WalletProbe\WalletProbe" || exit /b 1
python VerifyWalletBank.py "%SMOKE%\FLHook.NET\Data\WalletBank\WalletBank\bank-v1.journal" || exit /b 1
echo CI smoke test passed (including Warehouse.NET, WalletProbe and WalletBank).
exit /b 0
