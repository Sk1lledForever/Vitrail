# Compile Vitrail et publie la version de Vitrail.csproj sur GitHub.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Test-Exit($what) { if ($LASTEXITCODE -ne 0) { throw "Echec : $what" } }

$version = ([xml](Get-Content Vitrail.csproj -Raw)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$tag = "v$version"
if (git status --porcelain) { throw 'Des fichiers ne sont pas enregistres dans Git.' }
if (git tag --list $tag) { throw "La version $tag existe deja : augmentez <Version> dans Vitrail.csproj." }

$out = Join-Path $PSScriptRoot 'bin\release'
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o $out --nologo -v q
Test-Exit 'compilation'
$said = & "$out\Vitrail.exe" --version | Out-String
if ($said.Trim() -ne $version) { throw "L'executable annonce la version '$($said.Trim())' au lieu de $version." }

git tag $tag; Test-Exit 'creation du tag'
git push origin HEAD $tag; Test-Exit 'envoi vers GitHub'
gh release create $tag "$out\Vitrail.exe" --verify-tag --title "Vitrail $version" --generate-notes; Test-Exit 'publication'
