# victus-ctl Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A small tray app that replaces OMEN Gaming Hub on an HP Victus 16-e0xxx: 4 modes, load+temperature fan curves, manual fan, OMEN-key mode switching, NVIDIA off in Eco.

**Architecture:** One WinForms tray process, elevated. Pure logic (`Core/`) is hardware-free and unit-tested against an `IHardware` fake. `Hardware/` wraps HP's BIOS WMI (`root\wmi` `hpqBIntM`), `pnputil`, `powercfg`, `nvidia-smi`. Task 1 is a hardware spike whose results fix the command codes used later.

**Tech Stack:** .NET 8 (`net8.0-windows`), WinForms (`NotifyIcon`), `System.Management` (WMI), xUnit. No other dependencies unless the spike forces one (see Task 1 decision D2).

**Spec:** `docs/superpowers/specs/2026-12-21-victus-ctl-design.md`

## Global Constraints

- App name `victus-ctl`, executable `victus-ctl.exe`, single-file self-contained publish, no installer.
- Runs elevated (`app.manifest` `requireAdministrator`); autostart via Scheduled Task with highest privileges.
- Target < 50 MB RAM, ~0% CPU idle. Poll every 2 s.
- Modes exactly: Eco, Quiet, Default, Performance (mapping table in spec).
- Key map exactly: OMEN = Default↔Performance (from Eco/Quiet → Default); Shift+OMEN = Quiet; Ctrl+OMEN = Eco.
- Safety: any temp ≥ 95 °C → max fan; normal control resumes < 85 °C; mode unchanged.
- On start and on exit/crash: release fan control back to BIOS.
- Hardware command failure: stop fan commands, show one error, never retry in a loop.
- Do not uninstall OMEN Gaming Hub until spike D4 is answered.
- No RGB, macros, accounts, telemetry, installer.

## Review Focus

1. Missing or corrupt `config.json` → app starts on defaults, rewrites a valid file. (Task 4 test `Load_CorruptFile_ReturnsDefaults`.)
2. A sensor read fails (nvidia-smi missing, GPU off in Eco, CPU temp unreadable) → GPU-only failure uses CPU temp; CPU temp failure → max fan. (Task 3 test `Tick_NoCpuTemp_GoesMaxFan`.)
3. OMEN key mashed or pressed during an Eco GPU switch → presses while a mode apply is running are dropped, final state is consistent. (Task 6 test `Request_WhileApplying_IsDropped`.)
4. User cancels the Eco warning → mode and GPU unchanged. (Task 6 test `Eco_Cancelled_KeepsMode`.)
5. Fan command throws → fan loop stops issuing commands, raises exactly one error. (Task 3 test `Tick_SetFanThrows_StopsAndReportsOnce`.)

---

## File Structure

```
victus-ctl.sln
src/VictusCtl/VictusCtl.csproj        net8.0-windows, WinForms, app.manifest
src/VictusCtl/app.manifest            requireAdministrator
src/VictusCtl/Program.cs              entry: `probe` CLI or tray; single-instance mutex; crash hooks
src/VictusCtl/Hardware/HpBios.cs      raw BIOS WMI call (sign "SECU", command, type, data)
src/VictusCtl/Hardware/IHardware.cs   interface used by Core
src/VictusCtl/Hardware/VictusHardware.cs  IHardware impl (BIOS codes from spike)
src/VictusCtl/Hardware/Sensors.cs     CPU temp/load, GPU temp/load via nvidia-smi
src/VictusCtl/Hardware/GpuSwitch.cs   pnputil enable/disable, NVIDIA process list
src/VictusCtl/Hardware/PowerPlan.cs   powercfg /setactive
src/VictusCtl/Hardware/Probe.cs       spike: try each command, print results
src/VictusCtl/Core/Mode.cs            Mode enum + ModeProfile table
src/VictusCtl/Core/KeyMap.cs          (current mode, modifiers) -> next mode
src/VictusCtl/Core/FanCurve.cs        interpolation + load boost
src/VictusCtl/Core/FanController.cs   tick loop logic: curve, hysteresis, manual, safety, failure
src/VictusCtl/Core/Config.cs          JSON load/save
src/VictusCtl/Core/ModeManager.cs     applies a mode via IHardware; Eco confirm; reapply
src/VictusCtl/Input/OmenKeyListener.cs  WMI event watcher + modifier read
src/VictusCtl/UI/TrayApp.cs           NotifyIcon, timers, wiring, power events
src/VictusCtl/UI/PanelForm.cs         popup panel
src/VictusCtl/UI/Osd.cs               mode toast
src/VictusCtl/UI/Autostart.cs         schtasks create/delete
tests/VictusCtl.Tests/...             one test file per Core file + FakeHardware.cs
docs/spike-results.md                 Task 1 output
```

---

### Task 1: Repo, scaffold, BIOS call, hardware spike

**Files:**
- Create: `.gitignore` (dotnet), `victus-ctl.sln`, `src/VictusCtl/VictusCtl.csproj`, `src/VictusCtl/app.manifest`, `src/VictusCtl/Program.cs`, `src/VictusCtl/Hardware/HpBios.cs`, `src/VictusCtl/Hardware/Probe.cs`, `tests/VictusCtl.Tests/VictusCtl.Tests.csproj`, `docs/spike-results.md`

**Interfaces:**
- Produces: `static (int ReturnCode, byte[] Data) HpBios.Call(int command, int commandType, byte[] input, int outputSize)` — `command` is `0x20008` for gaming commands, `0x20007`/`1` per spike; input object `hpqBDataIn { Sign = "SECU" bytes {0x53,0x45,0x43,0x55}, Command, CommandType, Size = input.Length, hpqBData = input padded }`; method `hpqBIOSInt{outputSize}` on `hpqBIntM` instance in `root\wmi`, outputSize ∈ {0,4,128,1024,4096}. Throws `HpBiosException(returnCode)` when `rwReturnCode != 0`.

- [ ] **Step 1:** `git init` in the project root (user approved the plan; no branches are created). Add dotnet `.gitignore`.
- [ ] **Step 2:** `dotnet new sln -n victus-ctl`, `dotnet new winforms -o src/VictusCtl -n VictusCtl -f net8.0`, `dotnet new xunit -o tests/VictusCtl.Tests -f net8.0`, set test project TFM to `net8.0-windows`, add project reference, add `System.Management` package to app. Set `AssemblyName` = `victus-ctl`, `ApplicationManifest` = `app.manifest` (`requireAdministrator`).
- [ ] **Step 3:** Implement `HpBios.Call` as above.
- [ ] **Step 4:** Implement `Probe.Run()` behind `victus-ctl probe` (console output, `AttachConsole`/`AllocConsole`). It runs each read-only query, then the write tests one at a time with a 5 s pause and restore. Candidate codes (from Linux `hp-wmi` / OmenMon; this step confirms them):
  - fan count `0x20008/0x10`, fan speed get `0x20008/0x11`, fan level get `0x20008/0x2D`, max-fan get `0x20008/0x26`, system design data `0x20008/0x28`, temperature `0x20008/0x23` (input `{0x01}`)
  - thermal policy set `0x20008/0x1A` input `{0xFF, mode, 0x00, 0x00}` with mode Default `0x00`, Performance `0x01`, Quiet `0x03` (V1 boards: `0x30/0x31/0x50`) — print which are accepted
  - max fan set `0x20008/0x27` input `{1}` then `{0}`
  - fan level set `0x20008/0x2E` input `{cpuLevel, gpuLevel}` at 20 and 40, then read speed back
  - `powercfg /l` output
  - WMI event watch on `root\wmi` `SELECT * FROM hpqBEvnt` for 20 s: prints `eventId`, `eventData`, and Shift/Ctrl/Alt state (`GetAsyncKeyState(0x10/0x11/0x12) & 0x8000`) for each event — user presses OMEN, Shift+OMEN, Ctrl+OMEN
  - NVIDIA device InstanceId (`Get-PnpDevice -Class Display` equivalent via `Win32_PnPEntity` with `PNPDeviceID LIKE 'PCI\\VEN_10DE%'`)
- [ ] **Step 5:** Build: `dotnet build` → `Build succeeded. 0 Error(s)`.
- [ ] **Step 6 (user, elevated terminal):** run `victus-ctl probe` and press the keys when asked. Paste output. Also, manually: disable NVIDIA in Device Manager, confirm internal screen stays on, re-enable.
- [ ] **Step 7:** Write `docs/spike-results.md` answering these decisions; later tasks use these values:
  - **D1 fan:** working codes for level set / max fan / speed read; max level value; how control is released (stop sending vs. explicit reset) and BIOS timeout if level must be re-sent.
  - **D2 CPU temp:** BIOS `0x23` works? If not, add `LibreHardwareMonitorLib` NuGet for CPU temp only.
  - **D3 thermal policies:** accepted values for Default/Performance/Quiet; fallback if Quiet rejected (use Default).
  - **D4 OMEN key:** event id/data; whether modifiers are readable; what launches OMEN Hub on the key and how to stop it (only now may Hub be uninstalled or its launcher disabled).
  - **D5 dGPU:** pnputil disable safe? If not, Eco skips the GPU step.
  - **D6 power plans:** do the three GUIDs exist (`a1841308-3541-4fab-bc81-f71556f20b4a` saver, `381b4222-f694-41f0-9685-ff5bb260df2e` balanced, `8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c` high perf)? If hidden, use `PowerSetActiveOverlayScheme` with best-efficiency / balanced / best-performance overlays instead.
- [ ] **Step 8:** Commit `chore: scaffold victus-ctl and hardware probe`.

### Task 2: Modes and key map

**Files:** Create `src/VictusCtl/Core/Mode.cs`, `src/VictusCtl/Core/KeyMap.cs`; Test `tests/VictusCtl.Tests/KeyMapTests.cs`, `ModeTests.cs`

**Interfaces:**
- Produces: `enum Mode { Eco, Quiet, Default, Performance }`; `enum ThermalPolicy { Quiet, Default, Performance }`; `enum CurveKind { Quiet, Normal, Aggressive }`; `enum PowerPlanKind { Saver, Balanced, HighPerformance }`; `record ModeProfile(ThermalPolicy Policy, bool DgpuOn, CurveKind Curve, PowerPlanKind Plan)`; `static ModeProfile ModeProfiles.For(Mode m)`; `[Flags] enum Modifiers { None=0, Shift=1, Ctrl=2, Alt=4 }`; `static Mode KeyMap.Next(Mode current, Modifiers mods)`.

- [ ] **Step 1: Write failing tests**

```csharp
[Theory]
[InlineData(Mode.Default, Modifiers.None, Mode.Performance)]
[InlineData(Mode.Performance, Modifiers.None, Mode.Default)]
[InlineData(Mode.Eco, Modifiers.None, Mode.Default)]
[InlineData(Mode.Quiet, Modifiers.None, Mode.Default)]
[InlineData(Mode.Performance, Modifiers.Shift, Mode.Quiet)]
[InlineData(Mode.Default, Modifiers.Ctrl, Mode.Eco)]
[InlineData(Mode.Default, Modifiers.Ctrl | Modifiers.Shift, Mode.Eco)] // Ctrl wins
public void Next_MapsKeys(Mode cur, Modifiers m, Mode expected) => Assert.Equal(expected, KeyMap.Next(cur, m));

[Fact] public void Eco_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Quiet, false, CurveKind.Quiet, PowerPlanKind.Saver), ModeProfiles.For(Mode.Eco));
[Fact] public void Quiet_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Quiet, true, CurveKind.Quiet, PowerPlanKind.Balanced), ModeProfiles.For(Mode.Quiet));
[Fact] public void Default_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Default, true, CurveKind.Normal, PowerPlanKind.Balanced), ModeProfiles.For(Mode.Default));
[Fact] public void Performance_Profile() => Assert.Equal(new ModeProfile(ThermalPolicy.Performance, true, CurveKind.Aggressive, PowerPlanKind.HighPerformance), ModeProfiles.For(Mode.Performance));
```

If D4 said Alt replaces Shift or Ctrl, change the modifier in the test and in `KeyMap` together.

- [ ] **Step 2:** `dotnet test --filter "KeyMap|Mode"` → FAIL (types missing).
- [ ] **Step 3:** Implement as a `switch` expression each.
- [ ] **Step 4:** `dotnet test --filter "KeyMap|Mode"` → PASS.
- [ ] **Step 5:** Commit `feat: modes and OMEN key map`.

### Task 3: Fan curve and fan controller

**Files:** Create `src/VictusCtl/Core/FanCurve.cs`, `src/VictusCtl/Core/FanController.cs`, `src/VictusCtl/Hardware/IHardware.cs`; Test `tests/VictusCtl.Tests/FanCurveTests.cs`, `FanControllerTests.cs`, `FakeHardware.cs`

**Interfaces:**
- Produces:
  - `record SensorReading(double? CpuTemp, double? GpuTemp, double CpuLoad, double GpuLoad)` (loads 0–100)
  - `interface IHardware { SensorReading Read(); (int Cpu, int Gpu) FanRpm(); int MaxFanLevel { get; } void SetFanLevel(int cpu, int gpu); void SetMaxFan(bool on); void ReleaseFanControl(); void SetThermalPolicy(ThermalPolicy p); void SetDgpu(bool on); IReadOnlyList<string> DgpuProcesses(); void SetPowerPlan(PowerPlanKind k); }`
  - `class FanCurve(IReadOnlyList<(double Temp, double Percent)> points, double loadWeight)` with `double EffectiveTemp(SensorReading r)` and `double PercentFor(double effTemp)`
  - `class FanController(IHardware hw, Func<CurveKind, FanCurve> curves)` with `CurveKind Curve { get; set; }`, `int? ManualPercent { get; set; }` (null = auto), `bool Failed { get; }`, `event Action<string> Error`, `void Tick()`
- Values (defaults, stored in config by Task 4):
  - `loadWeight = 0.15` → `EffectiveTemp = max(cpu, gpu ?? cpu) + 0.15 * max(cpuLoad, gpuLoad)`
  - Quiet: (50,0) (60,25) (70,40) (80,60) (90,100); Normal: (45,20) (60,35) (70,55) (80,75) (88,100); Aggressive: (40,30) (55,50) (65,70) (75,90) (82,100). Linear between points, clamped at ends.
  - Level = `round(percent / 100 * MaxFanLevel)`, same level for CPU and GPU fan.
  - Hysteresis: raise immediately; lower only when `effTemp <= tempAtLastRaise - 4`.
  - Safety uses raw `max(cpu, gpu)` (no load boost): ≥ 95 → `SetMaxFan(true)`; while in safety, ticks do nothing else until raw < 85, then `SetMaxFan(false)` and normal logic resumes. Safety overrides manual.
  - If D1 says levels expire, re-send current level at least every 60 s even when unchanged.

- [ ] **Step 1: Write failing tests**

```csharp
// FanCurveTests
[Fact] public void PercentFor_Interpolates() => Assert.Equal(32.5, Curves.Quiet.PercentFor(65), 3);
[Fact] public void PercentFor_ClampsLow() => Assert.Equal(0, Curves.Quiet.PercentFor(30));
[Fact] public void PercentFor_ClampsHigh() => Assert.Equal(100, Curves.Quiet.PercentFor(99));
[Fact] public void EffectiveTemp_AddsLoad() => Assert.Equal(85, Curves.Quiet.EffectiveTemp(new(60, 70, 100, 0)), 3); // max(60,70) + 0.15*100
[Fact] public void EffectiveTemp_NoGpu_UsesCpu() => Assert.Equal(60, Curves.Quiet.EffectiveTemp(new(60, null, 0, 0)), 3);

// FanControllerTests (FakeHardware: MaxFanLevel = 50, records calls, settable Reading)
[Fact] public void Tick_Auto_SetsLevelFromCurve()      // Normal, reading (70,null,0,0) → SetFanLevel(28,28)
[Fact] public void Tick_Lowers_OnlyAfter4Degrees()     // 80°C then 78°C → no lower; then 75°C → lower
[Fact] public void Tick_Manual_UsesManualPercent()     // ManualPercent=60 → SetFanLevel(30,30) regardless of temp
[Fact] public void Tick_95_GoesMaxFan_EvenInManual()   // reading 95 → SetMaxFan(true), no SetFanLevel
[Fact] public void Tick_Safety_HoldsUntilBelow85()     // 95 → 88 (still max, no calls) → 84 → SetMaxFan(false) then SetFanLevel
[Fact] public void Tick_NoCpuTemp_GoesMaxFan()         // reading (null,null,..) → SetMaxFan(true)
[Fact] public void Tick_SetFanThrows_StopsAndReportsOnce() // SetFanLevel throws → Error raised once, Failed==true, next Tick makes no hardware calls
```

Write each commented scenario as a full xUnit test with those exact inputs and assertions on `FakeHardware.Calls`.

- [ ] **Step 2:** `dotnet test --filter "Fan"` → FAIL.
- [ ] **Step 3:** Implement `FanCurve`, `FanController`, `IHardware`, `FakeHardware`.
- [ ] **Step 4:** `dotnet test --filter "Fan"` → PASS.
- [ ] **Step 5:** Commit `feat: load-aware fan curves with safety`.

### Task 4: Config

**Files:** Create `src/VictusCtl/Core/Config.cs`; Test `tests/VictusCtl.Tests/ConfigTests.cs`

**Interfaces:**
- Produces: `class Config { Mode Mode = Default; int? ManualPercent = null; bool StartWithWindows = true; double LoadWeight = 0.15; Dictionary<CurveKind, List<double[]>> Curves /* Task 3 defaults */; }`, `static Config Config.Load(string path)`, `void Save(string path)`, `FanCurve CurveFor(CurveKind k)`. Default path `%APPDATA%\victus-ctl\config.json`. `System.Text.Json`, enums as strings, indented.

- [ ] **Step 1: Write failing tests:** `Load_MissingFile_ReturnsDefaults` (Mode == Default, Curves has 3 entries), `SaveThenLoad_RoundTrips` (Mode=Eco, ManualPercent=40), `Load_CorruptFile_ReturnsDefaults` (file content `"{not json"` → defaults, and file is rewritten so a second `Load` parses), `Load_CurveWithUnsortedPoints_IsSorted`.
- [ ] **Step 2:** `dotnet test --filter Config` → FAIL.
- [ ] **Step 3:** Implement. Corrupt file: catch `JsonException`, return defaults and `Save`.
- [ ] **Step 4:** `dotnet test --filter Config` → PASS.
- [ ] **Step 5:** Commit `feat: config file`.

### Task 5: Real hardware

**Files:** Create `src/VictusCtl/Hardware/VictusHardware.cs`, `Sensors.cs`, `GpuSwitch.cs`, `PowerPlan.cs`; Test `tests/VictusCtl.Tests/GpuSwitchTests.cs`

**Interfaces:**
- Consumes: `HpBios.Call` (Task 1), `IHardware`, enums (Tasks 2–3), spike values D1–D6.
- Produces: `class VictusHardware : IHardware` using spike codes; `static IReadOnlyList<string> GpuSwitch.ParseProcesses(string nvidiaSmiOutput)`.
- Sources:
  - GPU temp/load: `nvidia-smi --query-gpu=temperature.gpu,utilization.gpu --format=csv,noheader,nounits` (path `%ProgramFiles%\NVIDIA Corporation\NVSMI\nvidia-smi.exe` or `System32\nvidia-smi.exe`). Any failure or dGPU off → `GpuTemp = null, GpuLoad = 0`. `// shortcut: spawns a process every 2 s (~30 ms); switch to NVML P/Invoke if CPU idle target is missed.`
  - CPU load: `PerformanceCounter("Processor Information", "% Processor Utility", "_Total")`, clamp 0–100.
  - CPU temp: per D2.
  - dGPU: `pnputil /disable-device "<InstanceId>"` / `/enable-device`, InstanceId found at startup from `Win32_PnPEntity` `PCI\VEN_10DE%`. Non-zero exit → throw.
  - `DgpuProcesses()`: run plain `nvidia-smi`, parse the "Processes" table; return process names, skip `N/A`-named entries.
  - Power plan: per D6.

- [ ] **Step 1: Write failing test** `ParseProcesses_ReadsTable` using a fixture string copied from real `nvidia-smi` output on this machine (with one app open), asserting the expected names; and `ParseProcesses_NoProcesses_Empty` with the "No running processes found" fixture.
- [ ] **Step 2:** `dotnet test --filter GpuSwitch` → FAIL.
- [ ] **Step 3:** Implement the four files.
- [ ] **Step 4:** `dotnet test --filter GpuSwitch` → PASS; `dotnet build` → 0 errors.
- [ ] **Step 5:** Commit `feat: Victus hardware access`.

### Task 6: Mode manager

**Files:** Create `src/VictusCtl/Core/ModeManager.cs`; Test `tests/VictusCtl.Tests/ModeManagerTests.cs`

**Interfaces:**
- Consumes: `IHardware`, `ModeProfiles`, `FanController`, `Config`.
- Produces: `class ModeManager(IHardware hw, FanController fans, Config cfg, Func<IReadOnlyList<string>, bool, bool> confirmEco)` — `confirmEco(processNames, externalDisplay)` returns true to proceed; `Mode Current { get; }`; `event Action<Mode> Changed`; `Task<bool> RequestAsync(Mode m)` (false if dropped/cancelled); `Task ReapplyAsync()`; `Func<bool> HasExternalDisplay` property (default `() => Screen.AllScreens.Length > 1`).
- Apply order: power plan → thermal policy → dGPU (only when it changes) → `fans.Curve`. Eco confirm is asked only when entering Eco and `DgpuProcesses()` is non-empty or an external display exists. Saves `cfg.Mode`.

- [ ] **Step 1: Write failing tests:** `Request_Performance_AppliesProfile` (calls in order SetPowerPlan(HighPerformance), SetThermalPolicy(Performance); fans.Curve == Aggressive; Changed raised), `Eco_WithGpuProcess_AsksAndDisablesOnYes`, `Eco_Cancelled_KeepsMode` (confirm returns false → Current unchanged, no SetDgpu call, returns false), `LeavingEco_ReenablesDgpu`, `Request_WhileApplying_IsDropped` (FakeHardware blocks SetDgpu on a `TaskCompletionSource`; second `RequestAsync` returns false; after release Current == first request), `Reapply_SendsCurrentProfileAgain`.
- [ ] **Step 2:** `dotnet test --filter ModeManager` → FAIL.
- [ ] **Step 3:** Implement; guard with an `int` flag via `Interlocked.CompareExchange`; run hardware calls on `Task.Run`.
- [ ] **Step 4:** `dotnet test --filter ModeManager` → PASS.
- [ ] **Step 5:** Commit `feat: mode manager`.

### Task 7: OMEN key listener

**Files:** Create `src/VictusCtl/Input/OmenKeyListener.cs`

**Interfaces:**
- Consumes: `Modifiers` (Task 2), D4 values.
- Produces: `class OmenKeyListener : IDisposable` with `event Action<Modifiers> Pressed`; `void Start()`. Uses `ManagementEventWatcher` on `root\wmi` with query `SELECT * FROM hpqBEvnt WHERE eventId = <D4 id>`, filters `eventData == <D4 data>`, reads modifiers with `GetAsyncKeyState` at event time.

- [ ] **Step 1:** Implement (no unit test: thin OS wrapper).
- [ ] **Step 2:** Apply D4's "stop Hub launching" step (document the exact command in `docs/spike-results.md`).
- [ ] **Step 3 (manual):** temporary `probe key` subcommand prints each `Pressed` value; user presses OMEN / Shift+OMEN / Ctrl+OMEN → prints `None`, `Shift`, `Ctrl`, and OMEN Hub does not open.
- [ ] **Step 4:** Commit `feat: OMEN key listener`.

### Task 8: Tray app, panel, OSD, autostart, crash safety

**Files:** Create `src/VictusCtl/UI/TrayApp.cs`, `PanelForm.cs`, `Osd.cs`, `Autostart.cs`; Modify `src/VictusCtl/Program.cs`

**Interfaces:**
- Consumes: everything above.
- Produces: runnable app.
- Behavior:
  - `Program.Main`: named mutex `Global\victus-ctl` (second instance exits); `probe` arg → Task 1 probe; else `hw.ReleaseFanControl()` first, then run `TrayApp`. `AppDomain.UnhandledException`, `Application.ThreadException`, `ProcessExit` → `ReleaseFanControl()` + `SetMaxFan(false)` in try/catch.
  - `TrayApp`: `NotifyIcon` (left click → panel, right click menu: Exit). `System.Windows.Forms.Timer` 2000 ms → `fans.Tick()` and panel refresh. `SystemEvents.PowerModeChanged` (Resume, StatusChange) → `ReapplyAsync()`. `OmenKeyListener.Pressed` → `RequestAsync(KeyMap.Next(Current, mods))`. `ModeManager.Changed` → `Osd.Show(mode)` + tray tooltip. `FanController.Error` → balloon tip.
  - `PanelForm` (borderless, near tray): 4 mode buttons (current highlighted), Auto/Manual toggle + 0–100 slider (writes `ManualPercent`, saved), CPU/GPU temp (GPU shows "off" when dGPU off), fan RPMs, "Start with Windows" checkbox, fan-error line when `Failed`.
  - `Osd` (overlay): borderless, topmost, click-through (`WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW`), never steals focus from a game. Semi-transparent dark rounded box, bottom-center of the primary screen, large mode name (`ECO` / `QUIET` / `DEFAULT` / `PERFORMANCE`) plus one small line (`NVIDIA kapalı` in Eco, otherwise the fan state `Fan: Auto` / `Fan: Manuel %60`). Visible 1.5 s, fades out over 0.3 s; a new switch restarts the timer instead of stacking. Also shown when the safety rule triggers: `FAN MAX — 95°C`. `// shortcut: not visible over exclusive-fullscreen games (only borderless/windowed); a DirectX hook would be needed for that.`
  - `Autostart.Enable(exePath)`: `schtasks /create /tn victus-ctl /tr "\"<exe>\"" /sc onlogon /rl highest /f`; `Disable()`: `schtasks /delete /tn victus-ctl /f`. Startup applies `cfg.Mode`.
  - Eco confirm dialog text (Turkish): `"NVIDIA kapatılacak. Kullanan programlar: {list}. {HDMI satırı}Devam edilsin mi?"`, HDMI line: `"Harici monitör kararabilir. "`.

- [ ] **Step 1:** Implement.
- [ ] **Step 2:** `dotnet test` → all PASS; `dotnet build` → 0 errors.
- [ ] **Step 3 (manual, elevated):** run app → tray icon shows; panel opens; each mode button changes tooltip and OSD; Manual 60% raises fan RPM; kill process in Task Manager → fans return to BIOS control within D1's timeout.
- [ ] **Step 4:** Commit `feat: tray app and panel`.

### Task 9: Publish and acceptance

**Files:** Create `README.md` (Turkish: what it does, how to run, key map, how to uninstall).

- [ ] **Step 1:** `dotnet publish src/VictusCtl -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish` → `publish/victus-ctl.exe` exists.
- [ ] **Step 2 (manual checklist, user):**
  - Autostart on, reboot → app running, last mode applied, no UAC prompt.
  - OMEN → Default/Performance toggle; Shift+OMEN → Quiet; Ctrl+OMEN → Eco (NVIDIA disabled in Device Manager); OMEN from Eco → Default (NVIDIA back).
  - Sleep/wake → mode still applied.
  - Task Manager: < 50 MB RAM, ~0% CPU idle.
- [ ] **Step 3:** Commit `docs: README and release build`.
