# Publica uma versao nova no GitHub: .\publicar.ps1 1.0.1 "O que mudou"
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [Parameter(Mandatory)][string]$Notes)
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Invoke-Step([scriptblock]$Step) { & $Step; if ($LASTEXITCODE -ne 0) { throw "Falhou: $Step" } }

if (git tag --list "v$Version") { throw "A versao $Version ja existe." }
$project = Join-Path $PSScriptRoot 'MacBar.csproj'
$text = [IO.File]::ReadAllText($project) -replace '<Version>[^<]*</Version>', "<Version>$Version</Version>"
[IO.File]::WriteAllText($project, $text)

$out = Join-Path ([IO.Path]::GetTempPath()) "MacBar-$Version-$(Get-Random)"
New-Item -ItemType Directory "$out\app" | Out-Null
# OutDir a parte: a pasta bin fica travada enquanto o MacBar estiver aberto.
Invoke-Step { dotnet publish $project -c Release --no-self-contained -p:DebugType=none "-p:OutDir=$out/bin/" -o "$out\app" }
Remove-Item "$out\app\*.pdb" # simbolos de depuracao das bibliotecas: 100 MB sem uso
Compress-Archive "$out\app\*" "$out\MacBar.zip"
# E por este arquivo que o app descobre a versao nova.
$info = [ordered]@{ versao = $Version; notas = $Notes; sha256 = (Get-FileHash "$out\MacBar.zip" -Algorithm SHA256).Hash.ToLower() }
[IO.File]::WriteAllText("$out\versao.json", ($info | ConvertTo-Json))

# So o que ja esta no repositorio: arquivo novo precisa de um "git add" antes.
Invoke-Step { git add -u }
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) { Invoke-Step { git commit -m "Versao $Version" } }
Invoke-Step { git tag "v$Version" }
Invoke-Step { git push origin main "v$Version" }
[IO.File]::WriteAllText("$out\notas.md", $Notes)
Invoke-Step { gh release create "v$Version" "$out\MacBar.zip" "$out\versao.json" --verify-tag --title "MacBar $Version" --notes-file "$out\notas.md" }
