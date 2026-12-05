# Build UniDyn. Kalau app tengah bukak, tutup dulu secara elok (supaya M0 dihantar dan calibration disimpan).
# -Force : kalau app tak mahu tutup dalam masa yang diberi, matikan paksa.
# -Run   : buka semula app selepas build berjaya.
param(
    [switch]$Force,
    [switch]$Run,
    [int]$TimeoutSec = 15
)

$msbuild = 'C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe'
$project = Join-Path $PSScriptRoot 'UniDyn\UniDyn\UniDyn.vbproj'
$exe = Join-Path $PSScriptRoot 'UniDyn\UniDyn\bin\Debug\UniDyn.exe'

# Hanya proses UniDyn dari folder projek ni
$running = @(Get-Process -Name UniDyn -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe })

foreach ($p in $running) {
    Write-Host "UniDyn tengah bukak (PID $($p.Id)), menutup..."
    [void]$p.CloseMainWindow()
    if (-not $p.WaitForExit($TimeoutSec * 1000)) {
        if (-not $Force) {
            Write-Host "App tak tutup dalam $TimeoutSec saat (mungkin ada dialog terbuka). Tutup sendiri, atau jalankan semula dengan -Force."
            exit 2
        }
        Write-Host 'Mematikan paksa. Setting yang belum disimpan akan hilang.'
        Stop-Process -Id $p.Id -Force -Confirm:$false
        [void]$p.WaitForExit(5000)
    }
    Write-Host 'App dah ditutup.'
}

& $msbuild $project /t:Build /p:Configuration=Debug /v:quiet /clp:ErrorsOnly /nologo
if ($LASTEXITCODE -ne 0) {
    Write-Host 'Build GAGAL.'
    exit $LASTEXITCODE
}
Write-Host "Build berjaya: $exe"

if ($Run) { Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) }
exit 0
