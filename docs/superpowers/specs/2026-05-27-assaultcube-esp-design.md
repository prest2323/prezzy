# AssaultCube ESP — Design Spec

**Date:** 2026-05-27
**Status:** Approved (verbal: "Goal set: make a simple esp for assult cube")
**Author:** Claude (with Preston Lukens)

## Purpose

A minimal **external ESP** ("Extra Sensory Perception") overlay for AssaultCube 1.3.0.2. The overlay draws boxes around enemy players in real time by reading the game's memory through `OpenProcess` / `ReadProcessMemory` and projecting world positions to screen coordinates with the game's view matrix.

**Educational goals:**
- Understand the full external-cheat pipeline: process handle → offset read → pointer chain walk → world-to-screen projection → transparent overlay drawing.
- Use AssaultCube because its source is open (assaultcube/AC on GitHub) — every offset and struct has a verifiable answer.

## Non-goals

- Aimbot, triggerbot, no-recoil, or any input manipulation.
- Internal injection (DLL inject + render hook). External overlay only.
- Anti-cheat evasion (AC has none; that's the point).
- Other games (architecture is hard-coded to AC's structs for v1).
- A configurable GUI to toggle features.

## Architecture

```
ac-esp/
  pyproject.toml
  src/ac_esp/
    __init__.py
    __main__.py        # entrypoint: python -m ac_esp
    process.py         # OpenProcess / ReadProcessMemory (via pymem)
    offsets.py         # AC 1.3.0.2 offset constants + validation
    game_state.py      # Reads localplayer, entlist, projects positions to screen
    math3d.py          # vec3, mat4, world-to-screen
    overlay.py         # Transparent topmost Win32 layered window + GDI/Direct2D drawing
    main_loop.py       # Reads game state at ~60Hz, redraws overlay
  tests/
    test_math3d.py     # Pure math tests (no game required)
    test_offsets.py    # Offset sanity (struct sizes, ranges)
  README.md
```

### Process flow

1. `process.py` opens a handle to `ac_client.exe` (the AC process name) with `PROCESS_VM_READ | PROCESS_QUERY_INFORMATION`. Gets the base address of the main module.
2. `offsets.py` exposes the known offsets for 1.3.0.2, relative to the module base. Each offset cites the AC source file + line as documentation.
3. `game_state.py` on every tick:
   - Reads `localplayer` pointer (single dereference from module base).
   - Reads `numplayers` and the `players` entity array.
   - For each entity: reads position (`vec3`), health, team, alive flag.
   - Reads the active view matrix from the game's renderer.
4. `math3d.py` converts world (x,y,z) → screen (x,y) using the view matrix and the overlay's known size.
5. `overlay.py` clears the layered window and draws a 2D box around each visible enemy. Color-coded by team.
6. Loop at ~60Hz. No threading complexity in v1 — single-threaded main loop is fine for ~32 entities.

### Offsets (starting set — to be verified against the user's specific binary)

Public AssaultCube 1.3.0.2 offsets that the v1 ESP needs:

- `LOCAL_PLAYER` (pointer to local `fpsent`)
- `ENTITY_LIST` (pointer to `vector<fpsent*>`)
- `NUM_PLAYERS` (int count of network players)
- `VIEW_MATRIX` (4x4 float, world-to-clip)

Per-entity offsets within `fpsent`:
- `pos` (vec3, head position)
- `health` (int)
- `team` (int: 0=CLA, 1=RVSF, etc.)
- `state` (int: 0=alive, 1=dead, 2=spawning, etc.)
- `name` (char[16])

These will be checked into `offsets.py` from public references ([Silme94/Assault-Cube-1.3.0.2-Offsets](https://github.com/Silme94/Assault-Cube-1.3.0.2-Offsets)), then verified at runtime by sanity checks (e.g., localplayer health ∈ [0, 200], position not NaN, num_players ∈ [0, 32]). If sanity fails, the ESP reports the mismatch instead of silently drawing garbage — this is the "your binary doesn't match the assumed offsets" diagnostic.

### Overlay implementation

- Layered window (`WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOPMOST | WS_EX_TOOLWINDOW`).
- `SetLayeredWindowAttributes` with a chroma key (e.g., magenta) for transparency.
- GDI for drawing in v1 (no D2D yet — fewer dependencies, fine for box rendering at 60Hz).
- Positioned over the AC window via `FindWindow("AssaultCube", null)` + `GetClientRect`. Repositions on game window move/resize each tick.

### World-to-screen

Standard view-matrix projection:

```
clip = view_matrix * vec4(world.x, world.y, world.z, 1)
if clip.w <= 0:  return None    # behind camera
ndc = clip.xyz / clip.w
screen.x = (ndc.x * 0.5 + 0.5) * width
screen.y = (1 - (ndc.y * 0.5 + 0.5)) * height
```

Box height is derived from distance: a known player height (AC ~57 units head-to-feet) projected to screen gives the box height.

## Stack

- Python 3.11+
- `pymem` — process handle, ReadProcessMemory, module enumeration
- `pywin32` — Win32 calls (layered window, FindWindow, SetWindowPos, GDI)
- `pytest` — tests
- `uv` — package manager

Single binary, no Java, no native compilation, runs from a venv.

## Testing strategy

The math is testable without the game. The IO is not (requires running AC).

- **Unit tests** (CI-runnable): `test_math3d.py` covers vec3 ops, mat4 multiply, world-to-screen for known inputs.
- **Offset sanity tests**: `test_offsets.py` checks struct-size assumptions (e.g., `fpsent` is at least N bytes; offset values are within plausible ranges).
- **Manual integration**: documented in README. Launch AC → run a local server with bots → start ESP → boxes should track bots. v1 has no automated integration test.

## Error handling

- Process not found → clear message ("AssaultCube not running"), exit 1.
- Offset sanity fails → clear message naming which offset diverged, suggest re-deriving (via the planned `game-offset-mcp`), exit 1.
- Read failure mid-loop → log and skip that tick. Don't crash.
- Overlay window creation failure → clear message, exit 1.

## Risks

- **Offsets may not match your specific build.** Public offsets target a specific compilation of 1.3.0.2; if you got AC from a different mirror it may differ. The sanity checks catch this; the user then re-derives via Cheat Engine or the future MCP.
- **GDI on a fast loop can flicker.** v1 uses double-buffered GDI; if flicker is bad, v1.5 swaps in Direct2D.
- **`pymem` requires Administrator** to open a handle to the AC process on some Windows configs. Documented in README.

## What the user provides

1. AssaultCube installed and runnable (already done — confirmed).
2. Run the ESP from an elevated terminal (`Run as Administrator`).
3. A local AC server with bots, or any AC match, to verify the ESP draws boxes on enemies.

## Follow-on work (deferred, has its own spec)

`game-offset-mcp` (see `2026-05-27-game-offset-mcp-design.md`) becomes useful as soon as we want to derive offsets ourselves instead of trusting the public list — and to migrate offsets when the game gets a new build. Building the ESP first gives us a working artifact and a real consumer for the MCP's outputs.
