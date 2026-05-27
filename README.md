# ac-esp

External ESP overlay for AssaultCube 1.3.0.2 — an educational project for learning the full external-cheat pipeline against an open-source game with no anti-cheat.

Reads `ac_client.exe` memory via `OpenProcess`/`ReadProcessMemory`, projects enemy world positions to screen with the game's view matrix, and draws boxes on a transparent click-through topmost overlay window.

## Requirements

- Windows 10/11
- .NET 10 SDK (or runtime, if you only want to run a published build)
- AssaultCube 1.3.0.2
- The overlay is built with a manifest requesting elevation — it will trigger UAC on launch.

## Build

```powershell
dotnet build AcEsp.sln -c Release
```

Output is `src\AcEsp\bin\Release\net10.0-windows\AcEsp.exe`.

## Run

1. Launch AssaultCube. Start any match (a local server with bots — "Empty map, BOT mode" — works well).
2. Launch the overlay:

```powershell
dotnet run --project src\AcEsp -c Release
```

Or just run the published `AcEsp.exe`. Accept the UAC prompt. A transparent overlay aligns over the AC window. Enemies get red boxes, teammates green, with `name [hp]` labels.

Close the AC window to exit the overlay automatically.

## Test

```powershell
dotnet test AcEsp.sln -c Release
```

Unit tests cover the projection math. End-to-end overlay/memory testing is manual (requires AC running).

## Troubleshooting

### "AssaultCube is not running"
Launch `ac_client.exe`. Confirm in Task Manager that the process is named exactly `ac_client.exe`.

### "OpenProcess failed (Win32 error 5)"
Error 5 = Access Denied. The manifest already requests elevation; if you see this, ensure you accepted the UAC prompt. On some configs you may need to right-click the exe → Run as Administrator explicitly.

### "Could not find module ac_client.exe in process"
Module enumeration failed across the WoW64 boundary. The fallback path (LIST_MODULES_32BIT) should handle this. If it still fails, file an issue with your Windows version.

### `OffsetSanityException: ... outside [0..200]` (or similar)
The hard-coded offsets in `src\AcEsp\Offsets.cs` don't match your specific AC binary build. Options:
1. Use Cheat Engine to find correct offsets and update `Offsets.cs`.
2. Use [Cheat Engine MCP Bridge](https://github.com/miscusi-peek/cheatengine-mcp-bridge) to have an LLM rederive them.
3. (Future) Use the planned `game-offset-mcp` (see `docs/superpowers/specs/`) to derive offsets statically from the binary.

### Overlay is empty / no boxes
- You must be in an actual match with other players or bots. Editor mode has no entities.
- Confirm AC is in **windowed** or **borderless** mode. Exclusive fullscreen hides the overlay.
- If you see boxes but they're in the wrong place: AC may be running at a different resolution than the overlay client area. The overlay aligns to AC's client rect every frame; if your DPI scaling is unusual it can drift.

### Boxes flicker
The form is double-buffered. If you still see flicker, raise an issue.

## Ethics

External, single-player or local-bot use against open-source AssaultCube — to understand how external cheats work end-to-end. Don't use this on public AC servers, don't harass other players, don't adapt this to other games to gain competitive advantage. The point is the pipeline, not the matches.

## Architecture

| File | Purpose |
|---|---|
| `Math3D.cs` | `Vec3`, `Mat4`, world-to-screen projection |
| `Offsets.cs` | AC 1.3.0.2 module-relative & per-struct offsets (with AC source cross-refs in comments) |
| `AcProcess.cs` | P/Invoke wrapper for `OpenProcess`/`ReadProcessMemory`/module enum, typed reads |
| `GameState.cs` | Per-tick snapshot of local player + enemies + view matrix, with sanity bounds |
| `Overlay.cs` | Transparent WS_EX_LAYERED + WS_EX_TRANSPARENT topmost WinForms window, AC window finder |
| `Program.cs` | 60Hz Tick: align overlay → read snapshot → project → set boxes → repaint |

## Follow-ons (not built yet)

See `docs/superpowers/specs/2026-05-27-game-offset-mcp-design.md` for the planned static-RE MCP that would let an LLM derive these offsets itself from the binary, instead of trusting the hard-coded list here.
