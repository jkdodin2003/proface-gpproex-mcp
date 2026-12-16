# Feature 02: Declarative Build, Relative Paths & `.prx`/`.prxe` Round-Trip

## Sub-features
- One-shot declarative project generation (`gppro_build_project`) from JSON blueprint
- Relative path resolution against caller working directory (both CLI `@file.json` and MCP arguments)
- Dual binary format support (`.prx` and `.prxe`) across PLC drivers (Mitsubishi SLMP, Modbus TCP, Siemens S7)
- Native `ao4` Error Check (`gppro_error_check`) and official `Designer.Frame.exe --convert` round-trip (`gppro_convert_project`)
- Zero file-lock leaks after command completion (`CloseActiveProject` releases `auh` streams & `amg` mutexes)

## How to get to it (user POV)
A user clones the repo and runs `& $mcp cli gppro_build_project "@examples/build_smart_water_plant.json"` (or passes a custom blueprint) to produce a verified `.prx`/`.prxe` file ready for GP-Pro EX.

## Driving it with CLI / xUnit
```powershell
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$mcp = (Resolve-Path ".\src\ProfaceGppro.McpServer\bin\Release\net8.0\proface-gpproex-mcp.exe").Path
$tmp = Join-Path $env:TEMP ("proface_f02_" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
Push-Location $tmp
try {
    '{"project_path":"rel/test_s7.prxe","hmi_model":"ST-6500T","plc_driver":"SIES7TCP","port":"TCP","comment":"S7 PRXE Verify"}' | Set-Content "create.json" -Encoding UTF8
    '{"project_path":"rel/test_s7.prxe"}' | Set-Content "convert.json" -Encoding UTF8
    & $mcp cli gppro_create_project "@create.json"
    & $mcp cli gppro_convert_project "@convert.json"
} finally {
    Pop-Location
    Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
```
Observable end state:
- `rel/test_s7.prxe` is created inside `$tmp` (not inside the GP-Pro EX installation directory).
- `gppro_create_project` returns `format == "prxe"` and `error_check.passed == true`.
- `gppro_convert_project` returns `passed == true`, `exit_code == 0`, `output_exists == true`.
- Removing `$tmp` immediately succeeds with zero file-lock errors.

## Gotchas
- `GpProBootstrap.InitializeHeadless` switches the worker process CWD to `GPPROEX_DIR` for native DLL resolution; relative paths work only because `WorkerClient.NormalizePathArguments` resolves `project_path` / `output_path` / `input_path` / `csv_path` against the MCP/CLI caller's CWD before IPC.
- Overwriting an existing `.prx` causes GP-Pro EX to create a sibling `.bak` file; clean `.bak` files after overwriting tracked example files.
