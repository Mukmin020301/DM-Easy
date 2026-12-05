# DMEZ and UniDyn (KZR DYNOMAS) - project context

Recorded 27 Nov 2026.

## Two products, same engine
| | DMEZ | UniDyn / DYNOMAS |
|---|---|---|
| Developed by | Our company | Our company's code, interface for KZR |
| Users | General: outside workshops, and Focus itself | KZR DYNOMAS |
| Code | Repo root (`DynMonEZ.vbproj`, `Form1.vb`) | `UniDyn/UniDyn/` (`UniDyn.vb` + WPF windows) |
| Interface | `dmez_interface.png` | Target: `Dynomas mockup ui.png`. Now: `unidyn_revived_2026-11-27.png` |

The two are separate programs. The engine is the same.

## KZR work
- Revive the UniDyn interface to match the KZR mockup. Mostly skinning.
- Keep the old working UniDyn code. Do not invent new things.
- Must run on PCs with various screens.
- The interface is partly revived; many functions do not work yet.
- Status of each control: https://claude.ai/artifact/HRjHSyUMQNr9ixJQa8TYH9

## Code comparison (static check, nothing built or run)
- Shared lineage: 46 routine names appear in both `Form1.vb` and `UniDyn.vb`, but only 9 of those have matching bodies (ignoring spaces and comments).
- Both send `M`, `M0` and `S` style controller commands. Controller protocol equivalence was not fully checked.
- So do not assume a fix or function in one program can be copied straight into the other.
- Use UniDyn's own behaviour as the reference for KZR. DMEZ is a separate product.

## Seen in the current revived screen
- The shop-name banner shows a clipped controller message ("... Power on, connect and click CO...") instead of the name. The new screen has no COM button.
- Both dials show Dyno RPM; the mockup shows Engine RPM (left) and Speed km/h (right).
- AFR, IAT, MAP and Volt show values while offline; they are not live data.
- Not in the mockup: ATPS speed control bar, Light, Full and Calibrations buttons.
