param(
    [ValidateSet("debug", "release")]
    [string]$BuildMode = "release",

    # Toolchain rustup dùng để build. Để trống = toolchain mặc định (MSVC).
    [string]$Toolchain = "",

    # Bỏ qua bước cargo build nếu binary đã có sẵn.
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

if (-not $SkipBuild) {
    $cargoArgs = @()
    if ($Toolchain) {
        $cargoArgs += "+$Toolchain"
    }
    $cargoArgs += @("build", "-p", "aura-flipclock-scr")
    if ($BuildMode -eq "release") {
        $cargoArgs += "--release"
    }

    # cargo ghi tiến trình ra stderr; "Stop" sẽ biến stderr thành lỗi terminating.
    $prevPreference = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    & cargo @cargoArgs
    $cargoExit = $LASTEXITCODE
    $ErrorActionPreference = $prevPreference
    if ($cargoExit -ne 0) {
        throw "cargo build thất bại (exit code $cargoExit)"
    }
}

$src = Join-Path $root "target/$BuildMode/AuraFlipClock.exe"
$dst = Join-Path $root "target/$BuildMode/AuraFlipClock.scr"

if (-not (Test-Path $src)) {
    throw "Không tìm thấy $src. Hãy chạy script không có -SkipBuild, hoặc build trước."
}

Copy-Item $src $dst -Force
Write-Host "Đã tạo screen saver: $dst"