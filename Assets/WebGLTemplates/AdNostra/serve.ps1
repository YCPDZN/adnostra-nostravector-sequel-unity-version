# AD-NOSTRA local launcher: serves this folder at http://localhost and opens the game in your browser.
# Browsers won't run a web game opened straight from disk (index.html), so this stands in for a web server.
# Started by "Play Ad-Nostra.bat". Keep its window open while you play; close it to stop.

$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath($PSScriptRoot)
if (-not $root.EndsWith([IO.Path]::DirectorySeparatorChar)) { $root += [IO.Path]::DirectorySeparatorChar }

# the first free port from 8137
$listener = $null; $port = 0
for ($p = 8137; $p -lt 8237; $p++) {
    try {
        $l = New-Object System.Net.HttpListener
        $l.Prefixes.Add("http://localhost:$p/")
        $l.Start()
        $listener = $l; $port = $p; break
    } catch { }
}
if (-not $listener) {
    Write-Host "Couldn't start the local server (no free port between 8137 and 8236)."
    Read-Host "Press Enter to close"
    exit 1
}

$url = "http://localhost:$port/"
Write-Host ""
Write-Host "  AD-NOSTRA is running at $url"
Write-Host "  Keep this window open while you play. Close it to stop."
Write-Host ""
Start-Process $url

$types = @{
    '.html' = 'text/html; charset=utf-8'; '.js' = 'application/javascript'; '.wasm' = 'application/wasm';
    '.data' = 'application/octet-stream'; '.unityweb' = 'application/octet-stream'; '.json' = 'application/json'; '.webmanifest' = 'application/manifest+json';
    '.css' = 'text/css'; '.png' = 'image/png'; '.jpg' = 'image/jpeg'; '.ico' = 'image/x-icon'; '.svg' = 'image/svg+xml';
    '.glb' = 'model/gltf-binary'; '.mp3' = 'audio/mpeg'; '.ogg' = 'audio/ogg'; '.txt' = 'text/plain; charset=utf-8'
}

while ($listener.IsListening) {
    try { $ctx = $listener.GetContext() } catch { break }
    $res = $ctx.Response
    try {
        $rel = [Uri]::UnescapeDataString($ctx.Request.Url.AbsolutePath).TrimStart('/')
        if ($rel -eq '') { $rel = 'index.html' }
        $file = [IO.Path]::GetFullPath([IO.Path]::Combine($root, $rel))
        if (-not $file.StartsWith($root, [StringComparison]::OrdinalIgnoreCase) -or -not [IO.File]::Exists($file)) {
            $res.StatusCode = 404
        } else {
            # Unity's compressed files: name.ext.gz / name.ext.br are served as name.ext with Content-Encoding
            $name = $file; $enc = $null
            if ($name.EndsWith('.gz', [StringComparison]::OrdinalIgnoreCase)) { $enc = 'gzip'; $name = $name.Substring(0, $name.Length - 3) }
            elseif ($name.EndsWith('.br', [StringComparison]::OrdinalIgnoreCase)) { $enc = 'br'; $name = $name.Substring(0, $name.Length - 3) }
            $ext = [IO.Path]::GetExtension($name).ToLowerInvariant()
            $res.ContentType = $(if ($types.ContainsKey($ext)) { $types[$ext] } else { 'application/octet-stream' })
            if ($enc) { $res.AddHeader('Content-Encoding', $enc) }
            $res.AddHeader('Cache-Control', 'no-cache')
            $bytes = [IO.File]::ReadAllBytes($file)
            $res.ContentLength64 = $bytes.Length
            $res.OutputStream.Write($bytes, 0, $bytes.Length)
        }
    } catch {
        try { $res.StatusCode = 500 } catch { }
    } finally {
        try { $res.OutputStream.Close() } catch { }
    }
}
