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

(If you don't have `uv`, `python -m venv .venv; .\.venv\Scripts\Activate.ps1; pip install -e ".[dev]"` works too.)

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
