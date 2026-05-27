# Looking Inside a Running Game — Presentation

A single-file interactive web presentation for the AP Computer Science Principles end-of-year project.

## Run it (two ways)

### Option A — easiest (no server)

Double-click `index.html`. Opens in your default browser using `file://`. Everything works.

### Option B — localhost (sharable)

From this folder, open PowerShell and run:

```powershell
powershell -ExecutionPolicy Bypass -File .\serve.ps1
```

Browser opens automatically to `http://localhost:8080`. Anyone on your local network can hit your IP at port 8080 to view it too.

## Navigate

| Key | Action |
|---|---|
| `→` `Space` `PageDown` | Next slide |
| `←` `PageUp` | Previous slide |
| `1` – `8` | Jump to slide |
| `Home` / `End` | First / last slide |
| `Esc` | Overview grid (click a slide to jump) |
| Click left/right edge of screen | Back / forward |

## Interactive bits

- **Slide 5** — drag the slider to see how `address = base + offset` works. Base moves, offset stays the same.
- **Slide 6** — live SVG: enemy orbits the camera in 3D; the 2D screen-box on the right tracks where it would be drawn.
- **Slide 7** — click "row-major" vs "column-major" to see the actual bug. Same 16 numbers, two ways to read them, totally different screen result.

## Files

```
index.html   — the whole presentation, single file, no dependencies
serve.ps1    — tiny PowerShell HTTP server (Option B above)
README.md    — this file
```

## Add your screenshots

The two image placeholders are:

1. **Slide 1 title** — currently a clean background. Optional: add your ESP-running-on-AC screenshot as a hero image. Edit `#s1` in the CSS to add a `background-image`.
2. **Slide 8 demo frame** — replace the `<div class="placeholder">` inside `#s8 .demo-frame` with `<img src="./your-screenshot.png" style="width:100%;height:100%;object-fit:cover">`. Drop the image file in this folder first.
