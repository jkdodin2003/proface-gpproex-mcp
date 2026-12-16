---
name: proface-gpproex
description: Zero-GUI headless engineering skill for Pro-face GP-Pro EX (.prx / .prxe) HMI projects via proface-gpproex-mcp. Use when creating, inspecting, modifying, or validating Pro-face HMI screens, PLC drivers, symbols, alarms, sampling groups, trends, and Error Checks.
---

# Pro-face GP-Pro EX Headless Engineering Skill

## Recommended Workflow

1. **Verify Environment**: Call `gppro_doctor` first to confirm local GP-Pro EX installation (BYOI), x86 worker health, and live catalog counts (230+ HMI models, 130+ PLC drivers).
2. **Confirm Target Resolution & Driver**:
   - Always check exact pixel dimensions with `gppro_list_models` before laying out coordinates:
     - `GP-4601T` = **800×600** (SVGA)
     - `GP-4501T` = **640×480** (VGA)
     - `ST-6500T` = **800×480** (WVGA)
     - `SP-5510W` = **1280×800** (WXGA)
   - Use `gppro_list_drivers` to obtain the exact `dll_name` (`MIT_SLMP`, `SIES7TCP`, `MOD_GRE`, `MOD_TCPM`, `OMR_ETIP`, `SIT_MODT`, etc.) and supported port (`TCP`, `UDP`, `COM1`, `USB`).
3. **Prefer One-Shot Declarative Builds for New Projects**:
   - Use `gppro_build_project` with `verify_convert: true` to build symbols, text tables, sampling groups, alarm blocks, all screens, and all parts in a single atomic transaction.
   - Read built-in MCP resource `proface://guide/declarative-build-schema` and `proface://guide/parts-reference` for complete field schemas.
   - Relative paths in `project_path` / `output_path` / `csv_path` resolve against the MCP server / CLI working directory automatically.
   - Always include a consistent bottom navigation bar (`screen_switch` parts) across all Base screens.
4. **Address Conventions**:
   - External PLC addresses must carry the `[PLC1]` prefix (e.g. `[PLC1]D00100`, `[PLC1]M00000`, `[PLC1]400001`, `[PLC1]000001`, `[PLC1]DB1.DBW0`).
   - HMI internal addresses use `[#INTERNAL]` (e.g. `[#INTERNAL]LS0100`, `[#INTERNAL]LS010000`, `[#INTERNAL]USR00000`).
5. **Alarm & Sampling Authoring Rules**:
   - **Alarms (`gppro_upsert_alarms` / `alarm_blocks`)**:
     - `trigger`: `"on"` (trigger when bit=1, default) or `"off"` (trigger when bit=0).
     - `level`: `0..7` (default `1` for bit alarms).
     - `sub_display`: `0..9999` (optional; leave unset or `0` unless jumping to a sub-display screen).
     - `text_table`: `0..6096` (optional; reference an existing Text Table index when binding multi-language alarm messages).
   - **Data Sampling (`gppro_configure_sampling` / `sampling_groups`)**:
     - Always configure sampling groups **before** referencing them from `historical_trend` parts (`gppro_build_project` handles this order automatically).
     - For trend curves, explicitly set `occurrences` (e.g. `120`–`600`) and `cycle_seconds` (e.g. `1`–`60`) or `cycle_ms` (`100`–`900` in 100ms steps). Specifying a cycle automatically sets `mode: "constant_cycle"` so the cycle serializes cleanly into the `.prx` binary.
   - **Layout Guardrails**:
     - Capsule `bit_lamp` / `bit_switch` shapes reserve ~16px on each horizontal end; give 6-character Chinese labels at least `width >= 150, height >= 32`.
     - `text_display` expands horizontally by `char_count` (~28px per ASCII character at default font); reserve sufficient panel width or size `char_count` accordingly.
     - PRX header `comment` is automatically clamped to 30 bytes (native 32-byte slot limit).
6. **Mandatory Verification Gate**:
   - Never deliver a `.prx`/`.prxe` file without confirming all three offline gates:
     1. `gppro_error_check`: `passed == true`, `error_count == 0`, `warning_count == 0`;
     2. `gppro_convert_project` (or `verify_convert: true`): `passed == true`, `exit_code == 0`;
     3. `gppro_inspect_project` on the **saved** file: verify saved screens, symbols, alarm `trigger`/`level`/`sub_display`/`message`, and sampling `mode`/`occurrences`/`cycle_value` round-trip accurately.
   - Clearly separate **offline verification**, **GP-Pro EX GUI / `F12` offline simulation**, and **physical HMI/PLC commissioning** in delivery reports; never claim hardware commissioning passed from offline checks alone.
   - Clean up any temporary `.bak` files created by GP-Pro EX when overwriting existing `.prx` files inside a repository.
