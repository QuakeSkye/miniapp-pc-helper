param(
    [string]$Version = 'v1.0.0',
    [string]$OutDir = '',
    [switch]$ReuseLocalFrida
)
$ErrorActionPreference = 'Stop'

$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $repoRoot 'release' }

$nodeExe = (Get-Command node.exe -ErrorAction Stop).Source
$npmCmd = (Get-Command npm.cmd -ErrorAction Stop).Source
$nodeInfo = (& $nodeExe -p 'JSON.stringify({version:process.version,major:Number(process.versions.node.split(String.fromCharCode(46))[0]),arch:process.arch})') | ConvertFrom-Json
if ($nodeInfo.major -lt 22 -or $nodeInfo.arch -ne 'x64') {
    throw "Release builds require Node.js 22+ Windows x64 (found $($nodeInfo.version) $($nodeInfo.arch))."
}

$safeVersion = ($Version -replace '[^0-9A-Za-z._-]', '')
if (-not $safeVersion) { throw 'Invalid version string.' }
$bundleName = "miniapp-pc-helper-$safeVersion-win-x64"
$stageParent = Join-Path $OutDir 'stage'
$stageDir = Join-Path $stageParent $bundleName
$zipPath = Join-Path $OutDir ($bundleName + '.zip')
$shaPath = Join-Path $OutDir 'SHA256SUMS.txt'

Push-Location $repoRoot
try {
    Write-Host "[release] Building TypeScript -> dist/"
    if (Test-Path -LiteralPath (Join-Path $repoRoot 'dist')) {
        Remove-Item -LiteralPath (Join-Path $repoRoot 'dist') -Recurse -Force
    }
    & $npmCmd run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build failed.' }

    if (Test-Path -LiteralPath $stageParent) { Remove-Item -LiteralPath $stageParent -Recurse -Force }
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

    Write-Host "[release] Staging portable files -> $stageDir"
    $rootFiles = @(
        'LICENSE',
        'README.md',
        'README.zh.md',
        'UPSTREAM.md',
        'AGENTS.md',
        'package.json',
        'package-lock.json',
        'tsconfig.json',
        'tsconfig.build.json',
        'hema-targets.json',
        'hema-targets.mjs',
        'hema-watch.mjs',
        'hema-session.mjs',
        'open-hema-panel.cmd',
        'hema-panel.ps1',
        'start-hema.cmd',
        'start-hema.ps1',
        'stop-hema.cmd',
        'stop-hema-debug.ps1',
        'get-hema-status.ps1',
        'install.cmd',
        'setup.ps1'
    )
    foreach ($file in $rootFiles) {
        Copy-Item -LiteralPath (Join-Path $repoRoot $file) -Destination (Join-Path $stageDir $file)
    }

    foreach ($dir in @('dist', 'src', 'docs', 'tests')) {
        Copy-Item -LiteralPath (Join-Path $repoRoot $dir) -Destination (Join-Path $stageDir $dir) -Recurse
    }

    # Include Frida hook, autodetect, and verified win32 configs only.
    New-Item -ItemType Directory -Path (Join-Path $stageDir 'frida\config\win32') -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot 'frida\hook.js') -Destination (Join-Path $stageDir 'frida\hook.js')
    Copy-Item -LiteralPath (Join-Path $repoRoot 'frida\autodetect') -Destination (Join-Path $stageDir 'frida\autodetect') -Recurse
    foreach ($ver in @('26073', '26308')) {
        Copy-Item -LiteralPath (Join-Path $repoRoot "frida\config\win32\addresses.$ver.json") -Destination (Join-Path $stageDir "frida\config\win32\addresses.$ver.json")
    }

    # Bundle the exact matching portable Node.js x64 runtime.
    $runtimeDir = Join-Path $stageDir 'runtime'
    New-Item -ItemType Directory -Path $runtimeDir -Force | Out-Null
    Copy-Item -LiteralPath $nodeExe -Destination (Join-Path $runtimeDir 'node.exe')
    $nodeLicense = Join-Path (Split-Path -Parent $nodeExe) 'LICENSE'
    if (Test-Path -LiteralPath $nodeLicense) {
        Copy-Item -LiteralPath $nodeLicense -Destination (Join-Path $runtimeDir 'NODEJS-LICENSE.txt')
    }

    Write-Host "[release] Installing production dependencies into staged bundle"
    Push-Location $stageDir
    try {
        & $npmCmd ci --omit=dev --ignore-scripts --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw 'Staged npm ci --omit=dev failed.' }

        $stagedNode = Join-Path $runtimeDir 'node.exe'
        $localBinding = Join-Path $repoRoot 'node_modules\frida\build\frida_binding.node'
        $stagedBindingDir = Join-Path $stageDir 'node_modules\frida\build'
        if ($ReuseLocalFrida -and (Test-Path -LiteralPath $localBinding)) {
            Write-Host "[release] Reusing verified local frida_binding.node"
            New-Item -ItemType Directory -Path $stagedBindingDir -Force | Out-Null
            Copy-Item -LiteralPath $localBinding -Destination (Join-Path $stagedBindingDir 'frida_binding.node')
        } else {
            Write-Host "[release] Downloading official Frida native binding via bundled Node $($nodeInfo.version)"
            $oldPath = $env:PATH
            $env:PATH = (Join-Path $stageDir 'node_modules\.bin') + [IO.Path]::PathSeparator + $runtimeDir + [IO.Path]::PathSeparator + $oldPath
            Push-Location (Join-Path $stageDir 'node_modules\frida')
            try {
                & $stagedNode 'scripts\install.js'
                if ($LASTEXITCODE -ne 0) { throw 'Frida native binding installation failed.' }
            } finally {
                Pop-Location
                $env:PATH = $oldPath
            }
        }

        if (-not (Test-Path -LiteralPath (Join-Path $stagedBindingDir 'frida_binding.node'))) {
            throw 'Missing frida_binding.node in staged bundle.'
        }

        Write-Host "[release] Running isolated smoke tests with bundled runtime\node.exe"
        & $stagedNode --input-type=module -e "import * as f from 'frida'; await f.getLocalDevice(); console.log('Frida OK');"
        if ($LASTEXITCODE -ne 0) { throw 'Bundled Frida smoke test failed.' }

        & $stagedNode (Join-Path $stageDir 'dist\index.js') --help | Out-Null
        if ($LASTEXITCODE -ne 0) { throw 'Bundled dist/index.js --help failed.' }

        & $stagedNode --check 'hema-watch.mjs'
        if ($LASTEXITCODE -ne 0) { throw 'hema-watch.mjs syntax check failed.' }
        & $stagedNode --check 'hema-session.mjs'
        if ($LASTEXITCODE -ne 0) { throw 'hema-session.mjs syntax check failed.' }
        & $stagedNode --check 'hema-targets.mjs'
        if ($LASTEXITCODE -ne 0) { throw 'hema-targets.mjs syntax check failed.' }
        & $stagedNode --test 'tests\native-scope.test.cjs'
        if ($LASTEXITCODE -ne 0) { throw 'Staged unit tests failed.' }
    } finally { Pop-Location }

    # Ensure zero runtime/personal artifacts exist inside the staged tree.
    foreach ($forbidden in @('logs', 'hema-watch-status.json', '.git')) {
        if (Test-Path -LiteralPath (Join-Path $stageDir $forbidden)) {
            throw "Unexpected artifact present in release bundle: $forbidden"
        }
    }

    Write-Host "[release] Compressing -> $zipPath"
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $stageDir,
        $zipPath,
        [System.IO.Compression.CompressionLevel]::Optimal,
        $true
    )

    $hash = (Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash.ToLowerInvariant()
    $zipFileName = Split-Path -Leaf $zipPath
    "$hash  $zipFileName" | Set-Content -LiteralPath $shaPath -Encoding Ascii

    $sizeMb = [Math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 2)
    Write-Host "[release] Done: $zipFileName ($sizeMb MB) SHA256=$hash"
} finally {
    Pop-Location
}
