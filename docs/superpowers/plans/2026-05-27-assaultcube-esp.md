# AssaultCube ESP Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a minimal external ESP overlay for AssaultCube 1.3.0.2 that draws boxes around enemies by reading the game's memory and projecting world positions to screen via the view matrix.

**Architecture:** Python process opens a handle to `ac_client.exe`, reads `localplayer` + entity list each tick at ~60Hz, projects each enemy's world position to screen with the view matrix, and draws colored boxes on a transparent topmost Win32 layered window positioned over the AC client area.

**Tech Stack:** Python 3.11+, `pymem` (memory reads), `pywin32` (overlay window + GDI), `pytest` (math-layer tests), `uv` (package manager).

---

## File Structure

```
ac-esp/
  pyproject.toml
  .gitignore
  README.md
  src/ac_esp/
    __init__.py
    __main__.py       # python -m ac_esp entrypoint
    math3d.py         # vec3, mat4, world_to_screen
    offsets.py        # AC 1.3.0.2 offset constants
    process.py        # pymem wrapper: handle, module base, reads
    game_state.py     # snapshot of players + view matrix per tick
    overlay.py        # transparent Win32 overlay + GDI draw helpers
    main_loop.py      # 60Hz read+draw loop, error handling
  tests/
    __init__.py
    test_math3d.py
    test_offsets.py
```

---

## Task 1: Project skeleton + tooling

**Files:**
- Create: `pyproject.toml`
- Create: `.gitignore`
- Create: `README.md`
- Create: `src/ac_esp/__init__.py`
- Create: `tests/__init__.py`

- [ ] **Step 1: Write `pyproject.toml`**

```toml
[project]
name = "ac-esp"
version = "0.1.0"
description = "Minimal external ESP overlay for AssaultCube 1.3.0.2 (educational)"
requires-python = ">=3.11"
dependencies = [
  "pymem>=1.13",
  "pywin32>=306",
]

[project.optional-dependencies]
dev = ["pytest>=8.0"]

[project.scripts]
ac-esp = "ac_esp.__main__:main"

[build-system]
requires = ["setuptools>=68"]
build-backend = "setuptools.build_meta"

[tool.setuptools.packages.find]
where = ["src"]

[tool.pytest.ini_options]
testpaths = ["tests"]
pythonpath = ["src"]
```

- [ ] **Step 2: Write `.gitignore`**

```
.venv/
__pycache__/
*.pyc
*.egg-info/
dist/
build/
.pytest_cache/
fixtures/assaultcube/ac_client.exe
```

- [ ] **Step 3: Write `README.md` skeleton**

```markdown
# ac-esp

External ESP overlay for AssaultCube 1.3.0.2. Educational project — exists to teach the full external-cheat pipeline against an open-source game with no anti-cheat.

## Requirements

- Windows 10/11
- Python 3.11+
- AssaultCube 1.3.0.2
- Run from an **Administrator** terminal (process handle requires elevation on many setups)

## Install

```powershell
uv venv
uv pip install -e ".[dev]"
```

## Run

1. Launch AssaultCube. Start any match (a local server with bots works well).
2. From an Administrator PowerShell:

```powershell
python -m ac_esp
```

A transparent overlay appears over the AC window with boxes on enemies.

## Test

```powershell
pytest
```

(Tests cover the math and offset sanity. End-to-end overlay/memory testing is manual.)
```

- [ ] **Step 4: Create empty package files**

```python
# src/ac_esp/__init__.py
__version__ = "0.1.0"
```

```python
# tests/__init__.py
```

- [ ] **Step 5: Commit**

```powershell
git add pyproject.toml .gitignore README.md src/ tests/
git commit -m "Scaffold ac-esp project"
```

---

## Task 2: 3D math (TDD)

**Files:**
- Create: `tests/test_math3d.py`
- Create: `src/ac_esp/math3d.py`

- [ ] **Step 1: Write failing tests for vec3 and mat4 ops**

```python
# tests/test_math3d.py
import math
import pytest
from ac_esp.math3d import Vec3, Mat4, world_to_screen


def test_vec3_subtract():
    a = Vec3(1.0, 2.0, 3.0)
    b = Vec3(0.5, 1.0, 1.5)
    r = a - b
    assert r.x == pytest.approx(0.5)
    assert r.y == pytest.approx(1.0)
    assert r.z == pytest.approx(1.5)


def test_mat4_identity_multiply_vec4_is_passthrough():
    m = Mat4.identity()
    x, y, z, w = m.transform(2.0, 3.0, 4.0, 1.0)
    assert (x, y, z, w) == pytest.approx((2.0, 3.0, 4.0, 1.0))


def test_world_to_screen_behind_camera_returns_none():
    # A view matrix that puts (0,0,0) behind the camera (clip.w <= 0).
    m = Mat4([
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, -1,   # forces clip.w = -1 for any world point
    ])
    assert world_to_screen(m, Vec3(0, 0, 0), 1920, 1080) is None


def test_world_to_screen_center_of_ndc_maps_to_screen_center():
    # Identity-ish matrix: clip = (0, 0, 0, 1) -> ndc = (0, 0, 0) -> center.
    m = Mat4.identity()
    sx, sy = world_to_screen(m, Vec3(0, 0, 0), 1920, 1080)
    assert sx == pytest.approx(960.0)
    assert sy == pytest.approx(540.0)


def test_world_to_screen_top_right_ndc_maps_to_top_right_screen():
    # Construct a matrix where world (1,1,0) -> clip (1,1,0,1) -> ndc (1,1,0).
    # NDC y=+1 should map to screen y=0 (top), NDC x=+1 -> screen x=width.
    m = Mat4([
        1, 0, 0, 0,
        0, 1, 0, 0,
        0, 0, 1, 0,
        0, 0, 0, 1,
    ])
    sx, sy = world_to_screen(m, Vec3(1, 1, 0), 1920, 1080)
    assert sx == pytest.approx(1920.0)
    assert sy == pytest.approx(0.0)
```

- [ ] **Step 2: Run to verify failure**

```powershell
pytest tests/test_math3d.py -v
```

Expected: ImportError or ModuleNotFoundError on `ac_esp.math3d`.

- [ ] **Step 3: Implement `math3d.py`**

```python
# src/ac_esp/math3d.py
"""Minimal 3D math for world-to-screen projection.

Row-major 4x4 matrices stored as a flat 16-tuple in row-major order:
  m[0..3]  = row 0
  m[4..7]  = row 1
  m[8..11] = row 2
  m[12..15]= row 3

AssaultCube exposes a row-major projection*view matrix in memory, so we
match that convention to avoid transposing on every read.
"""

from __future__ import annotations
from dataclasses import dataclass


@dataclass(frozen=True)
class Vec3:
    x: float
    y: float
    z: float

    def __sub__(self, other: "Vec3") -> "Vec3":
        return Vec3(self.x - other.x, self.y - other.y, self.z - other.z)


@dataclass(frozen=True)
class Mat4:
    m: tuple

    def __init__(self, m):
        object.__setattr__(self, "m", tuple(float(v) for v in m))
        if len(self.m) != 16:
            raise ValueError(f"Mat4 needs 16 values, got {len(self.m)}")

    @classmethod
    def identity(cls) -> "Mat4":
        return cls([
            1, 0, 0, 0,
            0, 1, 0, 0,
            0, 0, 1, 0,
            0, 0, 0, 1,
        ])

    def transform(self, x: float, y: float, z: float, w: float) -> tuple:
        m = self.m
        return (
            m[0] * x + m[1] * y + m[2]  * z + m[3]  * w,
            m[4] * x + m[5] * y + m[6]  * z + m[7]  * w,
            m[8] * x + m[9] * y + m[10] * z + m[11] * w,
            m[12]* x + m[13]* y + m[14] * z + m[15] * w,
        )


def world_to_screen(view: Mat4, world: Vec3, width: int, height: int):
    """Project a world-space point to screen-space pixels.

    Returns (sx, sy) in pixels, or None if the point is behind the camera.
    """
    cx, cy, cz, cw = view.transform(world.x, world.y, world.z, 1.0)
    if cw <= 0.0:
        return None
    ndc_x = cx / cw
    ndc_y = cy / cw
    sx = (ndc_x * 0.5 + 0.5) * width
    sy = (1.0 - (ndc_y * 0.5 + 0.5)) * height
    return (sx, sy)
```

- [ ] **Step 4: Run tests to verify pass**

```powershell
pytest tests/test_math3d.py -v
```

Expected: all 5 tests PASS.

- [ ] **Step 5: Commit**

```powershell
git add src/ac_esp/math3d.py tests/test_math3d.py
git commit -m "Add Vec3/Mat4 and world_to_screen projection"
```

---

## Task 3: Offsets module (TDD on structure, not values)

**Files:**
- Create: `tests/test_offsets.py`
- Create: `src/ac_esp/offsets.py`

- [ ] **Step 1: Write failing test for offset module shape**

```python
# tests/test_offsets.py
from ac_esp import offsets


def test_module_name_is_ac_client_exe():
    assert offsets.MODULE_NAME == "ac_client.exe"


def test_all_required_offsets_present():
    # Module-relative pointers/values
    for name in ("LOCAL_PLAYER", "ENTITY_LIST", "NUM_PLAYERS", "VIEW_MATRIX"):
        assert hasattr(offsets, name), f"missing offset {name}"
        assert isinstance(getattr(offsets, name), int)

    # Per-entity (fpsent) field offsets
    for name in (
        "FPSENT_POS",
        "FPSENT_HEALTH",
        "FPSENT_TEAM",
        "FPSENT_STATE",
        "FPSENT_NAME",
    ):
        assert hasattr(offsets, name), f"missing fpsent offset {name}"
        assert isinstance(getattr(offsets, name), int)


def test_state_alive_constant_is_zero():
    # AC fpsent::state: CS_ALIVE=0, CS_DEAD=1, CS_SPAWNING=2, ...
    assert offsets.CS_ALIVE == 0


def test_health_offset_within_struct_bounds():
    # fpsent is approximately 0x21C bytes in AC 1.3.0.2; sanity check that
    # health and position offsets land within the struct, not in la-la land.
    assert 0 <= offsets.FPSENT_HEALTH < 0x400
    assert 0 <= offsets.FPSENT_POS < 0x400
```

- [ ] **Step 2: Run to verify failure**

```powershell
pytest tests/test_offsets.py -v
```

Expected: ImportError on `ac_esp.offsets`.

- [ ] **Step 3: Implement `offsets.py`**

```python
# src/ac_esp/offsets.py
"""AssaultCube 1.3.0.2 offset constants.

Module-relative offsets (relative to ac_client.exe base) and within-struct
field offsets for `fpsent` (the player struct, defined in
AC source: src/fpsgame/fpsent.h and src/fpsgame/game.h).

Source values are taken from public 1.3.0.2 references; the runtime
sanity checks in game_state.py will surface any mismatch against the
specific build you have.

Cross-references:
- LOCAL_PLAYER     -> AC src/fpsgame/game.h:  extern fpsent *player1;
- ENTITY_LIST      -> AC src/fpsgame/game.h:  extern vector<fpsent *> players;
- NUM_PLAYERS      -> derived from players.length()
- VIEW_MATRIX      -> AC src/engine/rendergl.cpp: glmatrixf mvpmatrix;
- FPSENT_POS       -> AC src/fpsgame/fpsent.h:  vec head;  (head position)
- FPSENT_HEALTH    -> AC src/fpsgame/fpsent.h:  int health;
- FPSENT_TEAM      -> AC src/fpsgame/fpsent.h:  int team;
- FPSENT_STATE     -> AC src/fpsgame/fpsent.h:  int state;
- FPSENT_NAME      -> AC src/fpsgame/fpsent.h:  char name[MAXNAMELEN+1];
"""

MODULE_NAME = "ac_client.exe"

# Module-relative offsets (ac_client.exe + X)
LOCAL_PLAYER = 0x0017E0A8
ENTITY_LIST  = 0x0018AC04
NUM_PLAYERS  = 0x0018AC0C
VIEW_MATRIX  = 0x0017DFD0

# Within-fpsent offsets
FPSENT_POS    = 0x0004     # vec head (x,y,z float)
FPSENT_HEALTH = 0x0110
FPSENT_TEAM   = 0x0118
FPSENT_STATE  = 0x011C
FPSENT_NAME   = 0x0205

# fpsent::state values
CS_ALIVE    = 0
CS_DEAD     = 1
CS_SPAWNING = 2
CS_LAGGED   = 3
CS_EDITING  = 4
CS_SPECTATE = 5

# Sanity bounds — used by game_state.py to detect "wrong binary build"
HEALTH_MAX = 200
NUM_PLAYERS_MAX = 32
```

- [ ] **Step 4: Run tests to verify pass**

```powershell
pytest tests/test_offsets.py -v
```

Expected: all 4 tests PASS.

- [ ] **Step 5: Commit**

```powershell
git add src/ac_esp/offsets.py tests/test_offsets.py
git commit -m "Add AC 1.3.0.2 offset constants with sanity-bound metadata"
```

---

## Task 4: Process wrapper (no TDD — IO layer)

**Files:**
- Create: `src/ac_esp/process.py`

This module wraps `pymem` for opening the AC process and reading typed values. No automated tests — the unit under test requires AC running. Manual smoke test at the end of the task.

- [ ] **Step 1: Implement `process.py`**

```python
# src/ac_esp/process.py
"""Open and read from the AssaultCube process via pymem.

This module is the only place that talks to the OS process handle.
Everything above it operates on cached snapshots.
"""

from __future__ import annotations
import struct
from typing import Optional

import pymem
from pymem.exception import ProcessNotFound, MemoryReadError

from . import offsets


class AcProcess:
    def __init__(self) -> None:
        self.pm: pymem.Pymem = pymem.Pymem(offsets.MODULE_NAME)
        module = pymem.process.module_from_name(
            self.pm.process_handle, offsets.MODULE_NAME
        )
        if module is None:
            raise RuntimeError(
                f"Could not locate module {offsets.MODULE_NAME} in process"
            )
        self.base: int = module.lpBaseOfDll

    @classmethod
    def attach(cls) -> "AcProcess":
        try:
            return cls()
        except ProcessNotFound as e:
            raise RuntimeError(
                "AssaultCube is not running. Launch ac_client.exe first."
            ) from e

    def read_bytes(self, addr: int, n: int) -> bytes:
        return self.pm.read_bytes(addr, n)

    def read_u32(self, addr: int) -> int:
        return self.pm.read_uint(addr)

    def read_i32(self, addr: int) -> int:
        return self.pm.read_int(addr)

    def read_float(self, addr: int) -> float:
        return self.pm.read_float(addr)

    def read_ptr(self, addr: int) -> int:
        # AC 1.3.0.2 is 32-bit
        return self.pm.read_uint(addr)

    def read_vec3(self, addr: int) -> tuple:
        data = self.read_bytes(addr, 12)
        return struct.unpack("<fff", data)

    def read_mat4(self, addr: int) -> tuple:
        data = self.read_bytes(addr, 64)
        return struct.unpack("<16f", data)

    def read_cstring(self, addr: int, max_len: int = 16) -> str:
        try:
            data = self.read_bytes(addr, max_len)
        except MemoryReadError:
            return ""
        nul = data.find(b"\x00")
        if nul >= 0:
            data = data[:nul]
        try:
            return data.decode("ascii", errors="replace")
        except Exception:
            return ""
```

- [ ] **Step 2: Manual smoke test**

With AC running, from an Administrator PowerShell in the project venv:

```powershell
python -c "from ac_esp.process import AcProcess; p = AcProcess.attach(); print(hex(p.base))"
```

Expected: prints a hex base address like `0x400000`. If `ProcessNotFound` — AC isn't running. If `OSError(5)` — re-run terminal as Administrator.

- [ ] **Step 3: Commit**

```powershell
git add src/ac_esp/process.py
git commit -m "Add AcProcess: pymem wrapper with typed reads"
```

---

## Task 5: Game-state snapshot

**Files:**
- Create: `src/ac_esp/game_state.py`

This produces a per-tick snapshot the renderer can consume. No automated tests (requires live process); covered by the manual integration test at the end.

- [ ] **Step 1: Implement `game_state.py`**

```python
# src/ac_esp/game_state.py
"""Per-tick game-state snapshot read from the AC process."""

from __future__ import annotations
from dataclasses import dataclass
from typing import List, Optional

from . import offsets
from .math3d import Mat4, Vec3
from .process import AcProcess


class OffsetSanityError(RuntimeError):
    """Raised when read values fall outside plausible bounds — usually
    means the offsets in offsets.py don't match this binary build."""


@dataclass
class Player:
    addr: int
    name: str
    pos: Vec3
    health: int
    team: int
    state: int

    @property
    def alive(self) -> bool:
        return self.state == offsets.CS_ALIVE


@dataclass
class Snapshot:
    local: Optional[Player]
    enemies: List[Player]
    view_matrix: Mat4


def _read_player(p: AcProcess, addr: int) -> Player:
    name = p.read_cstring(addr + offsets.FPSENT_NAME, 16)
    px, py, pz = p.read_vec3(addr + offsets.FPSENT_POS)
    health = p.read_i32(addr + offsets.FPSENT_HEALTH)
    team = p.read_i32(addr + offsets.FPSENT_TEAM)
    state = p.read_i32(addr + offsets.FPSENT_STATE)
    return Player(
        addr=addr,
        name=name,
        pos=Vec3(px, py, pz),
        health=health,
        team=team,
        state=state,
    )


def read_snapshot(p: AcProcess) -> Snapshot:
    local_ptr = p.read_ptr(p.base + offsets.LOCAL_PLAYER)
    local = _read_player(p, local_ptr) if local_ptr else None

    if local is not None:
        if not (0 <= local.health <= offsets.HEALTH_MAX):
            raise OffsetSanityError(
                f"Local player health={local.health} outside [0..{offsets.HEALTH_MAX}]. "
                "Offsets likely don't match this binary build."
            )

    num_players = p.read_i32(p.base + offsets.NUM_PLAYERS)
    if not (0 <= num_players <= offsets.NUM_PLAYERS_MAX):
        raise OffsetSanityError(
            f"num_players={num_players} outside [0..{offsets.NUM_PLAYERS_MAX}]. "
            "Check NUM_PLAYERS / ENTITY_LIST offsets."
        )

    entlist_ptr = p.read_ptr(p.base + offsets.ENTITY_LIST)
    enemies: list[Player] = []
    for i in range(num_players):
        ent_ptr = p.read_ptr(entlist_ptr + i * 4)
        if ent_ptr == 0:
            continue
        if local is not None and ent_ptr == local.addr:
            continue
        try:
            ent = _read_player(p, ent_ptr)
        except Exception:
            continue
        enemies.append(ent)

    mat = p.read_mat4(p.base + offsets.VIEW_MATRIX)
    return Snapshot(local=local, enemies=enemies, view_matrix=Mat4(mat))
```

- [ ] **Step 2: Manual smoke test**

```powershell
python -c "from ac_esp.process import AcProcess; from ac_esp.game_state import read_snapshot; s = read_snapshot(AcProcess.attach()); print('local:', s.local); print('enemies:', len(s.enemies))"
```

Expected (with AC running in a match): prints local player health/pos/name and a count of enemies. If `OffsetSanityError` — your build differs; offsets need rederiving.

- [ ] **Step 3: Commit**

```powershell
git add src/ac_esp/game_state.py
git commit -m "Add per-tick game-state snapshot with sanity bounds"
```

---

## Task 6: Transparent overlay window

**Files:**
- Create: `src/ac_esp/overlay.py`

- [ ] **Step 1: Implement `overlay.py`**

```python
# src/ac_esp/overlay.py
"""Transparent topmost Win32 layered overlay with simple GDI primitives."""

from __future__ import annotations
import win32api
import win32con
import win32gui

CHROMA = win32api.RGB(255, 0, 255)  # magenta = transparent
AC_WINDOW_TITLE_PREFIX = "AssaultCube"


def find_ac_window() -> int:
    hwnd = win32gui.FindWindow(None, "AssaultCube")
    if hwnd:
        return hwnd
    # fall back to partial title match
    result = []

    def cb(h, _):
        title = win32gui.GetWindowText(h)
        if title.startswith(AC_WINDOW_TITLE_PREFIX):
            result.append(h)
        return True

    win32gui.EnumWindows(cb, None)
    return result[0] if result else 0


class Overlay:
    def __init__(self) -> None:
        self.class_name = "ac_esp_overlay"
        hinst = win32api.GetModuleHandle(None)
        wc = win32gui.WNDCLASS()
        wc.lpszClassName = self.class_name
        wc.hInstance = hinst
        wc.lpfnWndProc = self._wndproc
        wc.hbrBackground = win32gui.GetStockObject(win32con.BLACK_BRUSH)
        try:
            win32gui.RegisterClass(wc)
        except Exception:
            pass  # already registered in this process
        style_ex = (
            win32con.WS_EX_LAYERED
            | win32con.WS_EX_TRANSPARENT
            | win32con.WS_EX_TOPMOST
            | win32con.WS_EX_TOOLWINDOW
        )
        self.hwnd = win32gui.CreateWindowEx(
            style_ex,
            self.class_name,
            "ac_esp overlay",
            win32con.WS_POPUP,
            0, 0, 800, 600,
            0, 0, hinst, None,
        )
        win32gui.SetLayeredWindowAttributes(
            self.hwnd, CHROMA, 0, win32con.LWA_COLORKEY
        )
        win32gui.ShowWindow(self.hwnd, win32con.SW_SHOW)

    def _wndproc(self, hwnd, msg, wparam, lparam):
        return win32gui.DefWindowProc(hwnd, msg, wparam, lparam)

    def align_to(self, ac_hwnd: int) -> tuple:
        """Move overlay over the AC client area. Returns (width, height)."""
        rect = win32gui.GetClientRect(ac_hwnd)
        x, y = win32gui.ClientToScreen(ac_hwnd, (0, 0))
        w, h = rect[2] - rect[0], rect[3] - rect[1]
        win32gui.SetWindowPos(
            self.hwnd,
            win32con.HWND_TOPMOST,
            x, y, w, h,
            win32con.SWP_NOACTIVATE,
        )
        return (w, h)

    def pump(self) -> None:
        """Drain pending messages so the window stays responsive."""
        while True:
            res = win32gui.PeekMessage(self.hwnd, 0, 0, win32con.PM_REMOVE)
            if res[0] == 0:
                break
            msg = res[1]
            win32gui.TranslateMessage(msg)
            win32gui.DispatchMessage(msg)

    def begin_frame(self):
        hdc = win32gui.GetDC(self.hwnd)
        # Fill with chroma so previous frame's boxes are erased.
        rect = win32gui.GetClientRect(self.hwnd)
        brush = win32gui.CreateSolidBrush(CHROMA)
        win32gui.FillRect(hdc, rect, brush)
        win32gui.DeleteObject(brush)
        return hdc

    def draw_rect(self, hdc, x1, y1, x2, y2, rgb, width=2):
        pen = win32gui.CreatePen(win32con.PS_SOLID, width, rgb)
        old_pen = win32gui.SelectObject(hdc, pen)
        old_brush = win32gui.SelectObject(hdc, win32gui.GetStockObject(win32con.NULL_BRUSH))
        win32gui.Rectangle(hdc, int(x1), int(y1), int(x2), int(y2))
        win32gui.SelectObject(hdc, old_pen)
        win32gui.SelectObject(hdc, old_brush)
        win32gui.DeleteObject(pen)

    def end_frame(self, hdc):
        win32gui.ReleaseDC(self.hwnd, hdc)

    def close(self) -> None:
        try:
            win32gui.DestroyWindow(self.hwnd)
        except Exception:
            pass
```

- [ ] **Step 2: Manual smoke test**

```powershell
python -c "from ac_esp.overlay import Overlay, find_ac_window; o = Overlay(); print('ac hwnd:', find_ac_window()); o.align_to(find_ac_window()); import time; time.sleep(3); o.close()"
```

Expected: a transparent topmost window aligns over the AC window for 3 seconds, then closes. You won't see anything visible — that's correct (no boxes drawn yet).

- [ ] **Step 3: Commit**

```powershell
git add src/ac_esp/overlay.py
git commit -m "Add transparent Win32 layered overlay with GDI box primitive"
```

---

## Task 7: Main loop + entrypoint

**Files:**
- Create: `src/ac_esp/main_loop.py`
- Create: `src/ac_esp/__main__.py`

- [ ] **Step 1: Implement `main_loop.py`**

```python
# src/ac_esp/main_loop.py
"""60Hz loop: read snapshot, project, draw."""

from __future__ import annotations
import time
import win32api
import win32gui

from .game_state import read_snapshot, OffsetSanityError, Snapshot
from .math3d import world_to_screen, Vec3
from .overlay import Overlay, find_ac_window
from .process import AcProcess


TARGET_HZ = 60
PLAYER_HEAD_TO_FEET = 19.5  # AC fpsent vertical extent in world units


def _team_color(local_team: int, enemy_team: int) -> int:
    if enemy_team == local_team:
        return win32api.RGB(0, 200, 0)
    return win32api.RGB(255, 60, 60)


def _draw_player(overlay: Overlay, hdc, snap: Snapshot, enemy, width: int, height: int) -> None:
    if not enemy.alive:
        return
    head = enemy.pos
    feet = Vec3(head.x, head.y, head.z - PLAYER_HEAD_TO_FEET)
    s_head = world_to_screen(snap.view_matrix, head, width, height)
    s_feet = world_to_screen(snap.view_matrix, feet, width, height)
    if s_head is None or s_feet is None:
        return
    hx, hy = s_head
    fx, fy = s_feet
    box_h = abs(fy - hy)
    if box_h < 4:
        return
    box_w = box_h * 0.4
    x1 = hx - box_w / 2
    x2 = hx + box_w / 2
    y1 = hy
    y2 = fy
    color = _team_color(
        snap.local.team if snap.local else -1,
        enemy.team,
    )
    overlay.draw_rect(hdc, x1, y1, x2, y2, color, width=2)


def run() -> None:
    proc = AcProcess.attach()
    overlay = Overlay()
    frame_budget = 1.0 / TARGET_HZ
    try:
        while True:
            frame_start = time.perf_counter()
            ac_hwnd = find_ac_window()
            if ac_hwnd == 0:
                # AC window gone — exit cleanly.
                print("AssaultCube window closed; exiting.")
                return
            w, h = overlay.align_to(ac_hwnd)
            overlay.pump()
            try:
                snap = read_snapshot(proc)
            except OffsetSanityError as e:
                print(f"[sanity] {e}")
                return
            except Exception as e:
                # Transient read failure; skip this frame.
                print(f"[read-skip] {e}")
                time.sleep(frame_budget)
                continue
            hdc = overlay.begin_frame()
            try:
                for enemy in snap.enemies:
                    _draw_player(overlay, hdc, snap, enemy, w, h)
            finally:
                overlay.end_frame(hdc)
            elapsed = time.perf_counter() - frame_start
            sleep = frame_budget - elapsed
            if sleep > 0:
                time.sleep(sleep)
    finally:
        overlay.close()
```

- [ ] **Step 2: Implement `__main__.py`**

```python
# src/ac_esp/__main__.py
"""Entrypoint: python -m ac_esp"""

import sys

from .main_loop import run


def main() -> int:
    try:
        run()
        return 0
    except RuntimeError as e:
        print(f"error: {e}", file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        print("\nstopped.")
        return 0


if __name__ == "__main__":
    raise SystemExit(main())
```

- [ ] **Step 3: Run the whole thing**

With AC running in a match (a local server with bots is easiest):

```powershell
python -m ac_esp
```

Expected: a transparent overlay over the AC window with colored boxes tracking enemies. Ctrl+C in the terminal stops it.

- [ ] **Step 4: Commit**

```powershell
git add src/ac_esp/main_loop.py src/ac_esp/__main__.py
git commit -m "Wire up 60Hz read/draw loop and entrypoint"
```

---

## Task 8: README troubleshooting + run notes

**Files:**
- Modify: `README.md`

- [ ] **Step 1: Append troubleshooting section to README**

Append to `README.md`:

```markdown
## Troubleshooting

### `AssaultCube is not running`
Launch `ac_client.exe`. Confirm in Task Manager that the process is named exactly `ac_client.exe`.

### `OSError(5, 'Access is denied')`
Re-run your terminal as **Administrator**. Opening a process handle on another process requires elevation on most Windows setups.

### `OffsetSanityError: ... outside [0..200]` (or similar)
The hard-coded offsets in `src/ac_esp/offsets.py` don't match your specific AC binary. Either:
1. Use a Cheat Engine session to find the correct offsets and update `offsets.py`.
2. Use [Cheat Engine MCP Bridge](https://github.com/miscusi-peek/cheatengine-mcp-bridge) to have an LLM rederive them dynamically.
3. (Future) Use the planned `game-offset-mcp` to derive offsets statically from the binary.

### Overlay is empty / no boxes
- Run inside an actual match with other players or bots (single-player editor mode has no entities).
- Confirm the AC window title starts with "AssaultCube".
- Confirm AC is not running in fullscreen-exclusive mode. Use windowed or borderless.

### Flicker
GDI double-buffering is minimal in v1. If it's bad enough to bother you, v1.5 will swap GDI for Direct2D.

## Ethics

External, single-player / local-server use against open-source AssaultCube — for learning how external cheats work. Do not use this on AC public servers or to harass other players. Do not adapt this to other games with anti-cheat or for competitive advantage. The point is to understand the pipeline, not to ruin matches.
```

- [ ] **Step 2: Commit**

```powershell
git add README.md
git commit -m "Add troubleshooting + ethics notes"
```

---

## Self-Review

Run after writing the plan.

**Spec coverage check:**
- ✅ Purpose & non-goals → Task scope
- ✅ Architecture diagram → Task 1 + per-module tasks
- ✅ Process flow (steps 1-6 in spec) → Tasks 4, 5, 6, 7
- ✅ Offsets section → Task 3
- ✅ Overlay implementation → Task 6
- ✅ World-to-screen math → Task 2
- ✅ Stack (pymem, pywin32, pytest, uv) → Task 1
- ✅ Testing strategy (math unit, offset sanity, manual integration) → Tasks 2, 3, 7
- ✅ Error handling (process-not-found, sanity-fail, transient read-fail, overlay-fail) → Tasks 4, 5, 7
- ✅ Risks (offset mismatch, flicker, admin requirement) → README in Task 8

**Placeholder scan:** no TBD/TODO/"similar to". Every code step has complete code.

**Type consistency:**
- `Vec3`, `Mat4`, `world_to_screen` signatures match across tasks 2, 5, 7
- `Player`, `Snapshot`, `OffsetSanityError` names match across tasks 5, 7
- `Overlay.begin_frame`, `draw_rect`, `end_frame`, `align_to`, `pump`, `close` match across tasks 6, 7
- `AcProcess.attach`, `read_ptr`, `read_i32`, `read_float`, `read_vec3`, `read_mat4`, `read_cstring` match across tasks 4, 5

No issues found.

---

## Execution Handoff

Plan complete. Proceeding with **inline execution** since the user has explicitly delegated all work and wants forward motion. Tasks are short and the user can review after each commit.
