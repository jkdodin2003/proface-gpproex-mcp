# Feature 04: Native GP-Pro EX GUI Visual & `F12` Offline Simulation Audit (Opt-In)

## Sub-features
- Visual layout inspection of generated Base/Window screens (`B0001`–`B0004`, `W0001`) in licensed GP-Pro EX V4.09
- Visual cross-check of `Common Settings -> Alarm -> Block 1` (trigger polarity, level, sub-display, localized message)
- Visual cross-check of `Common Settings -> Sampling -> Group 1` (mode, cycle, occurrences, SRAM backup)
- Offline simulator (`F12`) compilation and runtime launch (`RUN` state)

## How to get to it (user POV)
An engineer opens a temporary copy of the generated `.prx` in local GP-Pro EX V4.09, inspects screen layouts, Alarm Block 1, and Sampling Group 1, and optionally presses `F12` to launch offline simulation.

## Driving it with Licensed GP-Pro EX V4.09 (Only When Authorized)
1. Copy the target `.prx` to an isolated temp path (`$env:TEMP\verify_gui\check.prx`) so the original file is never locked or modified.
2. Launch `Designer.Frame.exe "$tmpPrx"` and track its exact PID (dismiss any `GP-Pro EX在线更新服务` modal update window if shown).
3. Inspect and capture screenshots to `$evDir`:
   - `B0001` / `B0002`: confirm no text clipping on capsule lamps or ASCII displays.
   - `通用设置(R) -> 报警设置(A) -> 块1`: confirm `触发条件=ON`, `级别=1/2`, `子显示画面号=0`, and full alarm messages.
   - `通用设置(R) -> 采样设置(D) -> Group 1 -> 模式`: confirm `执行条件=恒定周期`, `1 秒`, `发生次数=120`, `保留采样数据 (SRAM)` checked.
   - Press `F12` to confirm `GP-Pro EX模拟` compiles and enters `RUN`.
4. Terminate only the spawned `Designer.Frame` and `Simulator` PIDs and remove `$tmpPrx`.

## Gotchas
- Requires an unlocked interactive Windows desktop session; skip and mark **Unverified (GUI)** on headless CI runners.
- Offline `F12` simulation validates HMI screen compilation and runtime rendering, **not** physical PLC Ethernet/SLMP communication; always report physical HMI/PLC commissioning separately as unverified unless tested on real hardware.
