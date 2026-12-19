#Requires -Version 7.3
# (System.Formats.Tar, which packs the versions for Linux, needs PowerShell 7.3 or later)

# Builds the release versions of Tileset Monk in the folder "publish":
#   win-x64 ... A self-contained single file for each platform. The .NET runtime is included in the file, so nothing has to be
#               installed to run it. The native libraries stay next to it
# Each version is also packed for a release in "publish/release", named by the version of Tileset Monk: a zip for Windows
# (TilesetMonk-0.1.0-win-x64.zip) and an installer (TilesetMonk-0.1.0-win-x64-setup.exe, tools/installer.iss, which needs Inno
# Setup 6), and a tar.gz for Linux (TilesetMonk-0.1.0-linux-x64.tar.gz) with the script that adds Tileset Monk to the desktop
# (tools/install-desktop.sh) and the icon. Each archive has a folder "TilesetMonk" with the files in it
# Last, TilesetMonk-0.1.0-checksums.txt lists the SHA256 checksum of each file of the release, so a download can be checked:
# sha256sum -c (Linux) or Get-FileHash (Windows)
# The tests are run first (nothing is published when one fails). The version is the one in Directory.Build.props
# Python is needed for the notices (tools/notices.py)
# Usage:  ./publish.ps1                     (all versions)
#         ./publish.ps1 win-x64,linux-x64   (one or more versions)
#         ./publish.ps1 -SkipTests          (without running the tests first)
param(
    [string[]]$Platforms = @("win-x64", "win-arm64", "linux-x64", "linux-arm64", "linux-arm"),
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "src/TilesetMonk.App/TilesetMonk.App.csproj"
$output = Join-Path $PSScriptRoot "publish"
$release = Join-Path $output "release"
$known = @("win-x64", "win-arm64", "linux-x64", "linux-arm64", "linux-arm")

# "win-x64,linux-x64" as one argument (as when started with pwsh -File) is a list too
$Platforms = @($Platforms | ForEach-Object { $_ -split "," } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
foreach ($platform in $Platforms) {
    if ($known -notcontains $platform) { throw "Unknown version: '$platform' (known: $($known -join ', '))" }
}

# The version (0.1.0), for the names of the archives, and the name of the program file: marked as one that can be run in the
# archives for Linux
$version = dotnet msbuild $project -getProperty:Version
$program = dotnet msbuild $project -getProperty:AssemblyName
if ($LASTEXITCODE -ne 0 -or $version -notmatch '^\d+\.\d+\.\d+$' -or -not $program) {
    throw "The version or the name of the program was not found in $project ('$version', '$program')"
}

if (-not $SkipTests) {
    Write-Host "Running the tests..."
    Push-Location $PSScriptRoot
    try { dotnet test -c Release }
    finally { Pop-Location }
    if ($LASTEXITCODE -ne 0) { throw "The tests failed: nothing was published" }
}

# Each folder is emptied first, so files left from earlier versions are not released. A data folder (made when a
# version was tried there) holds tilesets and palettes: it is never deleted, nothing is published. All folders are checked
# before any is emptied
foreach ($platform in $Platforms) {
    if (Test-Path (Join-Path $output $platform "data")) {
        throw "$(Join-Path $output $platform) contains a data folder: move it away first (nothing was deleted)"
    }
}

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# The compiler of Inno Setup 6, which makes the installers for Windows: $env:INNO_SETUP (the path of ISCC.exe), ISCC on
# the PATH, or where Inno Setup installs itself (for all users, or for the user: winget installs it there)
function Find-InnoSetup {
    $candidates = @($env:INNO_SETUP, (Get-Command ISCC.exe -ErrorAction SilentlyContinue)?.Source,
        (Join-Path ${env:ProgramFiles(x86)} "Inno Setup 6\ISCC.exe"), (Join-Path $env:ProgramFiles "Inno Setup 6\ISCC.exe"),
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"))
    $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

# The installer of a build for Windows (tools/installer.iss), beside the zip: TilesetMonk-0.1.0-win-x64-setup.exe
function New-Installer([string]$platform, [string]$folder) {
    $iscc = Find-InnoSetup
    if (-not $iscc) { throw "Inno Setup 6 was not found (set INNO_SETUP to the path of ISCC.exe): no installer was made" }
    $arch = $platform.Substring("win-".Length)
    & $iscc /Q "/DAppVersion=$version" "/DArch=$arch" "/DSourceDir=$folder" "/DOutputDir=$release" `
        (Join-Path $PSScriptRoot "tools/installer.iss")
    if ($LASTEXITCODE -ne 0) { throw "The installer of $platform could not be made" }
}

# Pack the files of a version for a release, in a folder "TilesetMonk": a tar.gz for Linux (the program
# marked as one that can be run, which a zip made on Windows cannot tell), else a zip
function New-ReleaseArchive([string]$platform, [string]$folder) {
    New-Item -ItemType Directory -Force $release | Out-Null
    $files = Get-ChildItem $folder -Recurse -File
    if ($platform -like "linux-*") {
        $archive = Join-Path $release "TilesetMonk-$version-$platform.tar.gz"
        if (Test-Path $archive) { Remove-Item $archive }
        $stream = [System.IO.File]::Create($archive)
        try {
            $gzip = [System.IO.Compression.GZipStream]::new($stream, [System.IO.Compression.CompressionLevel]::Optimal)
            $tar = [System.Formats.Tar.TarWriter]::new($gzip, [System.Formats.Tar.TarEntryFormat]::Pax, $false)
            foreach ($file in $files) {
                $name = [System.IO.Path]::GetRelativePath($folder, $file.FullName).Replace('\', '/')
                $entry = [System.Formats.Tar.PaxTarEntry]::new([System.Formats.Tar.TarEntryType]::RegularFile, "TilesetMonk/$name")
                # rwxr-xr-x for the program and install-desktop.sh, rw-r--r-- for the others
                $entry.Mode = [System.IO.UnixFileMode]$(if ($name -eq $program -or $name -eq "install-desktop.sh") { 493 } else { 420 })
                $entry.ModificationTime = [DateTimeOffset]$file.LastWriteTimeUtc
                $data = $file.OpenRead()
                try {
                    $entry.DataStream = $data
                    $tar.WriteEntry($entry)
                }
                finally { $data.Dispose() }
            }
            $tar.Dispose()
            $gzip.Dispose()
        }
        finally { $stream.Dispose() }
    }
    else {
        $archive = Join-Path $release "TilesetMonk-$version-$platform.zip"
        if (Test-Path $archive) { Remove-Item $archive }
        $zip = [System.IO.Compression.ZipFile]::Open($archive, [System.IO.Compression.ZipArchiveMode]::Create)
        try {
            foreach ($file in $files) {
                $name = [System.IO.Path]::GetRelativePath($folder, $file.FullName).Replace('\', '/')
                [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file.FullName, "TilesetMonk/$name",
                    [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
            }
        }
        finally { $zip.Dispose() }
    }
}

# Everything is built anew: a library left from an ordinary Release build has the path of its debug symbols in it
dotnet clean $project -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw "The Release build made before could not be cleaned: nothing was published" }

foreach ($platform in $Platforms) {
    Write-Host "Publishing $platform..."
    $folder = Join-Path $output $platform
    if (Test-Path $folder) { Remove-Item -Recurse -Force $folder }
    # The archives of this version made before (also of an earlier version), so they are not released
    if (Test-Path $release) {
        Get-ChildItem $release -Filter "TilesetMonk-*-$platform.*" -File | Remove-Item
        Get-ChildItem $release -Filter "TilesetMonk-*-$platform-setup.exe" -File | Remove-Item
    }
    dotnet publish $project -c Release -r $platform --self-contained true `
        -p:PublishSingleFile=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -o (Join-Path $output $platform) --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "Publishing $platform failed" }
    # Next to the program, the license and the notices of the software in the build
    Copy-Item (Join-Path $PSScriptRoot "LICENSE") (Join-Path $folder "LICENSE.txt")
    python (Join-Path $PSScriptRoot "tools/notices.py") (Join-Path $folder "THIRD-PARTY-NOTICES.txt")
    if ($LASTEXITCODE -ne 0) { throw "The notices could not be made: nothing was packed" }
    # Linux: the script that makes Tileset Monk a program of the desktop, and its icon. (LF: with the line ends of Windows, a
    # shell on Linux does not run it)
    if ($platform -like "linux-*") {
        $script = [System.IO.File]::ReadAllText((Join-Path $PSScriptRoot "tools/install-desktop.sh")).Replace("`r`n", "`n")
        [System.IO.File]::WriteAllText((Join-Path $folder "install-desktop.sh"), $script, [System.Text.UTF8Encoding]::new($false))
        Copy-Item (Join-Path $PSScriptRoot "src/TilesetMonk.App/Assets/TilesetMonk.png") (Join-Path $folder "tileset-monk.png")
    }
    # No path of this computer in the files (a debug symbol path or a source path would name the
    # user): the folder of the project and the home folder are looked for, as UTF-8 and UTF-16, and nothing is packed
    # when one is found. (Each file is read once as Latin-1, where every byte is one character, so the bytes of a
    # path in either encoding are found as a text)
    $paths = @($PSScriptRoot.TrimEnd('\', '/'), ([Environment]::GetFolderPath("UserProfile")).TrimEnd('\', '/')) |
        Where-Object { $_.Length -gt 3 } | Select-Object -Unique
    $needles = foreach ($path in $paths) {
        foreach ($encoding in [Text.Encoding]::UTF8, [Text.Encoding]::Unicode) {
            [pscustomobject]@{ Path = $path; Text = [Text.Encoding]::Latin1.GetString($encoding.GetBytes($path)) }
        }
    }
    foreach ($file in Get-ChildItem $folder -Recurse -File) {
        $text = [Text.Encoding]::Latin1.GetString([IO.File]::ReadAllBytes($file.FullName))
        foreach ($needle in $needles) {
            if ($text.Contains($needle.Text, [StringComparison]::OrdinalIgnoreCase)) {
                throw "$($file.FullName) contains a path of this computer ($($needle.Path)): nothing was packed"
            }
        }
    }
    New-ReleaseArchive $platform $folder
    if ($platform -like "win-*") { New-Installer $platform $folder }
}

# The SHA256 checksums of the files of the release of this version, one line each in the form sha256sum reads
# ("<hash>  <name>", lowercase, LF), made again from the files there now (the file of an earlier version is removed)
if (Test-Path $release) {
    Get-ChildItem $release -Filter "TilesetMonk-*-checksums.txt" -File | Remove-Item
    $released = Get-ChildItem $release -File | Where-Object {
        $_.Name -like "TilesetMonk-$version-*"
    } | Sort-Object Name
    $lines = $released | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + "  " + $_.Name }
    if ($lines) {
        $sums = Join-Path $release "TilesetMonk-$version-checksums.txt"
        [System.IO.File]::WriteAllText($sums, (($lines -join "`n") + "`n"), [System.Text.UTF8Encoding]::new($false))
        Write-Host "Checksums: $sums"
    }
}

Get-ChildItem $output -Recurse -File |
    Select-Object @{ n = "File"; e = { $_.FullName.Substring($output.Length + 1) } },
                  @{ n = "MB"; e = { [math]::Round($_.Length / 1MB, 1) } } |
    Format-Table -AutoSize
