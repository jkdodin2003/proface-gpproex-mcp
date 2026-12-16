---
name: verify-proface-gpproex-mcp
description: Re-runnable end-to-end verification skill for proface-gpproex-mcp (Zero-GUI headless CLI & MCP JSON-RPC stdio server for Pro-face GP-Pro EX .prx/.prxe engineering). Use whenever verifying a build, validating bug fixes, or proving a fresh checkout works on a Windows machine with local GP-Pro EX V4.09+ installed (BYOI).
---

# Verify `proface-gpproex-mcp`

This skill drives the real compiled `proface-gpproex-mcp.exe` binary (both CLI and JSON-RPC 2.0 stdio MCP surfaces) against the local Pro-face GP-Pro EX V4.09+ engine (BYOI), verifies file round-trip fidelity (`.prx` / `.prxe`), native `ao4` Error Check, and official `Designer.Frame.exe --convert`, and preserves reviewable proof artifacts outside the repository.

## Scope, Environment & Isolation

- **Surfaces**:
  - Primary: MCP JSON-RPC 2.0 over stdio (`proface-gpproex-mcp.exe`)
  - Secondary: Direct CLI (`proface-gpproex-mcp.exe cli <tool> [json | @file.json]`)
  - Optional visual layer: Local licensed GP-Pro EX V4.09 GUI + `F12` offline simulator (requires interactive desktop session; never runs automatically during headless checks)
- **Prerequisites (BYOI)**:
  - Windows 10/11 x64, .NET 8 SDK, .NET Framework 4.8 runtime
  - Local Pro-face GP-Pro EX V4.09+ installation (auto-discovered via `$env:GPPROEX_DIR`, Registry, or `C:\..G:\Pro-face\GP-Pro_EX_*`; zero vendor binaries are bundled in this repo)
- **Isolation**:
  - Each `proface-gpproex-mcp.exe` process spawns its own isolated `worker/ProfaceGppro.Worker.exe` (x86 `.NET 4.8`) child process.
  - **Do not run two instances against the same `.prx` file path simultaneously**: GP-Pro EX acquires cross-process named file mutexes (`amg.a`). Always isolate verification outputs inside a unique temporary directory under `$env:TEMP\verify_proface_<run_id>\`, and copy existing `.prx` files there before opening in GP-Pro EX GUI.
- **Authorization boundaries**:
  - Safe & pre-authorized: Release build, CLI/MCP tool calls on temp outputs, `dotnet test`, `ao4` Error Check, `Designer.Frame.exe --convert` on temp outputs.
  - Requires explicit user authorization: Overwriting tracked repository files (`examples/smart_water_plant_gp4601t.prx`), launching interactive GP-Pro EX GUI / `F12` simulator on the user's desktop, downloading to physical HMI hardware or connecting to a live PLC.

---

## Launch

This is a short-lived CLI / stdio MCP server (no background HTTP port to keep alive). "Launch" means building the Release solution cleanly so `proface-gpproex-mcp.exe` and its bundled `worker/ProfaceGppro.Worker.exe` are in sync:

```powershell
# Run from the repository root (compatible with both Windows PowerShell 5.1 and PowerShell 7+)
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$runId = Get-Date -Format "yyyyMMdd_HHmmss"
$evDir = Join-Path $env:TEMP "proface_verify_evidence_$runId"
$workDir = Join-Path $env:TEMP "proface_verify_scratch_$runId"
New-Item -ItemType Directory -Path $evDir, $workDir -Force | Out-Null

dotnet build ".\ProfaceGpproMcp.sln" -c Release --no-incremental 2>&1 | Out-File (Join-Path $evDir "01_build.log") -Encoding utf8
if ($LASTEXITCODE -ne 0) { throw "Build failed; inspect $evDir\01_build.log" }

$mcp = (Resolve-Path ".\src\ProfaceGppro.McpServer\bin\Release\net8.0\proface-gpproex-mcp.exe").Path
$worker = Join-Path (Split-Path $mcp) "worker\ProfaceGppro.Worker.exe"
if (-not (Test-Path $worker)) { throw "Bundled x86 worker missing: $worker" }
```

**Ready condition**: `01_build.log` ends with `0 Warning(s)` / `0 Error(s)` (or Chinese locale equivalent `0 个警告` / `0 个错误`), exit code `0`, and both `$mcp` and `$worker` exist on disk.

---

## Doctor

Run this single read-only check before driving any features. It verifies BYOI discovery, headless `AppDomain` bootstrap (`MainWindowHandle == 0`), `STDPARTS.PDX` load, and live HMI/PLC catalog counts:

```powershell
$docOut = Join-Path $evDir "02_doctor.json"
& $mcp cli gppro_doctor 2>&1 | Out-File $docOut -Encoding utf8
if ($LASTEXITCODE -ne 0) { throw "gppro_doctor failed; see $docOut" }
$doc = Get-Content $docOut -Raw -Encoding UTF8 | ConvertFrom-Json
if ($doc.status -ne "healthy" -or $doc.mode -ne "headless_zero_gui" -or $doc.hmi_models_count -lt 200 -or $doc.plc_drivers_count -lt 100 -or $doc.process_arch -ne "x86") {
    throw "Doctor health gate failed: $($doc | ConvertTo-Json -Compress)"
}
```

If `gppro_doctor` fails with `Pro-face GP-Pro EX installation not found`, set `$env:GPPROEX_DIR` to the local installation folder (or pass `--gp-dir "<dir>"`) and re-run Doctor.

---

## Drive

Select the relevant feature journey from [`features/README.md`](features/README.md):

1. **Automated Full Regression (xUnit MCP stdio + CLI + E2E `.prx`/`.prxe` + Flagship)**:
   ```powershell
   dotnet test ".\ProfaceGpproMcp.sln" -c Release --no-build --verbosity normal 2>&1 | Out-File (Join-Path $evDir "03_xunit.log") -Encoding utf8
   if ($LASTEXITCODE -ne 0) { throw "xUnit failed; inspect $evDir\03_xunit.log" }
   ```
2. **Declarative One-Shot Build + Saved-File Round-Trip Audit (Isolated Scratch Copy)**:
   ```powershell
   # Clone blueprint to scratch with isolated output_path so tracked repo files stay untouched
   # Always pass JSON arguments via @file.json to avoid Windows PowerShell 5.1 native-argument quote stripping
   $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
   $bp = Get-Content ".\examples\build_smart_water_plant.json" -Raw -Encoding UTF8 | ConvertFrom-Json
   $outPrx = Join-Path $workDir "verify_water_plant.prx"
   $bp.output_path = $outPrx
   $bpFile = Join-Path $workDir "blueprint.json"
   [System.IO.File]::WriteAllText($bpFile, ($bp | ConvertTo-Json -Depth 20), $utf8NoBom)

   $buildOut = Join-Path $evDir "04_build_project.json"
   & $mcp cli gppro_build_project "@$bpFile" 2>&1 | Out-File $buildOut -Encoding utf8
   if ($LASTEXITCODE -ne 0) { throw "gppro_build_project failed; see $buildOut" }

   # Independent re-open audit on the saved .prx file
   $inspectFile = Join-Path $workDir "inspect_args.json"
   $inspectJson = @{ project_path = $outPrx; include_error_check = $true; load_screen_titles = $true } | ConvertTo-Json -Compress
   [System.IO.File]::WriteAllText($inspectFile, $inspectJson, $utf8NoBom)

   $inspectOut = Join-Path $evDir "05_inspect_roundtrip.json"
   & $mcp cli gppro_inspect_project "@$inspectFile" 2>&1 | Out-File $inspectOut -Encoding utf8
   if ($LASTEXITCODE -ne 0) { throw "gppro_inspect_project failed; see $inspectOut" }

   # Assert build + disk round-trip fidelity
   $b = Get-Content $buildOut -Raw -Encoding UTF8 | ConvertFrom-Json
   $ins = Get-Content $inspectOut -Raw -Encoding UTF8 | ConvertFrom-Json
   if (-not $b.error_check.passed -or $b.error_check.error_count -ne 0 -or $b.error_check.warning_count -ne 0) { throw "Build ErrorCheck failed" }
   if (-not $b.convert_verify.passed -or $b.convert_verify.exit_code -ne 0) { throw "Build ConvertVerify failed" }
   $bits = $ins.alarms.blocks[0].bit_alarms
   if ($bits.Count -ne 8 -or ($bits | Where-Object { $_.trigger -ne "on" -or [string]::IsNullOrWhiteSpace($_.message) -or $_.sub_display -ne 0 }).Count -ne 0) {
       throw "Alarm round-trip assertion failed"
   }
   $sg = $ins.sampling_groups[0]
   if ($sg.word_count -ne 5 -or $sg.mode -ne "constant_cycle" -or $sg.occurrences -ne 120 -or $sg.cycle_unit -ne "s" -or $sg.cycle_value -ne 1 -or -not $sg.backup) {
       throw "Sampling round-trip assertion failed"
   }
   ```

Verify the saved output JSON (`04_build_project.json` & `05_inspect_roundtrip.json`) asserts:
- `error_check.passed == true`, `error_check.error_count == 0`, `error_check.warning_count == 0`
- `convert_verify.passed == true`, `convert_verify.exit_code == 0`
- `alarms.blocks[0].bit_alarms.Count == 8`, all `trigger == "on"`, `level == [1,1,1,1,2,2,2,1]`, `sub_display == 0`, and non-empty `message` starting with `E01:`..`E08:`
- `sampling_groups[0]`: `word_count == 5`, `mode == "constant_cycle"`, `occurrences == 120`, `cycle_unit == "s"`, `cycle_value == 1`, `backup == true`

---

## Evidence

All proof artifacts live in `$evDir` (`$env:TEMP\proface_verify_evidence_<runId>\`), completely outside the repository:
- `01_build.log` — clean Release build transcript (0 errors, 0 warnings)
- `02_doctor.json` — live BYOI environment & catalog counts
- `03_xunit.log` — xUnit protocol + E2E `.prx`/`.prxe` + alarm/sampling round-trip + relative-path CLI results
- `04_build_project.json` — one-shot build report with `ao4` Error Check and `Designer.Frame --convert` exit code
- `05_inspect_roundtrip.json` — independent re-open audit proving disk persistence (not in-memory state)
- Optional GUI screenshots (only when interactive GUI verification is explicitly authorized): `gui_b0001.png`, `gui_b0002.png`, `gui_alarms_block1.png`, `gui_sampling_mode.png`, `gui_f12_sim.png`

**Proof standards**:
- Always verify **re-opened** `.prx`/`.prxe` files via `gppro_inspect_project` (proving `aip.gl` and `avd.gl` lazy-load deserialization from disk).
- Separate verdicts strictly into three tiers: **(1) Offline build/test/convert**, **(2) GP-Pro EX GUI / `F12` offline simulation**, **(3) Physical HMI download & live PLC communication**. Never mark tier (2) or (3) passed from tier (1) evidence.

---

## Cleanup

Delete only the scratch directory created by this run (`$workDir`) and stop only PIDs explicitly spawned by your verification script (never blanket-kill unrelated user processes by name). Never delete `$evDir`:

```powershell
# Remove scratch outputs while preserving $evDir proof artifacts
if (Test-Path $workDir) { Remove-Item $workDir -Recurse -Force }
# Confirm evidence survived cleanup
Get-ChildItem $evDir -File | Select-Object Name, Length
# Confirm repo has zero stray .bak / .tmp / vendor DLLs outside bin/obj
Get-ChildItem "." -Recurse -File | Where-Object {
    $_.FullName -notmatch '\\(bin|obj|\.git|\.vs)\\' -and $_.Extension -in '.dll','.exe','.bak','.tmp','.log'
}
```

---

## Helpers

No external helper binaries or third-party scripts are required. Every step above uses built-in Windows PowerShell 5.1+, `dotnet` CLI, and `proface-gpproex-mcp.exe cli`. See [`features/README.md`](features/README.md) for per-feature verification recipes and known gotchas.
