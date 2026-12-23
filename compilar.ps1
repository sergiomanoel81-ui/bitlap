# Gera dist\TesteNotebook.exe com o compilador C# que vem no Windows.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
[void](New-Item -ItemType Directory -Force "$PSScriptRoot\dist")
& $csc /nologo /target:exe /optimize /codepage:65001 "/out:$PSScriptRoot\dist\TesteNotebook.exe" "/resource:$PSScriptRoot\coleta.ps1,coleta.ps1" "/resource:$PSScriptRoot\teste.html,teste.html" "$PSScriptRoot\lancador.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
Compress-Archive "$PSScriptRoot\dist\TesteNotebook.exe" "$PSScriptRoot\dist\TesteNotebook.zip" -Force
