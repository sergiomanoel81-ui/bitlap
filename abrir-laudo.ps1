# Abre um laudo .bitlap no PC do comprador e acusa se ele foi alterado. Só funciona com a chave privada, que fica fora do repositório.
#   abrir-laudo.ps1 arquivo.bitlap [-Codigo ABC123] [-Comparar outro.bitlap]
#   abrir-laudo.ps1 -CriarChave      gera a chave deste usuário e grava a parte pública em laudo.cs
param([string]$Arquivo, [string]$Codigo, [string]$Comparar, [switch]$CriarChave, [string]$PastaChave = (Join-Path $env:USERPROFILE '.bitlap'))
$ErrorActionPreference = 'Stop'
try { Add-Type -AssemblyName System.Security } catch { }
$chave = Join-Path $PastaChave 'chave-privada.bin'

if ($CriarChave) {
    if (Test-Path $chave) { throw "Já existe uma chave em $chave. Trocar a chave impede abrir laudos antigos; mova o arquivo antes se for isso mesmo." }
    [void](New-Item -ItemType Directory -Force $PastaChave)
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider 3072; $rsa.PersistKeyInCsp = $false
    $prot = [Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes($rsa.ToXmlString($true)), $null, 'CurrentUser')
    [IO.File]::WriteAllBytes($chave, $prot)
    $cs = Join-Path $PSScriptRoot 'laudo.cs'; $t = [IO.File]::ReadAllText($cs)
    $t = [regex]::Replace($t, '(const string Publica = ")[^"]*(";)', { param($m) $m.Groups[1].Value + $rsa.ToXmlString($false) + $m.Groups[2].Value })
    [IO.File]::WriteAllText($cs, $t, (New-Object Text.UTF8Encoding $false)); "Chave criada em $chave (só abre neste usuário do Windows)."; return
}

function Test-Igual([byte[]]$a, [byte[]]$b) { if ($a.Length -ne $b.Length) { return $false }; $d = 0; for ($i = 0; $i -lt $a.Length; $i++) { $d = $d -bor ($a[$i] -bxor $b[$i]) }; $d -eq 0 }
function Read-Laudo([string]$caminho) {
    $b = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $caminho).ProviderPath)
    if ($b.Length -gt 20MB) { throw 'Arquivo grande demais para ser um laudo.' }
    if ($b.Length -lt 100 -or [Text.Encoding]::ASCII.GetString($b, 0, 8) -ne 'BITLAP01') { throw 'ALTERADO OU INVÁLIDO: não é um laudo do BitLap.' }
    $n = $b[8] * 256 + $b[9]; $pc = 10 + $n + 16; $fim = $b.Length - 32
    if ($fim -le $pc) { throw 'ALTERADO OU INVÁLIDO: arquivo cortado.' }
    if (-not (Test-Path $chave)) { throw "A chave privada não está em $chave. Este laudo só abre no PC do comprador." }
    $rsa = New-Object Security.Cryptography.RSACryptoServiceProvider; $rsa.PersistKeyInCsp = $false
    $rsa.FromXmlString([Text.Encoding]::UTF8.GetString([Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($chave), $null, 'CurrentUser')))
    try { $ks = $rsa.Decrypt([byte[]]$b[10..(9 + $n)], $true) } catch { throw 'ALTERADO OU INVÁLIDO: o cabeçalho não abre com a sua chave.' }
    $corpo = New-Object byte[] $fim; [Array]::Copy($b, $corpo, $fim); $selo = New-Object byte[] 32; [Array]::Copy($b, $fim, $selo, 0, 32)
    $h = New-Object Security.Cryptography.HMACSHA256 (, [byte[]]$ks[32..63])
    if (-not (Test-Igual $h.ComputeHash($corpo) $selo)) { throw 'ALTERADO: o conteúdo foi modificado depois de gerado. Não confie neste arquivo.' }
    $aes = [Security.Cryptography.Aes]::Create(); $aes.Key = [byte[]]$ks[0..31]; $aes.IV = [byte[]]$b[(10 + $n)..($pc - 1)]
    $claro = $aes.CreateDecryptor().TransformFinalBlock($b, $pc, $fim - $pc)
    $gz = New-Object IO.Compression.GZipStream (New-Object IO.MemoryStream (, $claro)), ([IO.Compression.CompressionMode]::Decompress)
    (New-Object IO.StreamReader $gz, ([Text.Encoding]::UTF8)).ReadToEnd() | ConvertFrom-Json
}
# O texto vem do PC de outra pessoa: tira caracteres de controle antes de mostrar.
function L($t) { ("$t" -replace '[\x00-\x1F\x7F-\x9F\u200B-\u200F\u202A-\u202E\u2066-\u2069]', ' ').Trim() }

$d = Read-Laudo $Arquivo
'=== SELO: ÍNTEGRO, não foi editado depois de gerado ==='
"Programa: $(L $d.programa)   Gerado: $(L $d.gerado)   Aberto (UTC): $(L $d.abertoUtc)   PC ligado há $(L $d.ligadoHaMin) min   Administrador: $(L $d.administrador)"
if ($Codigo) { if ("$($d.codigo)".Trim() -eq $Codigo) { 'Código do comprador: CONFERE' } else { "Código do comprador: NÃO CONFERE (veio '$(L $d.codigo)')" } } else { "Código do comprador informado: '$(L $d.codigo)'" }
try {
    $of = (Invoke-RestMethod 'https://api.github.com/repos/sergiomanoel81-ui/bitlap/releases' -TimeoutSec 15) | ForEach-Object { $_ } | ForEach-Object { $v = $_.tag_name; $_.assets | Where-Object { $_.digest -eq "sha256:$($d.sha256)" } | ForEach-Object { "$($_.name) $v" } }
    if ($of) { "Programa usado: oficial ($($of -join ', '))" } else { 'Programa usado: NÃO BATE com nenhuma versão publicada' }
} catch { 'Programa usado: não deu para conferir com o GitHub agora' }
"`n--- TESTES"; $d.testes | ForEach-Object { "[$(L $_.situacao)] $(L $_.nome)$(if ($_.defeitoMarcado) { ' (defeito marcado)' }): $(L $_.detalhe)" }
"`n--- O QUE ACONTECEU"; $d.historico | ForEach-Object { L $_ }
"`n--- HARDWARE"; $d.hardware | ForEach-Object { "[$(L $_.status)] $(L $_.nome): $(L $_.valor)" }
"`n--- PEÇAS"; $d.pecas.PSObject.Properties | ForEach-Object { "$(L $_.Name): $((@($_.Value) | ForEach-Object { L $_ }) -join ' | ')" }
if ($d.leituras) {
    "`n--- LEITURAS DO ÚLTIMO TESTE PESADO (por etapa; -1 = não informado)"
    $d.leituras | Group-Object { $_[0] } | ForEach-Object { $g = $_.Group; $m = { param($i) $s = $g | ForEach-Object { [double]$_[$i] } | Measure-Object -Average -Maximum; "média $([math]::Round($s.Average)) máx. $([math]::Round($s.Maximum))" }; "etapa $(L $_.Name): $($g.Count) leituras; °C $(& $m 1); W $(& $m 2); MHz $(& $m 3); ventoinha % $(& $m 4); uso % $(& $m 5)" }
}
if ($Comparar) {
    "`n--- COMPARAÇÃO DAS PEÇAS"; $o = Read-Laudo $Comparar
    foreach ($p in $d.pecas.PSObject.Properties) { $x = (@($p.Value) -join '|'); $y = (@($o.pecas.($p.Name)) -join '|'); "$(if ($x -eq $y) { 'IGUAL    ' } else { 'DIFERENTE' }) $(L $p.Name)" }
}
