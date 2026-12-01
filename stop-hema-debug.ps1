$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $rootMarker = $PSScriptRoot.Replace('\','/') + '/'
    $cacheParent = (Join-Path $env:LOCALAPPDATA 'miniapp-pc-helper').Replace('\','/') + '/runtime-'
    $isPortableCache = $rootMarker.StartsWith($cacheParent, [StringComparison]::OrdinalIgnoreCase)
    function Test-OwnedHelperCommand([string]$cmd, [string]$scriptRegex) {
        if (-not $cmd -or $cmd -notmatch $scriptRegex) { return $false }
        if ($cmd.IndexOf($rootMarker, [StringComparison]::OrdinalIgnoreCase) -ge 0) { return $true }
        if ($isPortableCache -and $cmd.IndexOf($cacheParent, [StringComparison]::OrdinalIgnoreCase) -ge 0) { return $true }
        return $false
    }

    $watchState = Join-Path $PSScriptRoot 'hema-watch-status.json'
    if (Test-Path -LiteralPath $watchState) {
        $watchPid = (Get-Content -LiteralPath $watchState -Raw | ConvertFrom-Json).pid
        $watchProcess = Get-CimInstance Win32_Process -Filter ('ProcessId = ' + $watchPid) -ErrorAction SilentlyContinue
        $watchCommand = ([uri]::UnescapeDataString([string]$watchProcess.CommandLine)).Replace('\','/')
        if ($watchProcess.Name -eq 'node.exe' -and (Test-OwnedHelperCommand $watchCommand 'hema-watch\.mjs')) { Stop-Process -Id $watchPid -ErrorAction SilentlyContinue }
    }
    if ($isPortableCache) {
        Get-CimInstance Win32_Process -Filter "Name='node.exe'" -ErrorAction SilentlyContinue | ForEach-Object {
            $cmd = ([uri]::UnescapeDataString([string]$_.CommandLine)).Replace('\','/')
            if (Test-OwnedHelperCommand $cmd 'hema-watch\.mjs') { Stop-Process -Id $_.ProcessId -ErrorAction SilentlyContinue }
        }
    }
    $listener = Get-NetTCPConnection -LocalAddress 127.0.0.1 -LocalPort 62000 -State Listen -ErrorAction SilentlyContinue
    if (-not $listener) { Write-Output 'Hema debugger is not running'; return }
    $debugProcess = Get-CimInstance Win32_Process -Filter ('ProcessId = ' + $listener.OwningProcess)
    $debugCommand = ([uri]::UnescapeDataString([string]$debugProcess.CommandLine)).Replace('\','/')
    if ($debugProcess.Name -ne 'node.exe' -or -not (Test-OwnedHelperCommand $debugCommand '(src[/\\]index\.ts|dist[/\\]index\.js)')) {
        throw 'Port owner does not match the expected debugger; no process was stopped'
    }
    $bundledNode = Join-Path $PSScriptRoot 'runtime\node.exe'
    $nodePath = if (Test-Path -LiteralPath $bundledNode) { $bundledNode } else { (Get-Command node.exe).Source }
    try { & $nodePath (Join-Path $PSScriptRoot 'hema-session.mjs') restore 2>$null | Out-Null } catch {}
    Stop-Process -Id $debugProcess.ProcessId
    Write-Output 'Session check restored and local debugger stopped. Close and reopen the mini-program for a completely fresh session.'
} finally { Pop-Location }
