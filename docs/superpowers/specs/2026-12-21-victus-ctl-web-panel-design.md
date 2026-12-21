# victus-ctl — Web panel + fan UI (design addendum)

Date: 2026-12-21. Status: approved by user (option C + "design the fan section too, finish the missing code, we test later").
Base spec: `2026-12-21-victus-ctl-design.md`.

## Intent

The WinForms panel looks plain. Replace it with a web-style panel (HTML/CSS/JS in WebView2) in the look of mockup C: near-black, lime accent `#d4ff3a`, pill mode switcher, temperature bars, smooth counters. Include a complete fan section. Finish the code gaps so the remaining hardware tests can run later.

## Decisions (user)

- Option C: WebView2-hosted HTML panel. Cost accepted: ~+50 MB RAM, ~0.5 s first open.
- Fan section is designed and coded fully now; fan hardware is tested later, by the user, at idle.

## Decisions (mine, correctable)

- One self-contained `src/VictusCtl/Web/panel.html` (inline CSS/JS, no external requests, no CDN, no web fonts), embedded as a resource; loaded with `NavigateToString`. Same file opens in a normal browser with a mock bridge (`?mock`) for preview and `/jury` scoring.
- WebView2 created on first open, kept alive hidden afterwards.
- Panel window 360×600 logical px, borderless, bottom-right above the taskbar, hides on deactivate / Esc.
- Overlay (OSD) stays WinForms (click-through) but restyled to the panel's palette: lime title.
- `prefers-reduced-motion`: no transitions, numbers jump.
- Fan control stays OFF by default (`Config.FanControl = false`). Turning it on from the panel shows a native confirm dialog (Turkish warning). The 95 °C rule always applies while on.
- Safety while fan control is on, unchanged: implausible temp → max fan; hardware error → max fan; release → max fan (a safe "back to BIOS auto" command is still unverified).
- Probe: remove the "level 0" restore step (it stopped the fans at 100 °C); every probe write step refuses to run unless the thermal-zone temp is readable and < 80 °C.

## Bridge protocol (JSON over `chrome.webview` messages)

C# → page (`PostWebMessageAsJson`), sent on open, on every change, and every 2 s while visible:

```json
{ "type": "state",
  "mode": "Eco|Quiet|Default|Performance",
  "cpuTemp": 81.3, "gpuTemp": 55.0, "cpuLoad": 64, "gpuLoad": 3,
  "dgpuOn": true,
  "fanControl": false, "fanManualPercent": null, "fanSafety": false, "fanError": null,
  "cpuRpm": 4400, "gpuRpm": 4800,
  "fanCurve": [[45,20],[60,35],[70,55],[80,75],[88,100]], "effectiveTemp": 72.4,
  "startWithWindows": false, "blockHub": true }
```

Nulls mean "not readable". `fanCurve` is the current mode's curve (°C, %).

Page → C# (`chrome.webview.postMessage`):

| message | effect |
|---|---|
| `{type:"ready"}` | C# sends state |
| `{type:"mode", mode}` | request mode (same path as OMEN key) |
| `{type:"fanControl", on}` | on: native confirm dialog first; off: release fans, stop ticking |
| `{type:"fanManual", percent}` | 20–100 manual, `null` = auto |
| `{type:"autostart", on}` / `{type:"blockHub", on}` | as today |
| `{type:"hide"}` | hide panel |

Unknown or malformed messages are ignored.

## Panel content

1. Header: `VICTUS·CTL`, big current mode name, hint "OMEN ile değiştir · Shift Quiet · Ctrl Eco".
2. Mode pill switcher, 4 icons (Eco leaf, Quiet, Default, Performance bolt) with labels; sliding lime indicator.
3. Temps: CPU and GPU bars with animated numbers; color shifts lime → amber (≥80) → red (≥90). GPU shows "kapalı" when dGPU off.
4. Fan section:
   - off: card "Fanlar BIOS kontrolünde" + toggle "Fan kontrolü (deneysel)".
   - on: Auto/Manual segmented control; manual slider 20–100 %; RPM for both fans; small SVG chart of the current curve with a dot at `effectiveTemp`; safety banner when `fanSafety` ("FAN MAX — güvenlik"); error line when `fanError`.
5. Footer toggles: "Windows ile başlat", "OMEN tuşu Hub'ı açmasın".

All copy Turkish. Keyboard focus visible; buttons are `<button>`; toggles are `role="switch"` with `aria-checked`.
