[CmdletBinding(DefaultParameterSetName = 'Store')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Store')]
    [ValidatePattern('^[A-Za-z0-9][A-Za-z0-9.-]{2,49}$')]
    [string] $IdentityName,

    [Parameter(Mandatory, ParameterSetName = 'Store')]
    [string] $Publisher,

    [Parameter(Mandatory, ParameterSetName = 'Store')]
    [string] $PublisherDisplayName,

    [Parameter(Mandatory, ParameterSetName = 'Store')]
    [string] $DisplayName,

    [Parameter(Mandatory, ParameterSetName = 'Preview')]
    [switch] $Preview,

    [Parameter(Mandatory, ParameterSetName = 'ManualTestPro')]
    [switch] $ManualTestPro,

    [ValidatePattern('^[1-9][0-9]*\.[0-9]+\.[0-9]+\.0$')]
    [string] $PackageVersion = '1.2.0.0'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$release = if ($ManualTestPro) {
    Join-Path $repo 'target/manual-test-pro/release'
} else {
    Join-Path $repo 'target/release'
}
$binary = Join-Path $release 'auradesk-backend.exe'
if (-not (Test-Path -LiteralPath $binary -PathType Leaf)) {
    throw 'Build AuraDesk first with npm.cmd run tauri build -- --no-bundle.'
}
$widgets = Join-Path $repo 'src-tauri/omniwidget'
if (-not (Test-Path -LiteralPath (Join-Path $widgets 'OmniWidget.App.exe') -PathType Leaf)) {
    throw 'Publish OmniWidget first with npm.cmd run widgets:publish.'
}
$sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
$makeAppx = Get-ChildItem -Path "$sdk/*/x64/makeappx.exe" -File |
    Sort-Object { [version] $_.Directory.Parent.Name } -Descending |
    Select-Object -First 1
if (-not $makeAppx) { throw 'Install the Windows SDK with MakeAppx.exe.' }
$makePri = Join-Path $makeAppx.DirectoryName 'makepri.exe'
if (-not (Test-Path -LiteralPath $makePri -PathType Leaf)) {
    throw 'Install the Windows SDK with MakePri.exe alongside MakeAppx.exe.'
}

$channel = 'Store'
if ($ManualTestPro) {
    $channel = 'ManualTestPro'
    $IdentityName = 'AuraDesk.ManualTest.Pro'
    $Publisher = 'CN=F6CFEAEE-C755-4C7E-BDC5-FD89DA169656'
    $PublisherDisplayName = 'MTD Studio'
    $DisplayName = 'AuraDesk Pro QA'
} elseif ($Preview) {
    $channel = 'Preview'
    $IdentityName = 'AuraDesk.Preview'
    $Publisher = 'CN=AuraDesk Preview'
    $PublisherDisplayName = 'AuraDesk Preview'
    $DisplayName = 'AuraDesk'
}
$artifactDir = Join-Path $release 'bundle/msix'
$stage = Join-Path $artifactDir ([guid]::NewGuid().ToString('N'))
$assets = Join-Path $stage 'Assets'
New-Item -Path $assets -ItemType Directory -Force | Out-Null
$package = Join-Path $artifactDir "AuraDesk_${PackageVersion}_x64_$channel.msix"

function Save-ResizedPng {
    param(
        [System.Drawing.Image] $Source,
        [int] $Width,
        [int] $Height,
        [string] $OutPath
    )
    $bmp = [System.Drawing.Bitmap]::new($Width, $Height, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $gfx = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $gfx.Clear([System.Drawing.Color]::Transparent)
            $gfx.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $gfx.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
            $gfx.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
            $gfx.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

            $side = [Math]::Min($Width, $Height)
            $x = [int](($Width - $side) / 2)
            $y = [int](($Height - $side) / 2)
            $gfx.DrawImage($Source, $x, $y, $side, $side)
        } finally {
            $gfx.Dispose()
        }
        $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
    } finally {
        $bmp.Dispose()
    }
}

try {
    Copy-Item -LiteralPath $binary -Destination (Join-Path $stage 'AuraDesk.exe')
    Copy-Item -LiteralPath (Join-Path $repo 'public/library') -Destination $stage -Recurse
    Copy-Item -LiteralPath $widgets -Destination $stage -Recurse

    # Đóng gói kèm AuraFlipClock.scr nếu đã biên dịch từ crate aura-flipclock-scr
    $scrBinary = Join-Path $release 'AuraFlipClock.exe'
    if (Test-Path -LiteralPath $scrBinary -PathType Leaf) {
        Copy-Item -LiteralPath $scrBinary -Destination (Join-Path $stage 'AuraFlipClock.scr')
    }

    Add-Type -AssemblyName System.Drawing
    $iconSource = Join-Path $repo 'docs/store/assets/logo-512.png'
    if (-not (Test-Path -LiteralPath $iconSource -PathType Leaf)) {
        $iconSource = Join-Path $repo 'src-tauri/icons/128x128@2x.png'
    }
    $icon = [System.Drawing.Image]::FromFile($iconSource)
    try {
        # Đủ scale 100/125/150/200/400 cho mọi logo (tránh Windows phóng to ảnh nhỏ → mờ ở màn hình 125–150%),
        # và targetsize 16–256 (nền thường + altform-unplated + altform-lightunplated) cho taskbar, Start, Explorer.
        $scales = @(100, 125, 150, 200, 400)
        $logoBases = @(
            @{ Name = 'Logo44'; W = 44; H = 44 },
            @{ Name = 'Logo50'; W = 50; H = 50 },
            @{ Name = 'Logo71'; W = 71; H = 71 },
            @{ Name = 'Logo150'; W = 150; H = 150 },
            @{ Name = 'Logo310'; W = 310; H = 310 },
            @{ Name = 'Wide310x150Logo'; W = 310; H = 150 }
        )
        $assetSpecs = @()
        foreach ($base in $logoBases) {
            foreach ($scale in $scales) {
            # Logo310 at 200% already exceeds the source resolution. Windows can
            # scale it further, without the oversized 400% file flagged by WACK.
            if ($base.Name -eq 'Logo310' -and $scale -eq 400) { continue }
                $assetSpecs += @{
                    File = "$($base.Name).scale-$scale.png"
                    W = [int][Math]::Round($base.W * $scale / 100)
                    H = [int][Math]::Round($base.H * $scale / 100)
                }
            }
        }
        foreach ($size in @(16, 20, 24, 30, 32, 36, 40, 44, 48, 60, 64, 72, 80, 96, 256)) {
            foreach ($suffix in @('', '_altform-unplated', '_altform-lightunplated')) {
                $assetSpecs += @{ File = "Logo44.targetsize-$size$suffix.png"; W = $size; H = $size }
            }
        }
        foreach ($spec in $assetSpecs) {
            Save-ResizedPng -Source $icon -Width $spec.W -Height $spec.H -OutPath (Join-Path $assets $spec.File)
        }
    } finally {
        $icon.Dispose()
    }

    $xmlName = [System.Security.SecurityElement]::Escape($IdentityName)
    $xmlPublisher = [System.Security.SecurityElement]::Escape($Publisher)
    $xmlDisplayName = [System.Security.SecurityElement]::Escape($PublisherDisplayName)
    $xmlAppName = [System.Security.SecurityElement]::Escape($DisplayName)
    $manifest = @"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:desktop="http://schemas.microsoft.com/appx/manifest/desktop/windows10"
         xmlns:desktop6="http://schemas.microsoft.com/appx/manifest/desktop/windows10/6"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
         IgnorableNamespaces="uap desktop desktop6 rescap">
  <Identity Name="$xmlName" Publisher="$xmlPublisher" Version="$PackageVersion" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>$xmlAppName</DisplayName>
    <PublisherDisplayName>$xmlDisplayName</PublisherDisplayName>
    <Logo>Assets\Logo50.png</Logo>
    <desktop6:RegistryWriteVirtualization>disabled</desktop6:RegistryWriteVirtualization>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.22000.0" MaxVersionTested="10.0.26100.0" />
  </Dependencies>
  <Resources>
    <Resource Language="vi-VN" />
    <Resource Language="en-US" />
  </Resources>
  <Applications>
    <Application Id="AuraDesk" Executable="AuraDesk.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="$xmlAppName" Description="Cá nhân hóa desktop Windows"
                          BackgroundColor="transparent" Square150x150Logo="Assets\Logo150.png"
                          Square44x44Logo="Assets\Logo44.png">
        <uap:DefaultTile Wide310x150Logo="Assets\Wide310x150Logo.png" Square71x71Logo="Assets\Logo71.png"
                         Square310x310Logo="Assets\Logo310.png" ShortName="AuraDesk" />
      </uap:VisualElements>
      <Extensions>
        <!-- Khởi động cùng Windows: tắt mặc định, người dùng bật trong Cài đặt AuraDesk hoặc Windows Settings. -->
        <!-- TaskId phải khớp STARTUP_TASK_ID trong src-tauri/src/commands/settings.rs -->
        <desktop:Extension Category="windows.startupTask" Executable="AuraDesk.exe" EntryPoint="Windows.FullTrustApplication">
          <desktop:StartupTask TaskId="AuraDeskStartup" Enabled="false" DisplayName="AuraDesk" />
        </desktop:Extension>
      </Extensions>
    </Application>
  </Applications>
  <Capabilities>
    <rescap:Capability Name="runFullTrust" />
    <rescap:Capability Name="unvirtualizedResources" />
  </Capabilities>
</Package>
"@
    Set-Content -LiteralPath (Join-Path $stage 'AppxManifest.xml') -Value $manifest -Encoding utf8

    # Tạo một tệp resources.pri thống nhất bằng MakePri.exe để Windows MRT và MakeAppx ánh xạ đúng các icon scale-100/200 & unplated
    $priConfig = Join-Path $artifactDir ("priconfig_" + [guid]::NewGuid().ToString('N') + '.xml')
    try {
        & $makePri createconfig /cf $priConfig /dq 'vi-VN_scale-100' /pv '10.0.0' /o | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "MakePri createconfig failed with exit code $LASTEXITCODE." }

        # Bỏ tách gói tự động (<packaging>) vì đây là gói .msix đơn (không phải .msixbundle)
        [xml]$priXml = Get-Content -LiteralPath $priConfig -Raw
        $packagingNode = $priXml.resources.SelectSingleNode('packaging')
        if ($packagingNode) {
            [void]$priXml.resources.RemoveChild($packagingNode)
            $priXml.Save($priConfig)
        }

        & $makePri new /pr $stage /cf $priConfig /mn (Join-Path $stage 'AppxManifest.xml') /in $IdentityName /of (Join-Path $stage 'resources.pri') /o | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "MakePri new failed with exit code $LASTEXITCODE." }
    } finally {
        Remove-Item -LiteralPath $priConfig -Force -ErrorAction SilentlyContinue
    }

    & $makeAppx.FullName pack /d $stage /p $package /o
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx failed with exit code $LASTEXITCODE." }
    Get-FileHash -LiteralPath $package -Algorithm SHA256
} finally {
    $resolvedStage = (Resolve-Path -LiteralPath $stage).Path
    $resolvedOutput = (Resolve-Path -LiteralPath $artifactDir).Path
    if ((Split-Path -Parent $resolvedStage) -eq $resolvedOutput) {
        Remove-Item -LiteralPath $resolvedStage -Force -Recurse
    }
}
