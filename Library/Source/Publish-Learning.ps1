#requires -Version 7.0
[CmdletBinding()]
param([switch]$NoRestore)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
if (!$IsWindows -or [Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture -ne 'X64') {
    throw 'Run in Windows x64 PowerShell with the x64 .NET SDK.'
}

$library = Split-Path -Parent $PSScriptRoot
$release = Join-Path $library 'Release'
$stage = Join-Path $PSScriptRoot 'Learning/obj/Release/package'
$solution = Join-Path $PSScriptRoot 'Learning.slnx'
$project = Join-Path $PSScriptRoot 'Learning/Learning.csproj'
$tests = Join-Path $PSScriptRoot 'Learning.Tests'
$buildOptions = @('-c', 'Release', '-m:1', '-p:UseSharedCompilation=false')
if ($NoRestore) { $buildOptions += '--no-restore' }

# Only the staging area receives published files. Never package from the live shelf.
dotnet build $solution @buildOptions
if ($LASTEXITCODE) { throw 'Release build failed.' }
dotnet test $tests -c Release --no-build -m:1
if ($LASTEXITCODE) { throw 'Tests failed.' }
dotnet publish $project -c Release --no-build -m:1 -p:InstallLearning=true "-p:LearningRoot=$stage"
if ($LASTEXITCODE) { throw 'Publish failed.' }

$testedDll = Join-Path $tests 'bin/Release/net10.0-windows/Learning.dll'
$appDll = Join-Path $stage 'Library/App/Learning.dll'
if ((Get-FileHash -LiteralPath $testedDll).Hash -ne (Get-FileHash -LiteralPath $appDll).Hash) {
    throw 'Published DLL differs from the tested assembly.'
}
$version = [Reflection.AssemblyName]::GetAssemblyName($appDll).Version.ToString(3)
$name = "Learning-$version-win-x64.zip"
[void][IO.Directory]::CreateDirectory($release)
$archive = Join-Path $release $name
$temp = Join-Path $release "$name.$([guid]::NewGuid().ToString('N')).tmp"

# The list is intentionally explicit. No personal data, study state, settings, or imported covers.
$files = [ordered]@{ 'Learning.exe' = Join-Path $stage 'Learning.exe' }
foreach ($file in @('Learning.dll', 'Learning.deps.json', 'Learning.runtimeconfig.json', 'YamlDotNet.dll', 'THIRD-PARTY-NOTICES.txt')) {
    $files["Library/App/$file"] = Join-Path $stage "Library/App/$file"
}
$root = Split-Path -Parent $library
foreach ($file in @('AGENTS.md', 'LICENSE', 'Library/사용 안내.md', 'Library/연동 테스트/README.md')) {
    $files[$file] = Join-Path $root $file
}

# Only reviewed Sample content may ship, even when a developer uses their local shelf.
$approved = @{}
foreach ($line in (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Sample.sha256'))) {
    if ($line -cnotmatch '^([a-f0-9]{64})  (courses/Sample/(?:README|plan|log|sources)\.md|Library/Image/Sample\.png)$') {
        throw "Invalid Sample manifest entry: $line"
    }
    $approved[$Matches[2]] = $Matches[1]
    $files[$Matches[2]] = Join-Path $root $Matches[2]
}
if ($approved.Count -ne 5) { throw 'Incomplete Sample manifest.' }

try {
    $zip = [IO.Compression.ZipFile]::Open($temp, 'Create')
    try {
        foreach ($entry in $files.GetEnumerator()) {
            $item = Get-Item -LiteralPath $entry.Value
            if ($item.Attributes.HasFlag([IO.FileAttributes]::ReparsePoint)) { throw "Unexpected link at $item" }
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $item.FullName, $entry.Key)
        }
    } finally { $zip.Dispose() }

    $zip = [IO.Compression.ZipFile]::OpenRead($temp)
    try {
        if (Compare-Object -ReferenceObject @($files.Keys) -DifferenceObject $zip.Entries.FullName -CaseSensitive) {
            throw 'Unexpected entries in the release archive.'
        }
        foreach ($entry in $files.GetEnumerator()) {
            $stream = $zip.GetEntry($entry.Key).Open()
            try { $actual = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ($approved.ContainsKey($entry.Key) -and $approved[$entry.Key] -ne $actual) {
                throw "Sample was modified. Review before distributing: $($entry.Key)"
            }
            if ($actual -ne (Get-FileHash -LiteralPath $entry.Value).Hash) { throw "Invalid archive entry $($entry.Key)" }
        }
    } finally { $zip.Dispose() }
    [IO.File]::Move($temp, $archive, $true)
} finally {
    if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
}

$hash = (Get-FileHash -LiteralPath $archive).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$archive.sha256" -Value "$hash  $name" -Encoding ascii
Write-Output "$archive ($((Get-Item -LiteralPath $archive).Length) bytes)"
Write-Output "SHA256 $hash"
