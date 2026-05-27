# game-offset-mcp — Design Spec

**Date:** 2026-05-27
**Status:** Approved (verbal)
**Author:** Claude (with Preston Lukens)

## Purpose

A Python MCP server an LLM can drive to find, document, and migrate offsets in Windows PE game binaries through **static** analysis. Designed to compose with the existing [Cheat Engine MCP Bridge](https://github.com/miscusi-peek/cheatengine-mcp-bridge), which covers the live-process side.

AssaultCube 1.3.0.2 is the primary test target. AssaultCube's source is open (assaultcube/AC on GitHub), which gives us a ground-truth answer for every offset and lets the test suite enforce correctness rather than just non-crashing.

## Non-goals (v1)

- ELF / Mach-O parsing
- Decompilation (any kind)
- Debugger / live-process integration (handled by Cheat Engine MCP)
- Anti-cheat evasion or kernel-mode anything
- Non-x86/x64 architectures

If any of these become bottlenecks, they get added in v2 with their own spec.

## Stack

- Python 3.11+
- `mcp` (Anthropic MCP SDK)
- `lief` — PE parsing, sections, relocations, imports, exports
- `capstone` — x86/x64 disassembly
- `pytest` — test runner
- `uv` — package manager / virtualenv

Pure pip-installable. No Java, no Ghidra, no IDA.

## Tools (MCP surface)

| Tool | Purpose |
|---|---|
| `open_binary(path)` | Load a PE into a session. Returns base address, architecture, section table, entropy summary, hash. |
| `find_pattern(pattern)` | AOB scan. Accepts IDA-style space-separated hex with `?` or `??` for wildcards (e.g. `"48 8B 05 ? ? ? ? 48 85 C0"`). Returns all hit addresses. Core primitive for offset hunting. |
| `find_string_xrefs(needle)` | Find every code address that references a given string. The fastest way to anchor a function. |
| `disasm(addr, count=40)` | Capstone window around an address. Returns instruction text, bytes, immediates, call targets. |
| `xrefs_to(addr)` | Static call/jump xrefs by scanning relocations + linear sweep for `call`/`jmp` immediates. |
| `xrefs_from(addr)` | Outgoing calls/jumps from a function. |
| `functions_near(addr, window=0x200)` | Heuristic function-start detection. x86 prologues recognized: `55 8B EC` (`push ebp; mov ebp, esp`), `55 8B EC 83 EC ??` (with stack alloc), `83 EC ??` (frameless), `56 8B F1` (thiscall save). x64: `40 53 48 83 EC ??`, `48 89 5C 24 ??`. Returns candidate function starts within `±window` bytes. |
| `imports()` | Import table (DLL → function list). |
| `exports()` | Export table. |
| `dump_rtti()` | MSVC RTTI walker → class names + vtable addresses. Critical for OOP games like AssaultCube. |
| `derive_signature(addr, length, uniqueness=true)` | Given an address, generate a minimal unique AOB pattern, wildcarding volatile bytes (immediates touched by relocations, call targets). The "make this offset survive game updates" tool. |
| `diff_binaries(old_path, new_path, old_addr)` | Given an offset in v1 and the v2 binary, locate the equivalent address in v2 via signature similarity + xref topology. |

## Architecture

```
game-offset-mcp/
  pyproject.toml
  src/game_offset_mcp/
    __init__.py
    server.py        # MCP entrypoint, tool registration
    session.py       # In-memory binary cache (id → loaded PE)
    pe.py            # LIEF wrapper (sections, imports, exports, relocs)
    disasm.py        # Capstone wrapper + helpers (linear sweep, prologue detect)
    sigscan.py       # AOB engine with wildcards
    xrefs.py         # Code xrefs + string xrefs
    rtti.py          # MSVC RTTI walker
    sigderive.py     # AOB synthesizer
    diff.py          # Cross-version offset migration
  tests/
    test_sigscan.py
    test_disasm.py
    test_xrefs.py
    test_rtti.py
    test_sigderive.py
    test_assaultcube.py   # integration tests against real AC binary
  fixtures/assaultcube/
    expected_offsets.yaml
    README.md             # how to obtain ac_client.exe (license-compliant)
  README.md
```

### Module boundaries

- **`pe`** does not import `capstone`. PE parsing is independent of disassembly.
- **`disasm`** does not import `lief`. It takes raw bytes + base address.
- **`sigscan`** is pure-bytes; depends on neither PE structure nor disassembly.
- **`xrefs`** depends on `pe` (to find code sections) and `disasm` (to identify calls/jumps).
- **`rtti`** depends on `pe` (to find `.rdata`) and `disasm` (to validate vtable contents are code).
- **`sigderive`** depends on `pe` (to know reloc locations) and `disasm` (to identify volatile operands).
- **`diff`** depends on `sigderive` + `xrefs`.
- **`server`** is the only module that imports `mcp`. Everything else is a normal Python library that could be used outside the MCP context.

### Session model

The MCP runs as a long-lived stdio process. `open_binary` returns a session ID; subsequent tool calls accept that ID and operate on the cached parsed state. Caching matters because LIEF parsing of a 5MB PE is ~200ms and we don't want to re-parse per tool call.

### Error handling

- Boundary check: validate inputs at the MCP tool layer (address ranges, file existence, AOB syntax). Return structured errors with a `code` field.
- Internal modules trust each other (no defensive re-validation across module boundaries).
- Any LIEF/Capstone exception is caught at the tool layer and converted to a structured MCP error.

## Test bench

**Ground truth.** AssaultCube source on GitHub. For each test offset, we cite the source file and struct definition so future-us knows what the offset means and where to re-derive it from.

**Test binary.** `fixtures/assaultcube/ac_client.exe` is **not** checked in (AC's license + repo cleanliness). The fixtures README documents how to drop it in. The integration test skips with a clear message if the file is missing, so the rest of the suite stays green on a fresh checkout.

**Expected offsets file.** `fixtures/assaultcube/expected_offsets.yaml`:

```yaml
# binary_sha256 is filled at first test run once ac_client.exe is in fixtures/
binary_sha256: null
version: "1.3.0.2"
offsets:
  localplayer:
    address: 0x...
    source: "src/fpsgame/game.h: extern fpsent *player1;"
    type: "fpsent*"
  entlist:
    address: 0x...
    source: "src/engine/world.h: vector<fpsent *> players;"
  # ... numplayers, viewmatrix, health, armor, ammo
```

Tests assert the MCP recovers each offset via the documented method (string xref, RTTI, or signature). A regression breaks the build.

## Composition with Cheat Engine MCP

The two servers are independent. The intended LLM workflow:

1. Use `game-offset-mcp` on the binary on disk → find candidate function via string xref → derive AOB signature.
2. Hand the signature to Cheat Engine MCP → it AOB-scans the running process → confirms the address and reads the expected data type.
3. The AOB is now a portable offset that survives game updates as long as the surrounding code doesn't shift.

This is the standard professional dump workflow, automated end-to-end through an LLM.

## Risks

- **Heuristic function-start detection has false positives/negatives.** Mitigation: tests exercise it on AC where we know the answers; we tune until AC passes; document accuracy limits in README.
- **MSVC RTTI walker is compiler-version-sensitive.** AC is built with an older MSVC; modern games may differ. Document in README; treat AC as the bar.
- **Signature derivation can produce patterns that aren't unique.** `derive_signature` validates uniqueness after generation and lengthens the pattern until unique or returns an error.

## What the user provides

1. AssaultCube binary (`ac_client.exe` 1.3.0.2) dropped in `fixtures/assaultcube/`. README has the link.
2. Eventually: Cheat Engine MCP installed per its README, for end-to-end validation. Optional for v1.
