# Gera BitLap (notebook) e BitLapPC (desktop), exe e zip em dist\, com o compilador C# que vem no Windows.
param([switch]$Autoteste)
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$r = $PSScriptRoot
[void](New-Item -ItemType Directory -Force "$r\dist")
$comum = '/nologo', '/target:winexe', '/optimize', '/codepage:65001', '/r:System.Management.dll', '/r:System.Web.Extensions.dll', "/resource:$r\coleta.ps1,coleta.ps1"
$fontes = "$r\app.cs", "$r\midia.cs", "$r\laudo.cs" # no csc, o /out precisa vir antes dos fontes
$pc = $fontes + "$r\motor.cs", "$r\pc.cs"
if ($Autoteste) {
    & $csc $comum '/define:AUTOTESTE' "/out:$r\dist\Autoteste.exe" $fontes "$r\autoteste.cs"; if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
    & $csc $comum /platform:x64 '/define:DESKTOP;AUTOTESTE' "/out:$r\dist\AutotestePC.exe" $pc "$r\autoteste_pc.cs"; if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
    return
}
& $csc $comum "/out:$r\dist\BitLap.exe" $fontes; if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
& $csc $comum /platform:x64 '/define:DESKTOP' "/out:$r\dist\BitLapPC.exe" $pc; if ($LASTEXITCODE) { throw 'Falha ao compilar.' }
foreach ($n in 'BitLap', 'BitLapPC') { Compress-Archive "$r\dist\$n.exe" "$r\dist\$n.zip" -Force }
