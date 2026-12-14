# FLClient Warehouse — stock UI restoration (x86)

This build removes the custom visual layer completely. Freelancer's original merchant and personal inventory windows, including their original lists, icons, quantity slider and buttons, remain untouched. The only installed client hooks are read-only dealer/control tracing and button tracing; both always call the original methods. No custom transaction requests are sent by the client.

Warehouse.NET v0.4 server remains unchanged. With purchase_to_warehouse = yes, its existing verified automatic storage path handles ordinary paid commodity purchases. The original hold limit still applies. Direct warehouse purchase from the original slider is NOT implemented in this build: its range calculation and purchase dispatch ABI must first be verified from the exact Freelancer.exe.

Close Freelancer before replacing FLClientWarehouse.dll. This is a rollback/diagnostic build, not a finished uncapped purchasing implementation. If the stock layout alone is desired, run REMOVE_WAREHOUSE.bat instead; the server's existing automatic storage still operates without the client DLL.

For further ABI verification, provide the actual Freelancer.exe corresponding to the installer hash; the control trace is written to EXE/FLClientWarehouse.log. CI tests x86 compilation and the existing protocol parser only, not the live stock slider.
