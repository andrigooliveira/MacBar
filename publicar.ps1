# Publica uma versao nova no GitHub: .\publicar.ps1 1.0.1 "O que mudou" "What changed"
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [Parameter(Mandatory)][string]$Notes, [string]$NotesEn)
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
# O mesmo projeto vira o Desinstalar.exe, que vai no pacote, e o instalador, que leva o pacote dentro.
$setup = Join-Path $PSScriptRoot 'instalador\Instalador.csproj'
Invoke-Step { dotnet build $setup -c Release "-p:Version=$Version" "-p:BaseIntermediateOutputPath=$out/obj1/" "-p:OutDir=$out/desinstalar/" }
Copy-Item "$out\desinstalar\Desinstalar.exe" "$out\app"
# O desinstalador so apaga o que estiver nesta lista.
$files = Get-ChildItem "$out\app" -Recurse -File | ForEach-Object { $_.FullName.Substring("$out\app\".Length) }
[IO.File]::WriteAllLines("$out\app\arquivos.txt", [string[]]$files)
Compress-Archive "$out\app\*" "$out\MacBar.zip"
Invoke-Step { dotnet build $setup -c Release "-p:Version=$Version" "-p:Pacote=$out\MacBar.zip" "-p:BaseIntermediateOutputPath=$out/obj2/" "-p:OutDir=$out/instalar/" }
# E por este arquivo que o app descobre a versao nova.
if (-not $NotesEn) { $NotesEn = $Notes } # quem usa em outra lingua le estas
$info = [ordered]@{ versao = $Version; notas = $Notes; notas_en = $NotesEn; sha256 = (Get-FileHash "$out\MacBar.zip" -Algorithm SHA256).Hash.ToLower() }
[IO.File]::WriteAllText("$out\versao.json", ($info | ConvertTo-Json))

# So o que ja esta no repositorio: arquivo novo precisa de um "git add" antes.
Invoke-Step { git add -u }
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) { Invoke-Step { git commit -m "Versao $Version" } }
Invoke-Step { git tag "v$Version" }
Invoke-Step { git push origin main "v$Version" }
[IO.File]::WriteAllText("$out\notas.md", $(if ($NotesEn -ne $Notes) { "$Notes`n`n---`n`n$NotesEn" } else { $Notes }))
Invoke-Step { gh release create "v$Version" "$out\instalar\MacBar-Instalador.exe" "$out\MacBar.zip" "$out\versao.json" --verify-tag --title "MacBar $Version" --notes-file "$out\notas.md" }
