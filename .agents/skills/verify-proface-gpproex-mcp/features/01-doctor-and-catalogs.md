# Feature 01: Environment Doctor & Live HMI/PLC Catalogs

## Sub-features
- Headless zero-GUI worker bootstrap (`ProfaceGppro.Worker.exe` x86) against local BYOI GP-Pro EX V4.09+
- Live HMI model search (`gppro_list_models`, 230+ models with pixel width/height)
- Live PLC driver search (`gppro_list_drivers`, 130+ drivers with supported ports and `dll_name`)
- Supported native parts catalog (`gppro_list_part_types`, 19 native part types)
- MCP protocol surface (`initialize`, 22 tools, 3 resources, 3 prompts)

## How to get to it (user POV)
An engineer or AI agent runs `gppro_doctor`, `gppro_list_models`, `gppro_list_drivers`, and `gppro_list_part_types` via MCP stdio or CLI before designing screens or binding PLC addresses.

## Driving it with CLI / xUnit
```powershell
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$mcp = ".\src\ProfaceGppro.McpServer\bin\Release\net8.0\proface-gpproex-mcp.exe"
$tmpArgs = Join-Path $env:TEMP "proface_f01_args.json"
& $mcp cli gppro_doctor
'{"query":"GP-4601","limit":5}' | Set-Content $tmpArgs -Encoding UTF8
& $mcp cli gppro_list_models "@$tmpArgs"
'{"maker":"Mitsubishi","port":"TCP","limit":10}' | Set-Content $tmpArgs -Encoding UTF8
& $mcp cli gppro_list_drivers "@$tmpArgs"
& $mcp cli gppro_list_part_types
Remove-Item $tmpArgs -Force -ErrorAction SilentlyContinue
```
Observable end state:
- `gppro_doctor`: `status == "healthy"`, `mode == "headless_zero_gui"`, `process_arch == "x86"`, `stdparts_loaded == true`, `hmi_models_count >= 200`, `plc_drivers_count >= 100`.
- `gppro_list_models`: returns `GP-4601T` with `width == 800, height == 600`.
- `gppro_list_drivers`: includes `MIT_SLMP` with `supports_tcp == true`.
- `gppro_list_part_types`: `count >= 18`.

## Gotchas
- If GP-Pro EX is installed outside standard `C:\..G:\Pro-face\GP-Pro_EX_*` or Registry paths, set `$env:GPPROEX_DIR` or pass `--gp-dir "<path>"`.
- The worker runs as 32-bit x86 (`.NET Framework 4.8`) because native GP-Pro EX assemblies are x86; do not change the worker `PlatformTarget` to `x64`.
