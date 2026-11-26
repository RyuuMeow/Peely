#Requires -Version 7.0
param(
    [string]$Dotnet = "dotnet",
    [string]$ISCC = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
)
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot
$project = Join-Path $root "Peely.csproj"
$version = ([xml](Get-Content -Raw $project)).Project.PropertyGroup.Version
$output = Join-Path $root "dist\v$version"
$work = Join-Path $root ("dist\build-" + [guid]::NewGuid())
$payload = Join-Path $work "app"
New-Item -ItemType Directory -Path $work | Out-Null
New-Item -Force -ItemType Directory -Path $output | Out-Null
& $Dotnet publish $project -c Release -r win-x64 --self-contained true -p:DebugType=None -p:DebugSymbols=false -p:UseSharedCompilation=false -o $payload
if ($LASTEXITCODE) { throw "Publish failed." }

$deps = Get-Content -Raw (Join-Path $payload "Peely.deps.json") | ConvertFrom-Json -AsHashtable
$assets = Get-Content -Raw (Join-Path $root "obj\project.assets.json") | ConvertFrom-Json -AsHashtable
foreach ($key in $deps.libraries.Keys | Where-Object { $_.StartsWith("runtimepack.") }) {
    $package, $runtimeVersion = $key.Substring("runtimepack.".Length).Split("/")
    $pack = $assets.packageFolders.Keys | ForEach-Object { Join-Path $_ "$package\$runtimeVersion" } | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (!$pack) { throw "Missing runtime notices for $key" }
    $notices = New-Item -ItemType Directory -Force -Path (Join-Path $payload "licenses\$package")
    Get-ChildItem -File $pack | Where-Object { $_.Name -match '^(LICENSE|THIRD-PARTY-NOTICES)' } | Copy-Item -Destination $notices
}
& $ISCC /Qp "/DAppVersion=$version" "/DPayload=$payload" "/DReleaseDir=$work" (Join-Path $PSScriptRoot "Peely.iss")
if ($LASTEXITCODE) { throw "Installer build failed." }
# The installer has already embedded the installed-mode payload.
New-Item -ItemType File (Join-Path $payload "portable.flag") | Out-Null
$zip = Join-Path $work "Peely-$version-win-x64-Portable.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($payload, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
$files = @(Get-Item $zip) + @(Get-Item (Join-Path $work "Peely-$version-win-x64-Setup.exe"))
$files | Copy-Item -Destination $output -Force
$files | ForEach-Object { (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() + "  " + $_.Name } | Set-Content (Join-Path $output "SHA256SUMS.txt") -Encoding ascii
Write-Output $output
