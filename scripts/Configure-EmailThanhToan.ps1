[CmdletBinding()]
param(
    [ValidatePattern('^[a-z0-9]{20}$')][string]$ProjectRef = 'gdsoaqpiwbuwwnceksjt',
    [Parameter(Mandatory=$true)][string]$EmailGui
)

$ErrorActionPreference = 'Stop'
$EmailGui = $EmailGui.Trim().ToLowerInvariant()
$mauEmailGui = '^[A-Za-z0-9_%+-]+([.][A-Za-z0-9_%+-]+)*@[A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?([.][A-Za-z0-9]([A-Za-z0-9-]*[A-Za-z0-9])?)+$'
$cacPhanEmail = $EmailGui.Split('@')
if ($EmailGui.Length -gt 254 -or $EmailGui -notmatch $mauEmailGui -or
    $cacPhanEmail[0].Length -gt 64 -or
    @($cacPhanEmail[-1].Split('.') | Where-Object { $_.Length -gt 63 }).Count -gt 0) {
    throw 'Email gui khong hop le. Dung tai khoan Gmail/Google Workspace co App Password.'
}
$cli = Get-Command supabase -CommandType Application,ExternalScript -ErrorAction SilentlyContinue
$thamSoDau = @()
if (-not $cli) {
    $cli = Get-Command npx.cmd -CommandType Application -ErrorAction SilentlyContinue
    if (-not $cli) { $cli = Get-Command npx -CommandType Application,ExternalScript -ErrorAction SilentlyContinue }
    if (-not $cli) { throw 'Can Supabase CLI hoac Node.js/npx.' }
    $thamSoDau = @('--yes', 'supabase@3.4.0')
}

function GoiSupabase {
    param([string[]]$ThamSo, [switch]$XacNhanMigration)
    $cachXuLyLoi = $ErrorActionPreference
    $maThoat = $null
    $daCoMigration = $false
    try {
        # PowerShell 5.1 coi thong bao stderr la loi; chi xet ma thoat.
        $ErrorActionPreference = 'Continue'
        $global:LASTEXITCODE = $null
        $dauRa = & $cli.Source @thamSoDau @ThamSo 2>&1
        $maThoat = $global:LASTEXITCODE
        if ($XacNhanMigration) {
            $ketQuaKiemTra = ($dauRa | ForEach-Object { $_.ToString() }) -join [Environment]::NewLine
            $daCoMigration = $ketQuaKiemTra -match '"email_migration_011"\s*:\s*true\b'
        }
    }
    catch { throw 'Khong chay duoc Supabase CLI.' }
    finally {
        $dauRa = $null
        $ketQuaKiemTra = $null
        $ErrorActionPreference = $cachXuLyLoi
    }
    if ($null -eq $maThoat -or $maThoat -ne 0) {
        throw 'Lenh Supabase that bai. Kiem tra CLI login, quyen project va migration 011.'
    }
    if ($XacNhanMigration -and -not $daCoMigration) {
        throw 'Chua tim thay day du bang va ham cua migration 011 tren project.'
    }
}

function TaoTepRieng {
    param([string]$DuongDan)
    # Dùng module của PowerShell đang chạy, kể cả khi mở 5.1 từ PowerShell 7.
    Import-Module (Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1')
    New-Item -ItemType File -Path $DuongDan | Out-Null
    $nguoiDung = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $quyen = Get-Acl -LiteralPath $DuongDan
    $quyen.SetAccessRuleProtection($true, $false)
    $quyen.SetOwner($nguoiDung)
    $quyen.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
        $nguoiDung, [Security.AccessControl.FileSystemRights]::FullControl,
        [Security.AccessControl.AccessControlType]::Allow))
    Set-Acl -LiteralPath $DuongDan -AclObject $quyen
}

$thuMuc = Join-Path (Split-Path $PSScriptRoot -Parent) 'supabase\.temp'
New-Item -ItemType Directory -Path $thuMuc -Force | Out-Null
$tenTep = 'email-' + [Guid]::NewGuid().ToString('N')
$tepEnv = Join-Path $thuMuc ($tenTep + '.env')
$tepSql = Join-Path $thuMuc ($tenTep + '.sql')
$conTro = [IntPtr]::Zero
$matKhauBaoVe = $null
$buoc = 'chuan bi tep kiem tra migration 011'
try {
    TaoTepRieng $tepSql
    $kiemTra = @'
select to_regclass('public.email_xac_nhan_thanh_toan') is not null
    and to_regprocedure('private.goi_worker_email_thanh_toan()') is not null
    as email_migration_011;
'@
    [IO.File]::WriteAllText($tepSql, $kiemTra, [Text.UTF8Encoding]::new($false))
    $buoc = 'kiem tra migration 011'
    GoiSupabase -ThamSo @('db','query',"--remote=$ProjectRef",'--read-only','--file',$tepSql) -XacNhanMigration

    Write-Host 'Cau hinh Gmail SMTP cho email thanh toan; khong thay doi email OTP dang nhap.'
    Write-Host 'Bi mat chi duoc luu tren Supabase Secrets/Vault, khong dua vao app hoac Git.'
    $buoc = 'kiem tra App Password Gmail (can 16 ky tu)'
    $matKhauBaoVe = Read-Host 'Nhap App Password Gmail (khong phai mat khau dang nhap Google)' -AsSecureString
    $conTro = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($matKhauBaoVe)
    $matKhau = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($conTro) -replace '\s', ''
    if ($matKhau -notmatch '^[A-Za-z0-9]{16}$') { throw 'App Password Gmail can 16 ky tu.' }
    $duLieuNgauNhien = New-Object byte[] 32
    $boTao = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $boTao.GetBytes($duLieuNgauNhien) } finally { $boTao.Dispose() }
    $maWorker = [BitConverter]::ToString($duLieuNgauNhien).Replace('-', '').ToLowerInvariant()
    TaoTepRieng $tepEnv
    $noiDungEnv = @(
        "EMAIL_SMTP_USERNAME=$EmailGui",
        "EMAIL_SMTP_PASSWORD=$matKhau",
        "EMAIL_WORKER_KEY=$maWorker",
        'EMAIL_FROM_NAME=HotelDesk'
    ) -join [Environment]::NewLine
    [IO.File]::WriteAllText($tepEnv, $noiDungEnv, [Text.UTF8Encoding]::new($false))
    $matKhau = $noiDungEnv = $null
    [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($conTro)
    $conTro = [IntPtr]::Zero
    $buoc = 'luu SMTP vao Supabase Secrets'
    GoiSupabase -ThamSo @('secrets','set',"--remote=$ProjectRef",'--env-file',$tepEnv,'--yes')

    # Chi khoa worker ngau nhien vao Vault; khong luu mat khau SMTP trong database.
    $noiDungSql = @'
begin;
do $cau_hinh$
declare ma uuid;
begin
    select id into ma from vault.secrets where name = 'hotel_email_worker_key';
    if found then
        perform vault.update_secret(ma, '__WORKER_KEY__', 'hotel_email_worker_key', 'Khoa goi worker email thanh toan');
    else
        perform vault.create_secret('__WORKER_KEY__', 'hotel_email_worker_key', 'Khoa goi worker email thanh toan');
    end if;
    select id into ma from vault.secrets where name = 'hotel_project_url';
    if found then
        perform vault.update_secret(ma, '__PROJECT_URL__', 'hotel_project_url', 'Dia chi project HotelDesk');
    else
        perform vault.create_secret('__PROJECT_URL__', 'hotel_project_url', 'Dia chi project HotelDesk');
    end if;
end;
$cau_hinh$;
commit;
'@
    $noiDungSql = $noiDungSql.Replace('__WORKER_KEY__', $maWorker).Replace('__PROJECT_URL__', "https://$ProjectRef.supabase.co")
    [IO.File]::WriteAllText($tepSql, $noiDungSql, [Text.UTF8Encoding]::new($false))
    $maWorker = $noiDungSql = $null
    $buoc = 'lien ket lich gui tu dong'
    GoiSupabase -ThamSo @('db','query',"--remote=$ProjectRef",'--file',$tepSql,'--yes')
    Write-Host 'Da luu cau hinh email thanh toan. Lich server kiem tra hang doi moi phut.'
    Write-Host 'Script khong gui thu thu nghiem. Chi thu co thanh toan hop le moi duoc gui.'
}
catch { throw "Chua hoan tat buoc: $buoc. Khong co mat khau hoac khoa nao duoc in ra." }
finally {
    if ($conTro -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($conTro) }
    if ($matKhauBaoVe) { $matKhauBaoVe.Dispose() }
    $matKhau = $maWorker = $noiDungEnv = $noiDungSql = $null
    foreach ($tep in @($tepEnv, $tepSql)) {
        if (Test-Path -LiteralPath $tep -PathType Leaf) { Remove-Item -LiteralPath $tep }
    }
}
