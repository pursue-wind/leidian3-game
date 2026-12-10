$ErrorActionPreference = "Stop"
$Root = Split-Path -Parent $PSScriptRoot
$BuildDir = Join-Path $Root "Build"
New-Item -ItemType Directory -Force $BuildDir | Out-Null

Write-Host "=== 1. Config Validation & Export ==="
python (Join-Path $Root "Config\gen.py")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 2. Assembly Layering Check (F0.2) ==="
python (Join-Path $Root "Tools\check_asmdef.py")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 3. Compile & Execute C# Core/Numeric/Effects/Meta Tests ==="
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "csc.exe not found at $csc"
    exit 1
}

$exePath = Join-Path $BuildDir "LeidianCoreTests.exe"
$sources = @(
    Get-ChildItem (Join-Path $Root "Client\Assets\_Game\Scripts\Core") -Filter "*.cs"
    Get-ChildItem (Join-Path $Root "Client\Assets\_Game\Scripts\Config") -Filter "*.cs"
    Get-ChildItem (Join-Path $Root "Client\Assets\_Game\Scripts\Numeric") -Filter "*.cs"
    Get-ChildItem (Join-Path $Root "Client\Assets\_Game\Scripts\Effects") -Filter "*.cs"
    Get-ChildItem (Join-Path $Root "Client\Assets\_Game\Scripts\Meta") -Filter "*.cs"
    Get-Item (Join-Path $Root "Client\Assets\_Game\Tests\EditMode\NumericAndCoreTests.cs")
    Get-Item (Join-Path $Root "Tools\StandaloneTestRunner.cs")
) | ForEach-Object { $_.FullName }

& $csc /nologo /target:exe /define:STANDALONE_TEST_RUNNER /out:$exePath $sources
if ($LASTEXITCODE -ne 0) {
    Write-Error "C# compilation failed!"
    exit $LASTEXITCODE
}
& $exePath
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 4. M10 100-Stage Difficulty Curve Simulation ==="
python (Join-Path $Root "Tools\simulate_100_stages.py")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 5. M10 Release Readiness & Config MD5 Sync Audit ==="
python (Join-Path $Root "Tools\check_release_readiness.py")
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host "`n=== 6. Go Backend Tests (if Go installed) ==="
$go = Get-Command go -ErrorAction SilentlyContinue
if ($go) {
    Push-Location (Join-Path $Root "Server")
    go test ./... -race -v
    $goCode = $LASTEXITCODE
    Pop-Location
    if ($goCode -ne 0) { exit $goCode }
} else {
    Write-Host "[SKIP] Go toolchain not installed locally; run 'cd Server && go test ./... -race' after installing Go 1.22+."
}

Write-Host "`nALL AVAILABLE VERIFICATIONS PASSED."
