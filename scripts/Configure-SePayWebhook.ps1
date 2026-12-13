[CmdletBinding()]
param(
    [ValidatePattern('^[a-z0-9]{20}$')][string]$ProjectRef = 'gdsoaqpiwbuwwnceksjt',
    [ValidateSet('thu_nghiem','thuc_te')][string]$CheDo = 'thu_nghiem',
    [Parameter(Mandatory=$true)][ValidatePattern('^[0-9]{6}$')][string]$MaNganHang,
    [Parameter(Mandatory=$true)][ValidatePattern('^[A-Za-z][A-Za-z0-9 ._-]{1,99}$')][string]$Gateway
)

$ErrorActionPreference = 'Stop'
# Dùng CLI chính thức. Không đưa khóa webhook vào App.config hoặc tham số lệnh.
$cli = Get-Command supabase -CommandType Application,ExternalScript -ErrorAction SilentlyContinue
$thamSoDau = @()
if (-not $cli) {
    # Trên Windows, dùng .cmd để tránh lớp bọc npx.ps1 và chính sách chạy script.
    $cli = Get-Command npx.cmd -CommandType Application -ErrorAction SilentlyContinue
    if (-not $cli) { $cli = Get-Command npx -CommandType Application,ExternalScript -ErrorAction SilentlyContinue }
    if (-not $cli) { throw 'Can cai Supabase CLI hoac Node.js de su dung script nay.' }
    $thamSoDau = @('--yes', 'supabase@3.4.0')
}

$tenKhoa = if ($CheDo -eq 'thu_nghiem') { 'SEPAY_WEBHOOK_KEY_THU_NGHIEM' } else { 'SEPAY_WEBHOOK_KEY_THUC_TE' }
$hauTo = $CheDo.ToUpperInvariant()
Write-Host "Che do: $CheDo. Hai che do phai dung hai API Key khac nhau."
$khoaBaoVe = Read-Host 'Nhap API Key da dat cho webhook SePay (khong phai mat khau ngan hang)' -AsSecureString
$conTro = [IntPtr]::Zero
$tepTam = $null
try {
    $conTro = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($khoaBaoVe)
    $khoa = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($conTro)
    if ($khoa -notmatch '^[A-Za-z0-9_-]{32,128}$') {
        throw 'API Key can 32-128 ky tu ngau nhien: chu, so, dau gach ngang hoac gach duoi.'
    }
    $thuMuc = Join-Path (Split-Path $PSScriptRoot -Parent) 'supabase\.temp'
    New-Item -ItemType Directory -Path $thuMuc -Force | Out-Null
    $tepTam = Join-Path $thuMuc ('sepay-' + [Guid]::NewGuid().ToString('N') + '.env')
    Import-Module (Join-Path $PSHOME 'Modules\Microsoft.PowerShell.Security\Microsoft.PowerShell.Security.psd1')
    New-Item -ItemType File -Path $tepTam | Out-Null
    # Đặt ACL trước khi ghi bí mật: chỉ tài khoản Windows hiện tại đọc được file.
    $nguoiDung = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $quyen = Get-Acl -LiteralPath $tepTam
    $quyen.SetAccessRuleProtection($true, $false)
    $quyen.SetOwner($nguoiDung)
    $quyen.AddAccessRule([Security.AccessControl.FileSystemAccessRule]::new(
        $nguoiDung, [Security.AccessControl.FileSystemRights]::FullControl,
        [Security.AccessControl.AccessControlType]::Allow))
    Set-Acl -LiteralPath $tepTam -AclObject $quyen
    $noiDung = "$tenKhoa=$khoa`nSEPAY_BANK_BIN_$hauTo=$MaNganHang`nSEPAY_GATEWAY_$hauTo=$($Gateway.Trim())`n"
    [IO.File]::WriteAllText($tepTam, $noiDung, [Text.UTF8Encoding]::new($false))
    $khoa = $noiDung = $null
    # CLI ghi cả thông báo bình thường vào stderr. PowerShell 5.1 có thể coi đó
    # là lỗi và dừng sớm khi ErrorActionPreference = Stop; phải xét mã thoát.
    # Chỉ đổi cách xử lý lỗi trong lúc gọi CLI; không in đầu ra có thể chứa bí mật.
    $cachXuLyLoi = $ErrorActionPreference
    $maThoat = $null
    try {
        $ErrorActionPreference = 'Continue'
        # Tiến trình native cập nhật biến toàn cục; tránh biến cục bộ che mã thoát.
        $global:LASTEXITCODE = $null
        $ketQua = & $cli.Source @thamSoDau secrets set "--remote=$ProjectRef" --env-file $tepTam --yes 2>&1
        $maThoat = $global:LASTEXITCODE
    }
    catch {
        throw 'Khong chay duoc Supabase CLI. Kiem tra cai dat CLI hoac Node.js.'
    }
    finally {
        $ErrorActionPreference = $cachXuLyLoi
    }
    if ($null -eq $maThoat -or $maThoat -ne 0) {
        throw 'Chua luu duoc secrets. Kiem tra Supabase CLI login va quyen quan ly project.'
    }
    Write-Host 'Da luu cau hinh webhook tren Supabase. Khong co khoa nao duoc in ra.'
    Write-Host "URL: https://$ProjectRef.supabase.co/functions/v1/sepay-webhook"
    Write-Host 'SePay: POST JSON, xac thuc API Key, su kien Co tien vao, bat retry khi HTTP loi.'
    if ($CheDo -eq 'thu_nghiem') { Write-Host 'Webhook thu nghiem KHONG danh dau da nhan tien that.' }
}
finally {
    if ($conTro -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($conTro) }
    $khoa = $noiDung = $ketQua = $null
    if ($khoaBaoVe) { $khoaBaoVe.Dispose() }
    if ($tepTam -and (Test-Path -LiteralPath $tepTam -PathType Leaf)) { Remove-Item -LiteralPath $tepTam }
}
