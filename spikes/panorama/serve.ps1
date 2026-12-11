# Spike #174: serve a panorama folder on 127.0.0.1 so the viewer's WebGL can read its pictures
# (a file:// page cannot). Static files only, GET only, nothing outside -Root.
# Usage: pwsh -File spikes/panorama/serve.ps1 [-Root I:\.cache\panorama] [-Port 5090]
param([string]$Root = 'I:\.cache\panorama', [int]$Port = 5090)

$rootPath = [System.IO.Path]::GetFullPath($Root)
$types = @{ '.html' = 'text/html; charset=utf-8'; '.png' = 'image/png'; '.jpg' = 'image/jpeg'; '.js' = 'text/javascript' }
$listener = [System.Net.HttpListener]::new()
$listener.Prefixes.Add("http://127.0.0.1:$Port/")
$listener.Start()
Write-Host "serving $rootPath on http://127.0.0.1:$Port/"
try {
    while ($listener.IsListening) {
        $context = $listener.GetContext()
        $relative = [Uri]::UnescapeDataString($context.Request.Url.AbsolutePath.TrimStart('/'))
        if ($relative -eq '') { $relative = 'view.html' }
        $path = [System.IO.Path]::GetFullPath((Join-Path $rootPath $relative))
        $response = $context.Response
        if ($context.Request.HttpMethod -eq 'GET' -and $path.StartsWith($rootPath) -and (Test-Path -LiteralPath $path -PathType Leaf)) {
            $bytes = [System.IO.File]::ReadAllBytes($path)
            $type = $types[[System.IO.Path]::GetExtension($path).ToLowerInvariant()]
            $response.ContentType = if ($type) { $type } else { 'application/octet-stream' }
            $response.Headers.Add('Cache-Control', 'no-store')
            $response.OutputStream.Write($bytes, 0, $bytes.Length)
        } else {
            $response.StatusCode = 404
        }
        $response.Close()
    }
} finally {
    $listener.Stop()
}
