# Diagnóstico de notebook usado. Só lê informações: não instala nada, não altera configurações e não envia dados.
param(
    [int]$SegundosEstresse = 60,
    [string]$PastaSaida = (Join-Path $PSScriptRoot 'resultados'),
    [switch]$Interface,   # usado pelo BitLap.exe: devolve cada item como JSON
    [switch]$Desktop,     # versão para PC: sem bateria, e os testes de carga ficam no programa
    [switch]$NaoAbrir
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
if ($Interface) { [Console]::OutputEncoding = New-Object Text.UTF8Encoding $false; (Get-Process -Id $PID).PriorityClass = 'BelowNormal' }
function Write-Fase($n, $t) { if ($Interface) { [Console]::Out.WriteLine("##$t") } else { Write-Host "`n[$n/6] $t" -ForegroundColor Cyan } }
$itens = New-Object System.Collections.ArrayList
$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)

function Add-Item2($grupo, $nome, $valor, $status = 'info', $dica = '') {
    $item = [ordered]@{ grupo = $grupo; nome = $nome; valor = "$valor"; status = $status; dica = "$dica" }
    [void]$itens.Add($item)
    if ($Interface) { [Console]::Out.WriteLine('@@' + ($item | ConvertTo-Json -Compress)); return }
    $cor = @{ ok = 'Green'; alerta = 'Yellow'; falha = 'Red'; info = 'Gray' }[$status]
    Write-Host ("  [{0,-6}] {1}: {2}" -f $status.ToUpper(), $nome, $valor) -ForegroundColor $cor
}
# Executa um bloco; se falhar, registra "não foi possível ler" em vez de parar tudo.
function Invoke-Teste($grupo, $nome, [scriptblock]$bloco) {
    try { . $bloco }
    catch {
        $motivo = if ($admin) { $_.Exception.Message } else { 'Pode exigir administrador. ' + $_.Exception.Message }
        Add-Item2 $grupo $nome 'Não foi possível ler' 'info' $motivo
    }
}

Write-Host "`n=== TESTE DE NOTEBOOK ===" -ForegroundColor Cyan
if (-not $admin) { Write-Host 'Sem administrador: alguns testes (saúde do SSD, senha da BIOS) ficarão incompletos.' -ForegroundColor Yellow }

Write-Fase 1 "Identificação"
$serial = 'desconhecido'; $modelo = ''
Invoke-Teste 'Identificação' 'Modelo' {
    $cs = Get-CimInstance Win32_ComputerSystem
    $bios = Get-CimInstance Win32_BIOS
    $script:serial = "$($bios.SerialNumber)".Trim()
    $script:modelo = "$($cs.Manufacturer) $($cs.Model)"
    if ($Desktop) {
        $pm = Get-CimInstance Win32_BaseBoard
        $script:modelo = "PC com placa-mãe $($pm.Manufacturer) $($pm.Product)"
        if ($serial -match '^$|O\.E\.M|Default|System Serial|^0+$') { $script:serial = "$($pm.SerialNumber)".Trim() }
    }
    Add-Item2 'Identificação' 'Modelo' $modelo
    if ($Desktop) { Add-Item2 'Identificação' 'Número de série da placa-mãe' "$($pm.SerialNumber)".Trim() }
    else { Add-Item2 'Identificação' 'Número de série' $serial 'info' 'Compare com a etiqueta embaixo do notebook e com a nota fiscal. Consulte a garantia no site de suporte da HP.' }
    Add-Item2 'Identificação' 'BIOS' "$($bios.SMBIOSBIOSVersion) ($($bios.ReleaseDate.ToString('dd/MM/yyyy')))"
}
Invoke-Teste 'Identificação' 'Processador' {
    $cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
    $script:clockBase = $cpu.MaxClockSpeed
    Add-Item2 'Identificação' 'Processador' "$($cpu.Name.Trim()) - $($cpu.NumberOfCores) núcleos / $($cpu.NumberOfLogicalProcessors) threads"
}
Invoke-Teste 'Identificação' 'Memória RAM' {
    $pentes = @(Get-CimInstance Win32_PhysicalMemory)
    $gb = [math]::Round(($pentes | Measure-Object Capacity -Sum).Sum / 1GB)
    $det = ($pentes | ForEach-Object { "$([math]::Round($_.Capacity/1GB)) GB $("$($_.Manufacturer)".Trim()) $($_.ConfiguredClockSpeed) MT/s" }) -join ' + '
    $slots = (Get-CimInstance Win32_PhysicalMemoryArray | Measure-Object MemoryDevices -Sum).Sum
    Add-Item2 'Identificação' 'Memória RAM' "$gb GB ($det)" 'info' "$($pentes.Count) de $slots slot(s) em uso, segundo a BIOS."
    if ($Desktop) {
        $vel = ($pentes | Measure-Object ConfiguredClockSpeed -Minimum).Minimum; $nom = ($pentes | Measure-Object Speed -Maximum).Maximum
        Add-Item2 'Identificação' 'Pentes de memória' "$($pentes.Count) pente(s)" $(if ($pentes.Count -ge 2) { 'ok' } else { 'alerta' }) $(if ($pentes.Count -ge 2) { 'Com dois pentes a memória trabalha em dual channel.' } else { 'Com um pente só, o processador perde desempenho em jogos. Dá para somar outro igual depois.' })
        Add-Item2 'Identificação' 'Velocidade da memória' "$vel MT/s" $(if ($vel -lt $nom -or $vel -le 2666) { 'alerta' } else { 'ok' }) 'Em um Ryzen 5600 o ideal é 3200 ou mais. Se estiver em 2133, 2400 ou 2666, costuma faltar só ligar o XMP na BIOS.'
    }
}
Invoke-Teste 'Identificação' 'Vídeo' {
    Add-Item2 'Identificação' 'Vídeo' ((Get-CimInstance Win32_VideoController | ForEach-Object { "$($_.Name) $($_.CurrentHorizontalResolution)x$($_.CurrentVerticalResolution)" }) -join '; ')
}

Write-Fase 2 "SSD e bateria"
Invoke-Teste 'SSD' 'Disco' {
    $discos = @(Get-PhysicalDisk | Where-Object { $_.BusType -ne 'USB' })
    foreach ($d in $discos) {
        $sSaude = if ($d.HealthStatus -eq 'Healthy') { 'ok' } else { 'falha' }
        Add-Item2 'SSD' "Disco $($d.FriendlyName)" "$([math]::Round($d.Size/1e9)) GB, $($d.MediaType), $($d.BusType), saúde: $($d.HealthStatus)" $sSaude
        if ($d.MediaType -eq 'HDD') { Add-Item2 'SSD' 'Tipo de disco' 'HDD, não SSD' 'falha' }
        try {
            $r = $d | Get-StorageReliabilityCounter
            if ($null -ne $r.Wear) { Add-Item2 'SSD' 'Desgaste' "$($r.Wear)% da vida útil consumida" $(if ($r.Wear -lt 30) { 'ok' } elseif ($r.Wear -lt 70) { 'alerta' } else { 'falha' }) }
            if ($r.PowerOnHours) { Add-Item2 'SSD' 'Horas ligado' "$($r.PowerOnHours) h" $(if ($r.PowerOnHours -lt 5000) { 'ok' } else { 'alerta' }) '"Pouco utilizado" combina com poucas horas; 2.000 h equivalem a cerca de 1 ano de expediente.' }
            if ($r.Temperature) { Add-Item2 'SSD' 'Temperatura do SSD' "$($r.Temperature) °C" $(if ($r.Temperature -lt 65) { 'ok' } else { 'alerta' }) }
            $e = [long]$r.ReadErrorsUncorrected + [long]$r.WriteErrorsUncorrected
            if ($e -gt 0) { Add-Item2 'SSD' 'Erros não corrigidos' $e 'falha' }
        } catch { Add-Item2 'SSD' 'Desgaste e horas de uso' 'Não foi possível ler' 'info' 'Requer administrador.' }
    }
}
if ($admin) {
    Invoke-Teste 'SSD' 'Velocidade' {
        Write-Host '  Medindo velocidade de leitura...'
        $saida = (& winsat.exe disk -seq -read -drive $env:SystemDrive.TrimEnd(':') 2>&1 | Out-String)
        if ($saida -match '([\d.,]+)\s*MB/s') {
            $v = [double]($Matches[1] -replace ',', '.')
            Add-Item2 'SSD' 'Leitura sequencial' "$([math]::Round($v)) MB/s" $(if ($v -gt 1000) { 'ok' } else { 'alerta' }) 'Um SSD NVMe saudável costuma passar de 1.000 MB/s.'
        } else { throw 'O WinSAT não devolveu resultado.' }
    }
}
if (-not $Desktop) { Invoke-Teste 'Bateria' 'Bateria' {
    $xmlPath = Join-Path $env:TEMP "bateria_$PID.xml"
    & powercfg.exe /batteryreport /xml /output $xmlPath | Out-Null
    [xml]$x = Get-Content $xmlPath -Encoding UTF8
    Remove-Item $xmlPath
    $bats = @($x.BatteryReport.Batteries.Battery | Where-Object { $_ })
    if (-not $bats) { Add-Item2 'Bateria' 'Bateria' 'Nenhuma bateria detectada' 'falha' }
    foreach ($b in $bats) {
        $proj = [double]$b.DesignCapacity; $cheia = [double]$b.FullChargeCapacity
        if ($proj -gt 0) {
            $s = [math]::Round(100 * $cheia / $proj)
            Add-Item2 'Bateria' 'Saúde da bateria' "$s% ($([math]::Round($cheia/1000,1)) de $([math]::Round($proj/1000,1)) Wh)" $(if ($s -ge 80) { 'ok' } elseif ($s -ge 60) { 'alerta' } else { 'falha' }) 'Abaixo de 80%, peça desconto; abaixo de 60%, conte com a troca da bateria.'
        } else { Add-Item2 'Bateria' 'Saúde da bateria' 'Capacidade não informada' 'alerta' }
        if ([int]$b.CycleCount -gt 0) { Add-Item2 'Bateria' 'Ciclos de carga' $b.CycleCount $(if ([int]$b.CycleCount -lt 500) { 'ok' } else { 'alerta' }) }
    }
} }

Write-Fase 3 "Bloqueios e procedência"
Invoke-Teste 'Procedência' 'Vínculo com empresa' {
    $ds = (& dsregcmd.exe /status | Out-String)
    $v = @()
    if ($ds -match 'AzureAdJoined\s*:\s*YES') { $v += 'Entra ID (Azure AD)' }
    if ($ds -match 'DomainJoined\s*:\s*YES') { $v += 'domínio' }
    if ($ds -match 'MdmUrl\s*:\s*http') { $v += 'gerenciamento remoto (MDM)' }
    $ap = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Provisioning\Diagnostics\Autopilot' -ErrorAction SilentlyContinue
    if ($ap.CloudAssignedTenantDomain) { $v += "Autopilot: $($ap.CloudAssignedTenantDomain)" }
    if ($v) { Add-Item2 'Procedência' 'Vínculo com empresa' ($v -join ', ') 'falha' 'O computador está registrado em uma empresa e pode ser bloqueado depois da formatação. Não compre sem a liberação e a nota fiscal.' }
    else { Add-Item2 'Procedência' 'Vínculo com empresa' 'Nenhum detectado neste Windows' 'ok' 'O registro no Autopilot pode só aparecer após restaurar o Windows com internet. Se der, faça isso antes de pagar.' }
}
Invoke-Teste 'Procedência' 'Rastreador corporativo' {
    $a = @(Get-Service -Name rpcnet, rpcnetp, ctes -ErrorAction SilentlyContinue)
    if ($a) { Add-Item2 'Procedência' 'Rastreador Absolute/Computrace' 'Serviço encontrado' 'falha' 'Pode permitir bloqueio remoto pela empresa dona do equipamento.' }
    else { Add-Item2 'Procedência' 'Rastreador Absolute/Computrace' 'Serviço não encontrado' 'ok' 'Confira também na BIOS (F10), em Security, se o Absolute está inativo.' }
}
if (-not $Desktop) { Invoke-Teste 'Procedência' 'Senha da BIOS' {
    $p = @(Get-CimInstance -Namespace root/HP/InstrumentedBIOS -ClassName HP_BIOSPassword)
    if (-not $p) { throw 'A BIOS não informou.' }
    $def = @($p | Where-Object { $_.IsSet -eq 1 })
    if ($def) { Add-Item2 'Procedência' 'Senha da BIOS' "DEFINIDA: $($def.Name -join ', ')" 'falha' 'Exija a remoção antes de pagar: não há forma simples de tirar depois.' }
    else { Add-Item2 'Procedência' 'Senha da BIOS' 'Não definida' 'ok' }
} }
Invoke-Teste 'Procedência' 'Ativação do Windows' {
    $l = Get-CimInstance SoftwareLicensingProduct -Filter "ApplicationID='55c92734-d682-4d71-983e-d6ec3f16059f' AND PartialProductKey IS NOT NULL" | Select-Object -First 1
    $so = Get-CimInstance Win32_OperatingSystem
    $st = 'ok'; $dica = ''
    if ($l.LicenseStatus -ne 1) { $st = 'alerta'; $dica = 'O Windows não está ativado.' }
    elseif ($l.Description -match 'KMSCLIENT') { $st = 'alerta'; $dica = 'Ativação por volume (KMS): é licença de empresa ou ativador pirata.' }
    Add-Item2 'Procedência' 'Windows' "$($so.Caption), ativado: $(if ($l.LicenseStatus -eq 1) {'sim'} else {'não'})" $st $dica
    Add-Item2 'Procedência' 'Windows instalado em' $so.InstallDate.ToString('dd/MM/yyyy')
}

Write-Fase 4 "Dispositivos e histórico de falhas"
Invoke-Teste 'Sistema' 'Dispositivos' {
    # 22 = desativado, 45 = desconectado: não indicam defeito
    $ruins = @(Get-CimInstance Win32_PnPEntity | Where-Object { $_.ConfigManagerErrorCode -notin 0, 22, 45 -and $null -ne $_.ConfigManagerErrorCode })
    if ($ruins) { Add-Item2 'Sistema' 'Dispositivos com erro' (($ruins | ForEach-Object { "$($_.Name) (código $($_.ConfigManagerErrorCode))" }) -join '; ') 'alerta' 'Pode ser só driver faltando; confira no Gerenciador de Dispositivos.' }
    else { Add-Item2 'Sistema' 'Dispositivos com erro' 'Nenhum' 'ok' }
}
Invoke-Teste 'Sistema' 'Rede' {
    $n = @(Get-NetAdapter -Physical)
    $wifi = @($n | Where-Object { $_.PhysicalMediaType -match '802.11' })
    Add-Item2 'Sistema' 'Wi-Fi' $(if ($wifi) { "$($wifi[0].InterfaceDescription) ($($wifi[0].Status))" } else { 'Não detectado' }) $(if ($wifi) { 'ok' } elseif ($Desktop) { 'info' } else { 'falha' }) 'Conecte ao hotspot do celular para testar de verdade.'
    $bt = @(Get-PnpDevice -Class Bluetooth -ErrorAction SilentlyContinue | Where-Object Status -eq 'OK')
    Add-Item2 'Sistema' 'Bluetooth' $(if ($bt) { 'Detectado' } else { 'Não detectado' }) $(if ($bt) { 'ok' } elseif ($Desktop) { 'info' } else { 'alerta' })
}
function Get-Eventos($filtro) { @(Get-WinEvent -FilterHashtable $filtro -ErrorAction SilentlyContinue).Count }
Invoke-Teste 'Sistema' 'Histórico de falhas' {
    $desde = (Get-Date).AddDays(-90)
    $whea = Get-Eventos @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WHEA-Logger'; Level = 1, 2, 3; StartTime = $desde }
    $bsod = Get-Eventos @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-WER-SystemErrorReporting'; Id = 1001; StartTime = $desde }
    $kp = Get-Eventos @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-Kernel-Power'; Id = 41; StartTime = $desde }
    Add-Item2 'Sistema' 'Erros de hardware (90 dias)' $whea $(if ($whea) { 'alerta' } else { 'ok' })
    Add-Item2 'Sistema' 'Telas azuis (90 dias)' $bsod $(if ($bsod) { 'alerta' } else { 'ok' })
    $ult = if ($kp) { ', último em ' + (Get-WinEvent -FilterHashtable @{ LogName = 'System'; ProviderName = 'Microsoft-Windows-Kernel-Power'; Id = 41; StartTime = $desde } -MaxEvents 1).TimeCreated.ToString('dd/MM/yyyy HH:mm') } else { '' }
    Add-Item2 'Sistema' 'Desligamentos inesperados (90 dias)' "$kp$ult" $(if ($kp -gt 2) { 'alerta' } else { 'ok' }) 'Se o Windows foi reinstalado há pouco, o histórico foi apagado e zero não prova nada.'
    if ($Desktop) {
        $vid = @(Get-WinEvent -LogName System -FilterXPath "*[System[((Provider[@Name='Display'] and EventID=4101) or (Provider[@Name='nvlddmkm'] and (Level=1 or Level=2))) and TimeCreated[@SystemTime>='$($desde.ToUniversalTime().ToString('yyyy-MM-ddTHH:mm:ss.000Z'))']]]" -ErrorAction SilentlyContinue).Count
        Add-Item2 'Sistema' 'Travamentos do vídeo (90 dias)' $vid $(if ($vid) { 'alerta' } else { 'ok' }) 'O driver de vídeo parou de responder. Vários seguidos sugerem defeito na placa ou na fonte.'
    }
}
if ($Desktop) { [Console]::Out.WriteLine('##fim'); return }

Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Threading;
public static class Estresse {
    static volatile bool parar; static int erros; static List<Thread> ts;
    static double Conta() { double s = 0; for (int i = 1; i < 2000000; i++) s += Math.Sqrt(i) * Math.Sin(i); return s; }
    public static void Iniciar() {
        parar = false; erros = 0; ts = new List<Thread>(); double certo = Conta();
        for (int n = 0; n < Environment.ProcessorCount; n++) {
            Thread t = new Thread(delegate() { while (!parar) if (Conta() != certo) Interlocked.Increment(ref erros); });
            t.IsBackground = true; t.Priority = ThreadPriority.BelowNormal; t.Start(); ts.Add(t);
        }
    }
    public static int Parar() { parar = true; foreach (Thread t in ts) t.Join(); return erros; }
    // Devolve { MB testados, erros }
    public static long[] Ram(long mb) {
        List<ulong[]> blocos = new List<ulong[]>(); int n = 64 * 1024 * 1024 / 8;
        try { for (long i = 0; i < mb / 64; i++) blocos.Add(new ulong[n]); } catch (OutOfMemoryException) { }
        long err = 0; ulong[] padroes = { 0xAAAAAAAAAAAAAAAAUL, 0x5555555555555555UL, 0x9E3779B97F4A7C15UL };
        foreach (ulong p in padroes) {
            for (int b = 0; b < blocos.Count; b++) { ulong[] a = blocos[b]; for (int i = 0; i < n; i++) a[i] = p ^ (ulong)(i + b); }
            for (int b = 0; b < blocos.Count; b++) { ulong[] a = blocos[b]; for (int i = 0; i < n; i++) if (a[i] != (p ^ (ulong)(i + b))) err++; }
        }
        return new long[] { blocos.Count * 64L, err };
    }
}
'@

Write-Fase 5 "Memória RAM (até 1 minuto)"
Invoke-Teste 'Estresse' 'Teste de RAM' {
    $livre = (Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1KB
    $r = [Estresse]::Ram([long][math]::Min($livre * 0.6, 8192))
    [GC]::Collect()
    Add-Item2 'Estresse' 'Teste de RAM' "$($r[0]) MB testados, $($r[1]) erro(s)" $(if ($r[1] -gt 0) { 'falha' } elseif ($r[0] -eq 0) { 'alerta' } else { 'ok' }) 'Teste rápido, só da memória livre. Para um teste completo use o Diagnóstico de Memória do Windows (mdsched).'
}

Write-Fase 6 "Estresse do processador ($SegundosEstresse s). Ouça a ventoinha e sinta o calor."
Invoke-Teste 'Estresse' 'Estresse do processador' {
    $perf = @(); $temps = @(); $erros = 0
    [Estresse]::Iniciar()
    try {
        $fim = (Get-Date).AddSeconds($SegundosEstresse)
        while ((Get-Date) -lt $fim) {
            Start-Sleep -Seconds 2
            try { $perf += [double](Get-CimInstance Win32_PerfFormattedData_Counters_ProcessorInformation -Filter "Name='_Total'").PercentProcessorPerformance } catch {}
            try { $temps += (Get-CimInstance -Namespace root/wmi -ClassName MSAcpi_ThermalZoneTemperature | ForEach-Object { $_.CurrentTemperature / 10 - 273.15 } | Measure-Object -Maximum).Maximum } catch {}
            $rest = [math]::Max(0, [int]($fim - (Get-Date)).TotalSeconds)
            Write-Host "`r  Restam $rest s   " -NoNewline
        }
    } finally { $erros = [Estresse]::Parar(); Write-Host '' }
    Add-Item2 'Estresse' 'Estabilidade do processador' "$SegundosEstresse s em 100%, $erros erro(s) de cálculo" $(if ($erros) { 'falha' } else { 'ok' })
    if ($perf.Count -ge 2) {
        $q = [math]::Max(1, [int]($perf.Count / 4))
        $ini = ($perf | Select-Object -First $q | Measure-Object -Average).Average
        $final = ($perf | Select-Object -Last $q | Measure-Object -Average).Average
        Add-Item2 'Estresse' 'Velocidade sob carga' "$([math]::Round($clockBase*$ini/100000,1)) GHz no início, $([math]::Round($clockBase*$final/100000,1)) GHz no fim" $(if ($final -lt 70) { 'alerta' } else { 'ok' }) 'Uma queda moderada é normal. Queda abaixo da velocidade base sugere superaquecimento, ou uso sem o carregador.'
    }
    if ($temps) {
        $t = [math]::Round(($temps | Measure-Object -Maximum).Maximum)
        Add-Item2 'Estresse' 'Temperatura máxima (sensor ACPI)' "$t °C" $(if ($t -ge 98) { 'alerta' } else { 'info' }) 'Este sensor nem sempre reflete o processador; use apenas como indício.'
    }
}

if ($Interface) { [Console]::Out.WriteLine('##fim'); return }

$dados = [ordered]@{ data = (Get-Date).ToString('dd/MM/yyyy HH:mm'); modelo = $modelo; serial = $serial; admin = $admin; itens = $itens }
$json = ($dados | ConvertTo-Json -Depth 5).Replace('</', '<\/')
$html = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'teste.html'), [Text.Encoding]::UTF8).Replace('/*DADOS*/null', $json)
$nome = 'teste_' + ($serial -replace '[^\w-]', '_') + '_' + (Get-Date -Format 'yyyyMMdd_HHmm') + '.html'
try {
    $pasta = $PastaSaida
    [void][IO.Directory]::CreateDirectory($pasta)
    $destino = Join-Path $pasta $nome
    [IO.File]::WriteAllText($destino, $html, (New-Object Text.UTF8Encoding $true))
} catch {
    $destino = Join-Path $env:TEMP $nome   # pendrive protegido ou cheio
    [IO.File]::WriteAllText($destino, $html, (New-Object Text.UTF8Encoding $true))
}
Write-Host "`nPronto: $destino" -ForegroundColor Green
if (-not $NaoAbrir) {
    Write-Host 'Abrindo os testes interativos no navegador...'
    & explorer.exe $destino
}
