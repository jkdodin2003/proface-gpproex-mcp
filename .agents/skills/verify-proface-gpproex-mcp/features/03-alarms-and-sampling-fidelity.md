# Feature 03: Alarm Blocks & Data Sampling Persistence Fidelity

## Sub-features
- Bit alarm polarity (`trigger`: `"on"`=1, `"off"`=0), level (`0..7`), text table (`0..6096`), sub-display (`0..9999`), localized UTF-8/UTF-16 messages
- Word alarm low/high limits, level, text table, sub-display, messages
- Data sampling groups (`mode`: `constant_cycle`/`designated_time`/etc., `occurrences`, `blocks`, `cycle_seconds`, `cycle_ms` 100ms steps, `backup`, `comment`)
- Lazy-loaded disk re-read via `gppro_inspect_project` (`aip.gl(afs)` and `avd.gl(afs)`)

## How to get to it (user POV)
An engineer configures Alarm Block 1–8 via `gppro_upsert_alarms` and Sampling Groups 1–64 via `gppro_configure_sampling` (or inside `gppro_build_project`), saves the project, and later re-opens it via `gppro_inspect_project` or GP-Pro EX GUI expecting identical parameters.

## Driving it with xUnit / CLI
```powershell
dotnet test ".\tests\ProfaceGppro.Tests\ProfaceGppro.Tests.csproj" -c Release --no-build --filter "FullyQualifiedName~EndToEnd_CreateEditInspectVerifyConvert_PrxAndPrxe_Work|FullyQualifiedName~Flagship_SmartWaterPlant_Prx_Passes_Inspect_And_ErrorCheck"
```
Observable end state:
- Both test methods pass with 0 failures.
- After saving and re-opening `.prx`:
  - Bit alarms round-trip exact `trigger` (`"on"` and `"off"`), `level` (`3`/`5`, and `[1,1,1,1,2,2,2,1]` on flagship), `text_table`, `sub_display`, and `message`.
  - Word alarms round-trip exact `level`, `text_table`, `sub_display`, and `message`.
  - Sampling groups round-trip both second-unit (`cycle_seconds=2, blocks=2, backup=true`) and 100ms-step (`cycle_ms=500, backup=false`) settings with `mode == "constant_cycle"`.

## Gotchas
- Both `aip` (Alarm manager) and `avd` (Sampling manager) lazy-load detailed row/schedule properties in GP-Pro EX; without `EnsureAlarmLoaded` (`aip.gl`) and `EnsureSamplingLoaded` (`avd.gl`), re-opened projects return empty alarm messages (`""`) and zeroed `blocks`/`cycle_value`.
- GP-Pro EX only serializes row `text_table` indices (`o9`/`pp`) into `.prx` when global alarm text-table language switching (`aip.l7`/`di`) is enabled; `UpsertAlarms` auto-enables `di(true)` whenever any alarm row sets `text_table > 0`.
- Newly created sampling groups default to `mode = 0` (`designated_time`), which skips serializing `bg`/`bh` cycle fields. Setting `cycle_seconds` or `cycle_ms` must switch `dm` to `1` (`constant_cycle`).
