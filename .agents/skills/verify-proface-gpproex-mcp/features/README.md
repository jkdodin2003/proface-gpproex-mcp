# Feature Verification Map — `proface-gpproex-mcp`

Index of user-facing and agent-facing verification journeys for `proface-gpproex-mcp`. Run [`../SKILL.md`](../SKILL.md) Launch + Doctor first, then execute the journeys relevant to your change.

| # | Feature | Harness | Tier | File |
| :--- | :--- | :--- | :--- | :--- |
| 1 | Environment Doctor & Live HMI/PLC Catalogs | CLI / MCP stdio | Offline | [`01-doctor-and-catalogs.md`](01-doctor-and-catalogs.md) |
| 2 | Declarative Build, Relative Paths & `.prx`/`.prxe` Round-Trip | CLI / MCP stdio + `Designer.Frame --convert` | Offline | [`02-declarative-build-and-roundtrip.md`](02-declarative-build-and-roundtrip.md) |
| 3 | Alarm Blocks & Data Sampling Persistence Fidelity | MCP stdio + xUnit | Offline | [`03-alarms-and-sampling-fidelity.md`](03-alarms-and-sampling-fidelity.md) |
| 4 | Native GP-Pro EX GUI Visual & `F12` Offline Simulation Audit | Licensed GP-Pro EX V4.09 GUI (opt-in) | GUI / Offline Sim | [`04-native-gui-visual-check.md`](04-native-gui-visual-check.md) |
