param([string]$OutputDir, [switch]$SkipBuild)
$ErrorActionPreference='Stop'
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
if (-not $OutputDir) { $OutputDir=Join-Path $root 'artifacts\publish' }
$output=[IO.Path]::GetFullPath($OutputDir)
if (-not $SkipBuild) { & (Join-Path $PSScriptRoot 'build.ps1') }
New-Item -ItemType Directory -Force -Path $output | Out-Null
$source=Join-Path $output 'github-source'
if ((Test-Path -LiteralPath $source) -and @(Get-ChildItem -LiteralPath $source -Force).Count -gt 0) { throw 'Use a new output directory to avoid mixing old/private files.' }
New-Item -ItemType Directory -Force -Path $source | Out-Null
foreach ($name in @('.gitignore','Directory.Build.props','README.md','THIRD_PARTY_NOTICES.md','LICENSE')) { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $source }
foreach ($folder in @('app','bridge','shared','tests','scripts')) {
    $target=Join-Path $source $folder
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    foreach ($file in Get-ChildItem -LiteralPath (Join-Path $root $folder) -File -Force) {
        if ($file.Extension -in @('.cs','.csproj','.manifest','.ps1','.py')) { Copy-Item -LiteralPath $file.FullName -Destination $target }
    }
}
foreach ($folder in @('licenses','docs','third-party-source')) { Copy-Item -LiteralPath (Join-Path $root $folder) -Destination $source -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $source 'assets') | Out-Null
foreach($name in @('bridge-files.zip','sync-bridge.dll','loader-manifest.json')) { Copy-Item -LiteralPath (Join-Path $root ('assets\'+$name)) -Destination (Join-Path $source 'assets') }

$runtime=Join-Path $output 'windows-package'
if ((Test-Path -LiteralPath $runtime) -and @(Get-ChildItem -LiteralPath $runtime -Force).Count -gt 0) { throw 'Use a new output directory for the Windows package.' }
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
$release=Join-Path $root 'artifacts\release'
foreach ($name in @('NimaWordHelper.exe','README.md','THIRD_PARTY_NOTICES.md','LICENSE','SHA256SUMS.txt')) { Copy-Item -LiteralPath (Join-Path $release $name) -Destination $runtime }
foreach ($folder in @('licenses','docs','third-party-source','实时组件')) { Copy-Item -LiteralPath (Join-Path $release $folder) -Destination $runtime -Recurse -Force }
Copy-Item -LiteralPath (Join-Path $runtime 'NimaWordHelper.exe') -Destination (Join-Path $output 'NimaWordHelper-Public-2.1.2.exe')

Add-Type -AssemblyName System.IO.Compression.FileSystem
function Write-PublicArchive([string]$Tree,[string]$ZipPath) {
    $treeRoot=[IO.Path]::GetFullPath($Tree).TrimEnd('\')
    $stream=[IO.File]::Open($ZipPath,[IO.FileMode]::Create,[IO.FileAccess]::Write)
    $zip=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach($file in Get-ChildItem -LiteralPath $treeRoot -Recurse -File -Force) {
            $relative=$file.FullName.Substring($treeRoot.Length+1).Replace('\','/')
            $entry=$zip.CreateEntry($relative,[IO.Compression.CompressionLevel]::Optimal)
            $entry.LastWriteTime=New-Object DateTimeOffset(2000,1,1,0,0,0,[TimeSpan]::Zero)
            $inputStream=[IO.File]::OpenRead($file.FullName)
            $outputStream=$entry.Open()
            try { $inputStream.CopyTo($outputStream) } finally { $inputStream.Dispose();$outputStream.Dispose() }
        }
    } finally { $zip.Dispose();$stream.Dispose() }
}
Write-PublicArchive $source (Join-Path $output 'NimaWordHelper-Source-2.1.2.zip')
Write-PublicArchive $runtime (Join-Path $output 'NimaWordHelper-Public-2.1.2-win-x64.zip')
$sums=@(foreach($name in @('NimaWordHelper-Public-2.1.2.exe','NimaWordHelper-Source-2.1.2.zip','NimaWordHelper-Public-2.1.2-win-x64.zip')) { (Get-FileHash -LiteralPath (Join-Path $output $name) -Algorithm SHA256).Hash.ToLowerInvariant()+'  '+$name })
[IO.File]::WriteAllLines((Join-Path $output 'SHA256SUMS.txt'),$sums,(New-Object Text.UTF8Encoding($false)))
Write-Output 'Publication files are ready. Upload github-source as the repository; attach the EXE/ZIP to a release.'
