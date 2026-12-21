# victus-ctl — Design

Project / app name: **victus-ctl** (executable `victus-ctl.exe`).
Status: approved by user 2026-12-21.

Date: 2026-12-21
Target machine: HP Victus by HP Laptop 16-e0xxx (AMD Ryzen, AMD Radeon iGPU + NVIDIA RTX 3050 Ti Laptop GPU), Windows 11.

## Intent

Replace OMEN Gaming Hub (heavy, slow, ads, account prompts) with a small tray app that does only what the user uses: performance modes, fan control, and the OMEN key.

## Goals

1. Four modes: **Eco, Quiet, Default, Performance**.
2. Automatic fan control per mode, driven by temperature **and** load.
3. Manual fan mode: user pins a fixed fan speed.
4. OMEN key switches modes (see key map) instead of opening OMEN Gaming Hub.
5. Tray icon + small popup panel; starts with Windows; remembers last mode.

## Non-goals

- Keyboard RGB, macros, game library, overclocking, network booster, accounts, telemetry.
- Support for other HP models (may work, not tested or promised).
- Installer (single portable `.exe` is enough).

## Anti-goals (failure even if it "works")

- Laptop overheats because our fan logic misbehaved or the app crashed.
- App is as heavy as OMEN Hub (target: < 50 MB RAM, ~0% CPU idle).
- Switching to Eco kills a running game or loses user work without warning.

## Modes (user-decided names; mapping is the builder's starting proposal)

| Mode | HP thermal policy | NVIDIA dGPU | Fan curve | Windows power plan |
|---|---|---|---|---|
| Eco | Quiet | **Disabled** | Quiet | Power saver |
| Quiet | Quiet | Enabled | Quiet | Balanced |
| Default | Default | Enabled | Normal | Balanced |
| Performance | Performance | Enabled | Aggressive | High performance |

If the BIOS does not support a thermal policy (e.g. Quiet), fall back to the nearest supported one and note it in the UI.

## OMEN key map (user-decided)

| Input | Action |
|---|---|
| OMEN | Toggle Default ↔ Performance. From Eco/Quiet → Default. |
| Shift + OMEN | Quiet |
| Ctrl + OMEN | Eco |

On every switch (key, panel, or safety trigger): an on-screen overlay with the mode name, ~1.5 s, click-through, does not steal focus from games (user request). Modifier state is read (e.g. `GetAsyncKeyState`) at the moment the OMEN key event arrives. If Shift/Ctrl breaks the event on this machine, try Alt.

OMEN Gaming Hub must no longer open on the key. Either uninstall it or stop whatever launches it on the key; the builder determines which mechanism this machine uses.

## Fan control

- Each mode has a curve: input = `max(CPU temp, GPU temp)` adjusted by load (CPU % / GPU %), output = fan level. Load raises the target early so fans spin up before temperature climbs; temperature remains the dominant term. Exact formula and curve points are the builder's call; keep them in a small editable JSON config.
- Hysteresis so fans do not oscillate.
- Manual mode: slider in the panel sets a fixed level; stays until user picks a mode or Auto.
- Poll every ~2 s.

## Safety (required)

- If any temp ≥ 95 °C: set max fan immediately, regardless of mode/manual. Return to normal control once temps are < 85 °C. Mode is not changed. (Builder's call.)
- On app exit or crash: restore BIOS automatic fan control. On startup, also restore it before applying our own control (covers a previous crash).
- If a hardware command fails, stop issuing fan commands and show an error; do not loop.

## Eco: NVIDIA disable

- Disable via Windows device API / `pnputil /disable-device <InstanceId>` (needs admin). Re-enable on leaving Eco. No reboot.
- Before disabling, check for processes using the NVIDIA GPU; if any, warn and let the user cancel.
- Note: HDMI may be wired to the dGPU on this model; external display can go dark in Eco. Show this in the warning if an external display is connected.

## Sleep / power events (builder's call)

- On resume from sleep and on AC/battery change, re-apply the current mode (thermal policy, fan control, dGPU state, power plan). BIOS may reset these on resume.

## Spikes before building (builder's call)

Run on the real machine first; each has a decision point:

1. **Fan commands:** do fan-level / max-fan WMI commands work? If not: see "Fallback scope".
2. **dGPU disable:** does disabling the NVIDIA device keep the internal display on the AMD iGPU and re-enable cleanly? If not, Eco = Quiet + Power saver without dGPU off.
3. **OMEN key:** how does the key event arrive, and does it still arrive with OMEN Gaming Hub's services stopped/uninstalled? Do not uninstall the Hub until this is known. Check Shift/Ctrl modifiers.
4. **Thermal policies:** which of Quiet/Default/Performance the BIOS accepts. Eco and Quiet still differ via dGPU and power plan even if BIOS lacks Quiet.

## Fallback scope

User has controlled the fans on this laptop under Linux (hp-wmi uses the same BIOS WMI interface), so fan commands are expected to work. If the spike still fails: ship without fan control (modes, OMEN key, dGPU on/off, temps) and revisit. (Builder's call; user expects no issue.)

## Panel (tray popup)

- 4 mode buttons, current one highlighted.
- Fan: Auto / Manual toggle, slider for Manual, live RPM for each fan.
- CPU and GPU temperature (GPU shows "off" in Eco).
- "Start with Windows" checkbox.

## Constraints

- Runs elevated (HP WMI BIOS calls and device disable need admin). Autostart via a Scheduled Task with "run with highest privileges" to avoid a UAC prompt each boot.
- Hardware access through HP's WMI BIOS interface (`root\wmi`, `hpqBIntM` / `hpqBEvnt`). Command codes can be taken from the open-source OmenMon project as reference.
- Some Victus BIOSes restrict fan-level commands. Verify on this machine before building the fan feature (spike first).

## Approaches considered

- **A. Use OmenMon as-is.** Fastest, but cannot disable the NVIDIA GPU, UI not the user's, fan logic temperature-only. Rejected.
- **C. Own UI, OmenMon as backend.** Two programs, fragile. Rejected.
- **B. Own C#/.NET tray app talking to HP WMI directly. Chosen** — covers Eco GPU disable, load-aware fans, custom key map.

## Decided by the user

Approach B; four modes and their names; Eco turns off the NVIDIA GPU; auto fan by temperature and load plus manual mode; OMEN key map above.

## Left to the builder

.NET version and UI toolkit (WinForms/WPF), temperature source (HP WMI vs. a sensor library), curve values, toast style, config location, project layout.
