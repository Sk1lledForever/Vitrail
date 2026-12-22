# Builds Vitrail and publishes the version set in Vitrail.csproj on GitHub.
$ErrorActionPreference = 'Stop'
$env:GCM_INTERACTIVE = 'never'; $env:GIT_TERMINAL_PROMPT = '0' # fail instead of waiting for a sign-in window
Set-Location $PSScriptRoot
function Test-Exit($what) { if ($LASTEXITCODE -ne 0) { throw "Failed: $what" } }

$version = ([xml](Get-Content Vitrail.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$tag = "v$version"
if (git status --porcelain) { throw 'Some files are not committed to Git.' }
if (git tag --list $tag) { throw "Version $tag already exists: increase <Version> in Vitrail.csproj." }

$out = Join-Path $PSScriptRoot 'bin\release'
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o $out --nologo -v q
Test-Exit 'build'
$said = & "$out\Vitrail.exe" --version | Out-String
if ($said.Trim() -ne $version) { throw "The executable reports version '$($said.Trim())' instead of $version." }

git tag $tag; Test-Exit 'tag creation'
git push origin HEAD $tag; Test-Exit 'push to GitHub'
gh release create $tag "$out\Vitrail.exe" --verify-tag --title "Vitrail $version" --generate-notes; Test-Exit 'release'
