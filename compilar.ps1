# Gera dist\TesteNotebook.exe e .zip com o compilador C# que vem no Windows.
param([switch]$Autoteste)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
[void](New-Item -ItemType Directory -Force "$PSScriptRoot\dist")
$saida = if ($Autoteste) { "$PSScriptRoot\dist\Autoteste.exe" } else { "$PSScriptRoot\dist\TesteNotebook.exe" }
$extra = if ($Autoteste) { '/define:AUTOTESTE', "$PSScriptRoot\autoteste.cs" } else { @() }
& $csc /nologo /target:winexe /optimize /codepage:65001 /r:System.Management.dll /r:System.Web.Extensions.dll "/out:$saida" "/resource:$PSScriptRoot\coleta.ps1,coleta.ps1" "$PSScriptRoot\app.cs" "$PSScriptRoot\midia.cs" $extra
if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
if (-not $Autoteste) { Compress-Archive $saida "$PSScriptRoot\dist\TesteNotebook.zip" -Force }