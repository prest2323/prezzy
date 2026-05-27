# Tiny static-file server for the presentation.
# Run from this folder: powershell -ExecutionPolicy Bypass -File .\serve.ps1
# Then open http://localhost:8080 in your browser.

$port = 8080
$root = $PSScriptRoot

$listener = [System.Net.HttpListener]::new()
$prefix = "http://localhost:$port/"
$listener.Prefixes.Add($prefix)
$listener.Start()

Write-Host ""
Write-Host "  ╭──────────────────────────────────────────────╮" -ForegroundColor DarkYellow
Write-Host "  │  ac-esp presentation                         │" -ForegroundColor DarkYellow
Write-Host "  │                                              │" -ForegroundColor DarkYellow
Write-Host "  │  serving:  $($root.PadRight(34))│" -ForegroundColor DarkYellow
Write-Host "  │  url:      http://localhost:$port" -NoNewline -ForegroundColor DarkYellow
Write-Host (' ' * (38 - "http://localhost:$port".Length)) "│" -ForegroundColor DarkYellow
Write-Host "  │                                              │" -ForegroundColor DarkYellow
Write-Host "  │  Ctrl+C to stop                              │" -ForegroundColor DarkYellow
Write-Host "  ╰──────────────────────────────────────────────╯" -ForegroundColor DarkYellow
Write-Host ""

# Try to open it in the default browser
Start-Process $prefix

$mime = @{
    '.html' = 'text/html; charset=utf-8'
    '.htm'  = 'text/html; charset=utf-8'
    '.css'  = 'text/css; charset=utf-8'
    '.js'   = 'application/javascript; charset=utf-8'
    '.json' = 'application/json; charset=utf-8'
    '.png'  = 'image/png'
    '.jpg'  = 'image/jpeg'
    '.jpeg' = 'image/jpeg'
    '.gif'  = 'image/gif'
    '.svg'  = 'image/svg+xml'
    '.ico'  = 'image/x-icon'
    '.woff' = 'font/woff'
    '.woff2'= 'font/woff2'
    '.ttf'  = 'font/ttf'
    '.txt'  = 'text/plain; charset=utf-8'
    '.md'   = 'text/plain; charset=utf-8'
}

try {
    while ($listener.IsListening) {
        $ctx = $listener.GetContext()
        $req = $ctx.Request
        $res = $ctx.Response

        $path = $req.Url.AbsolutePath
        if ($path -eq '/' -or $path -eq '') { $path = '/index.html' }
        $file = Join-Path $root ($path.TrimStart('/').Replace('/', [IO.Path]::DirectorySeparatorChar))

        if (Test-Path $file -PathType Leaf) {
            $ext = [IO.Path]::GetExtension($file).ToLower()
            $ct = $mime[$ext]; if (-not $ct) { $ct = 'application/octet-stream' }
            $bytes = [IO.File]::ReadAllBytes($file)
            $res.ContentType = $ct
            $res.ContentLength64 = $bytes.Length
            $res.StatusCode = 200
            $res.OutputStream.Write($bytes, 0, $bytes.Length)
            Write-Host "  200  $path" -ForegroundColor DarkGray
        } else {
            $msg = [Text.Encoding]::UTF8.GetBytes("404 — $path")
            $res.StatusCode = 404
            $res.ContentType = 'text/plain; charset=utf-8'
            $res.OutputStream.Write($msg, 0, $msg.Length)
            Write-Host "  404  $path" -ForegroundColor Red
        }
        $res.OutputStream.Close()
    }
} finally {
    $listener.Stop()
    $listener.Close()
    Write-Host "`n  server stopped.`n" -ForegroundColor DarkYellow
}
