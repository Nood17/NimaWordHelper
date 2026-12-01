param([switch]$RefreshBridge, [string]$GameDir)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$artifacts = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Force -Path $artifacts | Out-Null

if ($RefreshBridge) {
    if (-not $GameDir -or -not (Test-Path -LiteralPath (Join-Path $GameDir 'Am I Nima.exe'))) { throw 'Specify -GameDir with your own installed game folder.' }
    $vendor = Join-Path $root 'vendor'
    New-Item -ItemType Directory -Force -Path $vendor | Out-Null
    $archive = Join-Path $vendor 'BepInEx_win_x64_5.4.23.6.zip'
    if (-not (Test-Path -LiteralPath $archive)) { Invoke-WebRequest -Uri 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip' -OutFile $archive }
    $expected = '6C57A714A892EFB4E9E1FEF63D608A3391F30EC984031C465404E4EE381A0755'
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) { throw 'BepInEx archive hash mismatch.' }
    Expand-Archive -LiteralPath $archive -DestinationPath $vendor -Force
    dotnet build (Join-Path $root 'bridge\NimaBridge.csproj') -c Release "-p:GameDir=$GameDir"
    if ($LASTEXITCODE -ne 0) { throw 'Bridge build failed.' }
    $stage = Join-Path $artifacts ('bridge-stage-' + [guid]::NewGuid().ToString('N'))
    $plugin = Join-Path $stage 'BepInEx\plugins\NimaWordHelper'
    New-Item -ItemType Directory -Force -Path $plugin | Out-Null
    Copy-Item -LiteralPath (Join-Path $vendor 'BepInEx\core') -Destination (Join-Path $stage 'BepInEx') -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $vendor 'winhttp.dll'),(Join-Path $vendor 'doorstop_config.ini') -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root 'bridge\bin\Release\netstandard2.1\NimaWordHelper.dll') -Destination $plugin
    Compress-Archive -Path (Join-Path $stage '*') -DestinationPath (Join-Path $root 'assets\bridge-files.zip') -Force
}

# The main EXE embeds only the managed bridge and loader hashes.
Add-Type -AssemblyName System.IO.Compression.FileSystem
$assetZip=[IO.Compression.ZipFile]::OpenRead((Join-Path $root 'assets\bridge-files.zip'))
$manifest=[ordered]@{}
try {
    foreach($entry in $assetZip.Entries) {
        if(-not $entry.Name){continue}
        $inputStream=$entry.Open();$memory=New-Object IO.MemoryStream
        try{$inputStream.CopyTo($memory);$bytes=$memory.ToArray()}finally{$inputStream.Dispose();$memory.Dispose()}
        if($entry.FullName.Replace('\','/') -eq 'BepInEx/plugins/NimaWordHelper/NimaWordHelper.dll') {
            [IO.File]::WriteAllBytes((Join-Path $root 'assets\sync-bridge.dll'),$bytes)
        } elseif($entry.Name.EndsWith('.dll',[StringComparison]::OrdinalIgnoreCase) -or $entry.FullName -eq 'doorstop_config.ini') {
            $sha=[Security.Cryptography.SHA256]::Create()
            try{$manifest[$entry.FullName.Replace('\','/')]=[BitConverter]::ToString($sha.ComputeHash($bytes)).Replace('-','')}finally{$sha.Dispose()}
        }
    }
} finally{$assetZip.Dispose()}
[IO.File]::WriteAllText((Join-Path $root 'assets\loader-manifest.json'),($manifest|ConvertTo-Json),(New-Object Text.UTF8Encoding($false)))

dotnet build (Join-Path $root 'tests\PublicTests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$testOutput = Join-Path $artifacts 'test-output'
$testExe = Join-Path $root 'tests\bin\Release\net48\PublicTests.exe'
$testProcess = Start-Process -FilePath $testExe -ArgumentList ('"' + $testOutput + '"') -WindowStyle Hidden -Wait -PassThru
if ($testProcess.ExitCode -ne 0) { throw "Tests failed. Read artifacts/test-output/results.json." }

$release = Join-Path $artifacts 'release'
New-Item -ItemType Directory -Force -Path $release | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'app\bin\Release\net48\NimaWordHelper.exe') -Destination $release -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md'),(Join-Path $root 'LICENSE'),(Join-Path $root 'THIRD_PARTY_NOTICES.md') -Destination $release -Force
Copy-Item -LiteralPath (Join-Path $root 'licenses') -Destination $release -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'third-party-source') -Destination $release -Recurse -Force
Add-Type -AssemblyName System.IO.Compression.FileSystem
$components = Join-Path $release '实时组件'
New-Item -ItemType Directory -Force -Path $components | Out-Null
$bridgeZip = [IO.Compression.ZipFile]::OpenRead((Join-Path $root 'assets\bridge-files.zip'))
try {
    foreach ($entry in $bridgeZip.Entries) {
        if (-not $entry.Name) { continue }
        $target = [IO.Path]::GetFullPath((Join-Path $components $entry.FullName.Replace('/', '\')))
        if (-not $target.StartsWith([IO.Path]::GetFullPath($components).TrimEnd('\')+'\',[StringComparison]::OrdinalIgnoreCase)) { throw 'Invalid component path.' }
        New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($target)) | Out-Null
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$true)
    }
} finally { $bridgeZip.Dispose() }
New-Item -ItemType Directory -Force -Path (Join-Path $release 'docs') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'docs\preview.png') -Destination (Join-Path $release 'docs') -Force
$hash = (Get-FileHash -LiteralPath (Join-Path $release 'NimaWordHelper.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText((Join-Path $release 'SHA256SUMS.txt'), $hash + '  NimaWordHelper.exe' + [Environment]::NewLine, (New-Object Text.UTF8Encoding($false)))
Compress-Archive -Path (Join-Path $release '*') -DestinationPath (Join-Path $artifacts 'NimaWordHelper-Public-2.4.0-win-x64.zip') -Force
Write-Output 'Release is ready in artifacts/release. It contains no personal progress or game assets.'
