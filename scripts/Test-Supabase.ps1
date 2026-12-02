[CmdletBinding()]
param()
. "$PSScriptRoot/Team.Common.ps1"
$msbuild = Find-TeamMSBuild
$compiler = Join-Path (Split-Path $msbuild -Parent) 'Roslyn/csc.exe'
$testDirectory = Join-Path $env:TEMP ('HotelDesk-supabase-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testDirectory | Out-Null
$sources = @('Models','Infrastructure','Services') | ForEach-Object {
    Get-ChildItem -LiteralPath (Join-Path $script:TeamRoot $_) -Filter '*.cs' | ForEach-Object FullName
}
foreach ($tenKiemThu in @('SupabaseChecks', 'KiemThuXacThuc')) {
    $exe = Join-Path $testDirectory ($tenKiemThu + '.exe')
    & $compiler /nologo /target:exe "/out:$exe" /r:System.Net.Http.dll /r:System.Configuration.dll /r:System.Web.Extensions.dll $sources (Join-Path $script:TeamRoot ('tests/' + $tenKiemThu + '.cs'))
    if ($LASTEXITCODE -ne 0) { throw ('Khong bien dich duoc: ' + $tenKiemThu) }
    & $exe
    if ($LASTEXITCODE -ne 0) { throw ('Kiem thu that bai: ' + $tenKiemThu) }
}
Write-Host 'Offline tests only: no cloud account, network requests, or database writes.'
