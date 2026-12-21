# victus-ctl — App window, curve editor, smart fan floor (design addendum 2)

Date: 2026-12-21. Status: user chose smart floor (A); other proposals stated in chat without objection.
Previous: `2026-12-21-victus-ctl-web-panel-design.md`.

## User requests

1. A normal app window instead of the tray popup ("hoşuma gitmedi").
2. Allow fan below 20 %.
3. Edit the temperature → fan curve themselves.
4. Nicer automatic-mode design.
5. Remove the "V"-ish mark (user: "hiç güzel olmamış").

## Decisions

- **Window:** sizable WinForms window hosting WebView2, title "victus-ctl", taskbar icon, start 1000×650, minimum 900×600, dark title bar (DWM immersive dark mode + caption color `#0b1530` where supported). Close (X) hides to tray; the app keeps running for the OMEN key. Tray: left-click or "Aç" opens the window; "Çıkış" quits. Launched by the user → window shows. Launched by the autostart task with `--tray` → starts hidden.
- **Smart floor (user choice A):** `MinPercent` depends on the raw max(CPU,GPU) temperature: below 50 °C floor 0 % (fans may stop); at or above 50 °C floor 20 %; hysteresis: once the floor went to 20 %, it returns to 0 % only below 46 °C. 95 °C → max fan unchanged. Applies to curve and manual alike. Manual slider range 0–100.
- **Curve editor:** each curve kind (Sessiz=Quiet, Normal, Agresif=Aggressive) has exactly 5 points. Temps strictly increasing within 30–100 °C; percents 0–100 and non-decreasing left to right. Drag points in a large chart; a tab row picks which curve to edit (default: the active mode's curve); "Varsayılana dön" resets that curve. The chart shades < 50 °C as "fan durabilir" and draws the 20 % floor line from 50 °C.
- **Auto-mode design:** large live chart with the operating point, target % and both RPMs prominent; manual mode shows the slider with the floor rule hint.
- **Mark:** removed; wordmark "VICTUS·CTL" + gradient underline only.

## Bridge additions

State gains:

```json
"fanCurves": { "Quiet": [[50,20],...5], "Normal": [...], "Aggressive": [...] },
"activeCurve": "Normal",
"fanFloor": { "stopBelow": 50, "floor": 20 }
```
(`fanCurve` stays = `fanCurves[activeCurve]`.)

Page → C#:

| message | effect |
|---|---|
| `{type:"curve", kind:"Quiet\|Normal\|Aggressive", points:[[t,p]×5]}` | validate (rules above) → save to config; invalid → ignored |
| `{type:"curveReset", kind}` | restore default curve for that kind |

`fanManual` percent clamps to 0–100 (was 20–100).

## Known risk (tell the user)

A fan at 0 % is only safe while victus-ctl is running and watching temperature. If the app is killed (Task Manager) while fans are stopped, nothing restarts them until reboot or BIOS timeout (unknown). Fan control stays off by default and is untested on hardware.
