// Páginas da versão para PC desktop (compilar.ps1 gera BitLapPC.exe).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// ---------- Placa de vídeo: qual é e se é verdadeira ----------
class PagPlaca : Pagina {
    readonly Label nome = Ui.Rotulo("Lendo a placa...", 20, true, Ui.Azul), veredito = Ui.Rotulo("", 12, true, Ui.Sub);
    readonly ListView lista = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.FixedSingle };
    bool leu;
    public PagPlaca() : base("Placa de vídeo", "O que está instalado de verdade neste PC, lido direto da placa.") {
        FlowLayoutPanel t = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Ui.S(96), FlowDirection = FlowDirection.TopDown, WrapContents = false }; t.Controls.Add(nome); t.Controls.Add(veredito);
        lista.Font = Ui.F(11.5f, false); lista.Columns.Add("Item"); lista.Columns.Add("Valor"); lista.Resize += delegate { int w = lista.ClientSize.Width - SystemInformation.VerticalScrollBarWidth; lista.Columns[0].Width = w * 28 / 100; lista.Columns[1].Width = w * 72 / 100; };
        lista.SmallImageList = new ImageList { ImageSize = new Size(1, Ui.S(28)) }; // só para dar altura às linhas
        Controls.Add(lista); Controls.Add(t);
    }
    public override void Entrar() { if (leu) return; leu = true; new Thread(Ler) { IsBackground = true }.Start(); }
    static string Fabricante(string pnp) {
        int i = pnp.IndexOf("SUBSYS_", StringComparison.OrdinalIgnoreCase); if (i < 0 || pnp.Length < i + 15) return ""; string c = pnp.Substring(i + 11, 4).ToUpperInvariant();
        Dictionary<string, string> d = new Dictionary<string, string> { { "1462", "MSI" }, { "1043", "ASUS" }, { "1458", "Gigabyte" }, { "10DE", "NVIDIA" }, { "1002", "AMD" }, { "1849", "ASRock" }, { "19DA", "Zotac" }, { "3842", "EVGA" }, { "196E", "PNY" }, { "1569", "Palit" }, { "10B0", "Gainward" }, { "1DA2", "Sapphire" }, { "148C", "PowerColor" }, { "1682", "XFX" }, { "1B4C", "Galax/KFA2" }, { "7377", "Colorful" }, { "17AA", "Lenovo" }, { "1028", "Dell" }, { "103C", "HP" } };
        string n; return d.TryGetValue(c, out n) ? n : "código " + c;
    }
    static ulong Vram(string pnp) {
        try {
            string drv = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\" + pnp, "Driver", null) as string; if (drv == null) return 0;
            object v = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Class\" + drv, "HardwareInformation.qwMemorySize", null); return v == null ? 0 : Convert.ToUInt64(v);
        } catch (Exception) { return 0; }
    }
    void Ler() {
        List<string[]> l = new List<string[]>(); string titulo = "Nenhuma placa de vídeo encontrada", ver = ""; Estado e = Estado.Atencao;
        try {
            Sensores.Abrir(); List<string[]> placas = new List<string[]>();
            using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT Name,PNPDeviceID,DriverVersion,DriverDate FROM Win32_VideoController")) foreach (ManagementObject o in q.Get()) { string pnp = Convert.ToString(o["PNPDeviceID"]); if (pnp.StartsWith("PCI\\")) placas.Add(new[] { Convert.ToString(o["Name"]), pnp.ToUpperInvariant(), Convert.ToString(o["DriverVersion"]), Convert.ToString(o["DriverDate"]) }); }
            string[] p = placas.FirstOrDefault(x => x[1].Contains("VEN_10DE")) ?? placas.OrderByDescending(x => Vram(x[1])).FirstOrDefault();
            if (p != null) {
                bool nv = p[1].Contains("VEN_10DE"); string chip = p[1].Substring(p[1].IndexOf("DEV_") + 4, 4); titulo = nv && Sensores.Nome != "" ? Sensores.Nome : p[0]; ulong mem = nv && Sensores.MemTotal > 0 ? Sensores.MemTotal : Vram(p[1]);
                l.Add(new[] { "Marca da placa", Fabricante(p[1]) }); l.Add(new[] { "Memória de vídeo", mem > 0 ? Math.Round(mem / 1073741824.0, 1) + " GB" : "não informada" }); l.Add(new[] { "Código do chip", chip });
                if (Sensores.Nucleos > 0) l.Add(new[] { "Núcleos CUDA", Sensores.Nucleos.ToString() }); if (Sensores.Limite > 0) l.Add(new[] { "Limite de consumo", Math.Round(Sensores.Limite) + " W" });
                if (Sensores.LargMax > 0) l.Add(new[] { "Ligação com a placa-mãe", "até PCIe " + Sensores.GerMax + ".0 x" + Sensores.LargMax + " neste PC" }); if (Sensores.Vbios != "") l.Add(new[] { "BIOS da placa", Sensores.Vbios });
                l.Add(new[] { "Driver", nv && Sensores.Driver != "" ? Sensores.Driver : p[2] }); foreach (string[] o in placas.Where(x => x != p)) l.Add(new[] { "Outra placa no PC", o[0] });
                bool gen = p[0].IndexOf("Básic", StringComparison.OrdinalIgnoreCase) >= 0 || p[0].IndexOf("Basic", StringComparison.OrdinalIgnoreCase) >= 0;
                Avalia(titulo, nv, Sensores.Nvidia, gen, chip, Sensores.Nucleos, mem, out e, out ver);
            }
        } catch (Exception x) { ver = "Não foi possível ler: " + x.Message; }
        NaTela(delegate { nome.Text = titulo; veredito.Text = ver; veredito.ForeColor = Ui.Cor(e); lista.Items.Clear(); foreach (string[] i in l) lista.Items.Add(new ListViewItem(i)); Define(e, titulo + ". " + ver + " " + string.Join("; ", l.Select(i => i[0] + ": " + i[1]).ToArray())); });
    }
    // Placa falsificada mostra o nome de um modelo, mas o chip, os núcleos ou a memória são de outro.
    public static void Avalia(string nome, bool nv, bool respondeu, bool semDriver, string chip, uint nucleos, ulong mem, out Estado e, out string v) {
        e = Estado.Ok; v = "Placa identificada.";
        if (semDriver) { e = Estado.Atencao; v = "Sem o driver do fabricante: instale o driver e abra o BitLap de novo."; return; }
        if (nv && !respondeu) { e = Estado.Atencao; v = "O driver da NVIDIA não respondeu: não deu para confirmar se é verdadeira."; return; }
        if (!nv || !nome.Contains("RTX 5060") || nome.Contains("Ti") || nome.Contains("Laptop")) return;
        List<string> ruim = new List<string>(); if (chip != "2D05" && chip != "2F06") ruim.Add("chip " + chip); if (nucleos > 0 && nucleos != 3840) ruim.Add(nucleos + " núcleos em vez de 3840"); if (mem < 7500UL << 20) ruim.Add("menos de 8 GB");
        if (ruim.Count > 0) { e = Estado.Problema; v = "Diz ser RTX 5060, mas não bate: " + string.Join(", ", ruim.ToArray()) + "."; } else v = "Chip, núcleos e memória conferem com uma RTX 5060 verdadeira.";
    }
}

// ---------- Teste pesado ----------
class PagPesado : Pagina {
    class PainelGl : Panel { public PainelGl() { SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint, true); Dock = DockStyle.Fill; } protected override CreateParams CreateParams { get { CreateParams c = base.CreateParams; c.ClassStyle |= 0x20; return c; } } }
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint f);
    readonly Button rapido = Ui.Botao("Teste rápido (5 min)", false), completo = Ui.Botao("Teste completo (15 min)", true), para = Ui.Botao("Parar", false);
    readonly Label fase = Ui.Rotulo("", 13, true, Ui.Azul); readonly ProgressBar barra = new ProgressBar { Width = Ui.S(700), Height = Ui.S(12), Maximum = 1000, Style = ProgressBarStyle.Continuous };
    readonly Panel tela = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(24, 26, 34) }; readonly Tela graf = new Tela { Dock = DockStyle.Fill, BackColor = Color.White };
    readonly LinhaTeste vram = new LinhaTeste("Memória de vídeo"), ram = new LinhaTeste("Memória RAM"), placa = new LinhaTeste("Placa de vídeo no máximo"), junto = new LinhaTeste("Tudo junto (fonte e refrigeração)"), janelas = new LinhaTeste("Erros registrados pelo Windows");
    readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer { Interval = 1000 }; readonly List<Leitura> hist = new List<Leitura>(); volatile Leitura agora = new Leitura();
    volatile bool cancela, rodando, medindo; volatile string etapa = "", motivo = ""; Stopwatch relTotal; double totalSeg; string diario; public string PastaSaida = ""; public int[] Tempos; volatile Carga3D carga; double clockBase;
    LinhaTeste[] Linhas { get { return new[] { vram, ram, placa, junto, janelas }; } }
    public bool Rodando { get { return rodando; } }
    // etapa, °C, W, MHz, ventoinha %, uso %, GHz do processador
    public object Leituras() { return hist.Count == 0 ? null : hist.Select(l => new object[] { l.Et, l.Temp, l.Watts, l.Clock, l.Fan, l.Uso, Math.Round(l.Cpu, 2) }).ToArray(); }

    public PagPesado() : base("Teste pesado", "Força placa de vídeo, processador, memória e fonte ao mesmo tempo. Avise o vendedor: as ventoinhas vão acelerar.") {
        FlowLayoutPanel topo = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Ui.S(104), FlowDirection = FlowDirection.TopDown, WrapContents = false }, b = Ui.Barra(); b.Controls.AddRange(new Control[] { completo, rapido, para }); topo.Controls.AddRange(new Control[] { b, fase, barra }); para.Enabled = false;
        FlowLayoutPanel baixo = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Ui.S(176), FlowDirection = FlowDirection.TopDown, WrapContents = false }; baixo.Controls.AddRange(Linhas);
        foreach (LinhaTeste l in Linhas) { l.Font = Ui.F(11, false); l.Margin = new Padding(0, Ui.S(5), 0, 0); }
        TableLayoutPanel m = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 }; m.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60)); m.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40)); m.RowStyles.Add(new RowStyle(SizeType.Percent, 100)); m.Controls.Add(tela, 0, 0); m.Controls.Add(graf, 1, 0);
        Controls.Add(m); Controls.Add(topo); Controls.Add(baixo);
        completo.Click += delegate { Iniciar(new[] { 90, 120, 270, 420 }); }; rapido.Click += delegate { Iniciar(new[] { 40, 40, 100, 120 }); }; para.Click += delegate { motivo = "parado por você"; cancela = true; };
        graf.Paint += Pinta; relogio.Tick += delegate { Tique(); }; fase.Text = "Olhe a imagem durante o teste: pontos coloridos, riscos ou piscadas são defeito da placa.";
    }
    // Se o PC desligar no meio, o diário fica no disco e conta onde parou.
    string Arquivo() { return Path.Combine(PastaSaida, "bitlap_em_andamento.txt"); }
    public void VerInterrompido() {
        foreach (string a in new[] { Arquivo(), Path.Combine(Path.GetTempPath(), "bitlap_em_andamento.txt") }) try {
            if (!File.Exists(a)) continue; string[] l = File.ReadAllLines(a); if (l.Length < 2 || l[0] != Environment.MachineName) continue;
            string[] u = l.Last(x => x.Split(';').Length >= 4).Split(';'); string t = "O último teste parou de repente em \"" + u[1] + "\", às " + u[0] + ", com a placa a " + u[2] + " °C e " + u[3] + " W.";
            junto.Poe(Estado.Problema, t + " Se ninguém fechou o programa, o PC desligou ou travou"); fase.Text = "O teste anterior não terminou: suspeite da fonte, da temperatura ou da placa."; fase.ForeColor = Ui.Vermelho; Define(Estado.Problema, t + " Provável desligamento ou travamento."); Laudo.Registra("QUEDA ANTERIOR: " + t); return;
        } catch (Exception) { }
    }
    void Anota(string linha, bool novo) {
        try { using (FileStream f = new FileStream(diario, novo ? FileMode.Create : FileMode.Append)) { byte[] b = Encoding.UTF8.GetBytes(linha + "\r\n"); f.Write(b, 0, b.Length); f.Flush(true); } }
        catch (Exception) { if (novo) { diario = Path.Combine(Path.GetTempPath(), "bitlap_em_andamento.txt"); try { File.WriteAllText(diario, linha + "\r\n"); } catch (Exception) { } } }
    }
    public void Iniciar(int[] tempos) {
        if (rodando) return; Laudo.Registra("teste pesado iniciado (" + tempos.Sum() + " s)"); Tempos = tempos; rodando = true; cancela = false; motivo = ""; foreach (LinhaTeste l in Linhas) l.Poe(Estado.Pendente, ""); hist.Clear(); rapido.Enabled = completo.Enabled = false; para.Enabled = true; fase.ForeColor = Ui.Azul;
        totalSeg = tempos.Sum(); relTotal = Stopwatch.StartNew(); diario = Arquivo(); Anota(Environment.MachineName, true); SetThreadExecutionState(0x80000003); relogio.Start(); Define(Estado.Atencao, "em andamento");
        foreach (Control c in tela.Controls.Cast<Control>().ToArray()) c.Dispose(); PainelGl gl = new PainelGl(); tela.Controls.Add(gl); IntPtr h = gl.Handle;
        new Thread(delegate() { Sequencia(h); }) { IsBackground = true }.Start();
    }
    void Etapa(string n) { etapa = n; NaTela(delegate { fase.Text = n; }); }
    void Poe(LinhaTeste l, Estado e, string t) { NaTela(delegate { l.Poe(e, t); }); }
    void Sequencia(IntPtr h) {
        DateTime ini = DateTime.UtcNow; Func<bool> canc = delegate { return cancela; }; int[] t = Tempos; Carga3D c = null; CargaCpu cpu = null;
        try {
            Sensores.Abrir();
            Etapa("1 de 4: conferindo a memória de vídeo"); TesteVram v = new TesteVram();
            try { v.Rodar(t[0], canc, delegate(string s) { Poe(vram, Estado.Pendente, s); }); if (!cancela || v.Erros > 0) Poe(vram, v.Erros > 0 ? Estado.Problema : Estado.Ok, v.Mb + " MB" + (v.Integrada ? " (vídeo integrado, usa a RAM)" : " de " + v.TotalMb) + ", " + v.Voltas + " vez(es), " + v.Erros + " erro(s), " + Math.Round(v.GBs) + " GB/s"); }
            catch (Exception x) { Poe(vram, x is DllNotFoundException ? Estado.Atencao : v.Mb > 0 ? Estado.Problema : Estado.Atencao, x is DllNotFoundException ? "não testada: falta o driver da placa" : x.Message); }
            if (cancela) return;
            Etapa("2 de 4: conferindo a memória RAM");
            try { long[] r = TesteRam.Rodar(t[1], canc, delegate(string s) { Poe(ram, Estado.Pendente, s); }); if (!cancela || r[1] > 0) Poe(ram, r[1] > 0 ? Estado.Problema : Estado.Ok, r[0] + " MB, " + r[2] + " vez(es), " + r[1] + " erro(s)"); } catch (Exception x) { Poe(ram, Estado.Atencao, x.Message); }
            GC.Collect(); if (cancela) return;
            Etapa("3 de 4: placa de vídeo no máximo"); c = new Carga3D(h); carga = c; c.Iniciar(); List<Leitura> l = Mede(t[2], c); Avalia(placa, l, c, null); if (cancela || c.Falha != "") return;
            Etapa("4 de 4: placa, processador e fonte juntos"); cpu = new CargaCpu(); cpu.Iniciar(); l = Mede(t[3], c); cpu.Parar(); Avalia(junto, l, c, cpu);
        } catch (Exception x) { motivo = "erro: " + x.Message; }
        finally {
            if (cpu != null) cpu.Parar(); if (c != null) c.Parar(); carga = null; int ev = Eventos(ini);
            Poe(janelas, ev > 0 ? Estado.Problema : ev < 0 ? Estado.Atencao : Estado.Ok, ev > 0 ? ev + " erro(s) de hardware ou de driver durante o teste" : ev < 0 ? "não foi possível ler" : "nenhum durante o teste"); NaTela(Terminou);
        }
    }
    List<Leitura> Mede(int seg, Carga3D c) {
        List<Leitura> l = new List<Leitura>(); Stopwatch r = Stopwatch.StartNew(); while (r.Elapsed.TotalSeconds < seg && !cancela && c.Falha == "") { Thread.Sleep(1000); l.Add(agora); } return l;
    }
    void Avalia(LinhaTeste linha, List<Leitura> l, Carga3D c, CargaCpu cpu) { Estado e; string t; Julga(l, c.Falha, c.Erros, c.Conferidas, cpu == null ? -1 : cpu.Erros, out e, out t); if (cancela && e == Estado.Ok) return; Poe(linha, e, t); }
    static double Media(IEnumerable<double> v) { double[] a = v.Where(x => x >= 0).ToArray(); return a.Length == 0 ? -1 : a.Average(); }
    static double Max(IEnumerable<double> v) { return v.DefaultIfEmpty(-1).Max(); }
    public static void Julga(List<Leitura> l, string falha, long erros, int conf, int errosCpu, out Estado e, out string texto) {
        List<string> ruim = new List<string>(), aten = new List<string>(), info = new List<string>(); List<Leitura> fim = l.Skip(l.Count / 2).ToList();
        double temp = Max(l.Select(x => x.Temp)), w = Media(fim.Select(x => x.Watts)), clk = Media(fim.Select(x => x.Clock)), fan = Max(fim.Select(x => x.Fan)), uso = Media(fim.Select(x => x.Uso)); int q = Math.Max(1, l.Count / 4); double c1 = Media(l.Skip(2).Take(q).Select(x => x.Clock)); ulong lim = 0; foreach (Leitura x in l) lim |= x.Limites;
        if (falha != "") ruim.Add(falha); if (erros > 0) ruim.Add("artefatos na imagem"); if (errosCpu > 0) ruim.Add(errosCpu + " erro(s) de cálculo do processador"); if (temp >= 90) ruim.Add("quente demais"); if ((lim & 0x40) != 0) ruim.Add("a placa se freou por calor"); if ((lim & 0x80) != 0) ruim.Add("a placa reclamou da alimentação de energia"); if (fan == 0 && temp >= 75) ruim.Add("ventoinha parada");
        if (temp >= 84 && temp < 90) aten.Add("temperatura alta"); if ((lim & 0x20) != 0) aten.Add("reduziu a velocidade pelo calor"); if (c1 > 0 && clk > 0 && clk < c1 * 0.8) aten.Add("perdeu velocidade durante o teste"); if (temp < 0) aten.Add("sem leitura de temperatura"); if (uso >= 0 && uso < 85) aten.Add("a placa ficou em " + Math.Round(uso) + "% de uso"); if (conf == 0 && falha == "") aten.Add("imagem não conferida");
        int pc = l.Select(x => x.Pcie).DefaultIfEmpty(-1).Max(); if (pc > 0 && Sensores.LargMax > 0 && pc < Sensores.LargMax) aten.Add("PCIe em x" + pc + " de x" + Sensores.LargMax + ": pode estar mal encaixada");
        if (temp >= 0) info.Add("máx. " + Math.Round(temp) + " °C"); if (w > 0) info.Add(Math.Round(w) + " W"); if (clk > 0) info.Add(Math.Round(clk) + " MHz"); if (fan > 0) info.Add("ventoinha " + Math.Round(fan) + "%"); if (pc > 0) info.Add("PCIe x" + pc); double cg = Media(fim.Select(x => x.Cpu)); if (errosCpu >= 0 && cg > 0) info.Add("processador a " + cg.ToString("0.0") + " GHz"); info.Add(conf + " imagens conferidas");
        e = ruim.Count > 0 ? Estado.Problema : aten.Count > 0 ? Estado.Atencao : Estado.Ok; texto = string.Join(", ", ruim.Concat(aten).ToArray()); texto = (texto == "" ? "aguentou" : texto) + " (" + string.Join(", ", info.ToArray()) + ")";
    }
    static int Eventos(DateTime desde) {
        try {
            string q = "*[System[(Provider[@Name='Microsoft-Windows-WHEA-Logger'] or Provider[@Name='nvlddmkm'] or Provider[@Name='amdwddmg'] or (Provider[@Name='Display'] and EventID=4101)) and (Level=1 or Level=2 or Level=3) and TimeCreated[@SystemTime>='" + desde.ToString("yyyy-MM-ddTHH:mm:ss.000Z") + "']]]"; int n = 0;
            using (EventLogReader r = new EventLogReader(new EventLogQuery("System", PathType.LogName, q))) { EventRecord e; while ((e = r.ReadEvent()) != null) { n++; e.Dispose(); } } return n;
        } catch (Exception) { return -1; }
    }
    void Tique() {
        if (!rodando) return; barra.Value = (int)Math.Min(1000, relTotal.Elapsed.TotalSeconds / totalSeg * 1000);
        if (medindo) return; medindo = true;
        new Thread(delegate() {
            try {
                Leitura l = Sensores.Ler(); l.Cpu = Cpu(); l.Et = etapa.Length > 0 ? etapa.Substring(0, 1) : ""; agora = l; if (l.Temp >= 95 && !cancela) { motivo = "parei por segurança: a placa chegou a " + Math.Round(l.Temp) + " °C"; cancela = true; Poe(placa, Estado.Problema, motivo); }
                NaTela(delegate { if (!rodando) return; hist.Add(l); Anota(DateTime.Now.ToString("HH:mm:ss") + ";" + etapa + ";" + Math.Round(l.Temp) + ";" + Math.Round(l.Watts), false); graf.Invalidate(); });
            } finally { medindo = false; }
        }) { IsBackground = true }.Start();
    }
    double Cpu() {
        try {
            if (clockBase == 0) using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT MaxClockSpeed FROM Win32_Processor")) foreach (ManagementObject o in q.Get()) clockBase = Convert.ToDouble(o["MaxClockSpeed"]) / 1000;
            using (ManagementObjectSearcher q = new ManagementObjectSearcher("SELECT PercentProcessorPerformance FROM Win32_PerfFormattedData_Counters_ProcessorInformation WHERE Name='_Total'")) foreach (ManagementObject o in q.Get()) return Convert.ToDouble(o["PercentProcessorPerformance"]) / 100 * clockBase;
        } catch (Exception) { } return -1;
    }
    void Apaga() { try { if (diario != null) File.Delete(diario); } catch (Exception) { } }
    void Terminou() {
        rodando = false; relogio.Stop(); SetThreadExecutionState(0x80000000); Apaga(); rapido.Enabled = completo.Enabled = true; para.Enabled = false; barra.Value = cancela ? 0 : 1000;
        bool ruim = Linhas.Any(l => l.Est == Estado.Problema), tudo = Linhas.All(l => l.Est == Estado.Ok); fase.Text = motivo != "" ? "Teste interrompido: " + motivo : ruim ? "Terminou, com problema" : tudo ? "Terminou: aguentou tudo" : "Terminou, com pontos de atenção"; fase.ForeColor = ruim ? Ui.Vermelho : tudo ? Ui.Verde : Ui.Amarelo;
        Define(ruim ? Estado.Problema : tudo ? Estado.Ok : Estado.Atencao, (motivo != "" ? "interrompido: " + motivo + "; " : "") + string.Join("; ", Linhas.Select(l => l.Text.Substring(3) + (l.Info == "" ? ": não testado" : "")).ToArray())); graf.Invalidate(); Laudo.Registra("teste pesado terminou em " + Math.Round(relTotal.Elapsed.TotalSeconds) + " s: " + Situacao + " | " + Detalhe);
    }
    public override void Fechar() { cancela = true; if (rodando) { rodando = false; relogio.Stop(); Carga3D c = carga; if (c != null) c.Parar(); Apaga(); } }
    void Pinta(object s, PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; Leitura u = hist.Count > 0 ? hist[hist.Count - 1] : new Leitura();
        Serie(g, 0, "Temperatura da placa", u.Temp, " °C", hist.Select(x => x.Temp), 100, Ui.Vermelho); Serie(g, 1, "Consumo da placa", u.Watts, " W", hist.Select(x => x.Watts), Sensores.Limite > 0 ? Sensores.Limite * 1.1 : 0, Ui.Azul); Serie(g, 2, "Velocidade da placa", u.Clock, " MHz", hist.Select(x => x.Clock), 0, Ui.Verde);
        Carga3D c = carga; string t = (u.Uso >= 0 ? "Uso " + Math.Round(u.Uso) + "%   " : "") + (u.Fan >= 0 ? "Ventoinha " + Math.Round(u.Fan) + "%   " : "") + (u.Cpu > 0 ? "Processador " + u.Cpu.ToString("0.0") + " GHz   " : "") + (c != null ? "Erros de imagem " + c.Erros : "");
        using (Font f = Ui.F(10, false)) TextRenderer.DrawText(g, t, f, new Rectangle(Ui.S(14), graf.Height - Ui.S(26), graf.Width - Ui.S(14), Ui.S(24)), Ui.Texto, TextFormatFlags.EndEllipsis);
    }
    void Serie(Graphics g, int i, string nome, double v, string un, IEnumerable<double> d, double max, Color cor) {
        int alt = (graf.Height - Ui.S(30)) / 3; Rectangle r = new Rectangle(Ui.S(14), i * alt + Ui.S(26), graf.Width - Ui.S(16), alt - Ui.S(34)); if (r.Height < 8) return;
        using (Font f = Ui.F(10, false)) TextRenderer.DrawText(g, nome, f, new Point(Ui.S(12), i * alt + Ui.S(3)), Ui.Sub); using (Font f = Ui.F(12, true)) TextRenderer.DrawText(g, v >= 0 ? Math.Round(v) + un : "sem leitura", f, new Rectangle(r.Left, i * alt, r.Width, Ui.S(24)), Ui.Texto, TextFormatFlags.Right);
        using (Pen p = new Pen(Ui.Linha)) g.DrawLine(p, r.Left, r.Bottom, r.Right, r.Bottom);
        double[] a = d.ToArray(); if (a.Length < 2) return; if (a.Length > 400) { int k = a.Length / 400 + 1; a = a.Where((x, n) => n % k == 0).ToArray(); } max = Math.Max(max, a.Max() * 1.1); if (max <= 0) return;
        PointF[] pts = a.Select((x, n) => new PointF(r.Left + r.Width * n / (float)(a.Length - 1), r.Bottom - (float)(Math.Max(0, x) / max * r.Height))).ToArray(); using (Pen p = new Pen(cor, Ui.S(2))) g.DrawLines(p, pts);
    }
}

// ---------- Monitor ----------
class PagMonitor : Pagina {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Modo { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Disp; public short V1, V2, Tam, Extra; public int Campos, X, Y, Ori, Fixo; public short C, D, Yr, T, Col; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Form; public short Log; public int Bits, Larg, Alt, Fl, Hz, I1, I2, I3, I4, I5, I6, I7, I8; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d, int n, ref Modo m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string d, ref Modo m, IntPtr h, int f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsExW(string d, IntPtr m, IntPtr h, int f, IntPtr l);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    readonly LinhaTeste info = new LinhaTeste("Monitor"), hz = new LinhaTeste("Taxa de atualização"), cor = new LinhaTeste("Cores e pontos mortos"); readonly Button bHz = Ui.Botao("Testar Hz máximo (10 s)", true), bCor = Ui.Botao("Iniciar teste de cores", true); int max; bool ocupado, mudou;
    public PagMonitor() : base("Monitor", "Confere os Hz que ele alcança de verdade e procura pontos mortos.") {
        FlowLayoutPanel c = Ui.Coluna(), b = Ui.Barra(); b.Controls.AddRange(new Control[] { bCor, bHz });
        c.Controls.AddRange(new Control[] { b, info, hz, cor, Ui.Rotulo("\nCores: clique ou aperte espaço para trocar, Esc sai. Procure pontos fixos, manchas e luz vazando nas bordas. Se viu algo, use \"Marcar defeito\".\nHz: a tela pode ficar preta por um instante; depois de 10 segundos tudo volta como estava.\nSe o máximo aparecer abaixo do prometido, confira o cabo: use DisplayPort ligado na placa de vídeo, nunca na placa-mãe.\nTeste também os botões do menu do monitor.", 11, false, Ui.Sub) }); Controls.Add(c);
        bCor.Click += delegate { using (PagTela.Cores f = new PagTela.Cores()) { f.Bounds = Screen.FromControl(this).Bounds; f.ShowDialog(this); if (f.Completo) cor.Poe(Estado.Ok, "todas exibidas, nenhum defeito marcado"); Fecha(); } };
        bHz.Click += delegate { TestaHz(); };
    }
    string Disp { get { return Screen.FromControl(this).DeviceName; } }
    static Modo Novo() { return new Modo { Tam = (short)Marshal.SizeOf(typeof(Modo)) }; }
    static Modo Atual(string d) { Modo m = Novo(); EnumDisplaySettingsW(d, -1, ref m); return m; }
    public override void Entrar() {
        if (ocupado) return; string d = Disp; Modo a = Atual(d), m = Novo(); max = a.Hz; for (int i = 0; EnumDisplaySettingsW(d, i, ref m); i++) if (m.Larg == a.Larg && m.Alt == a.Alt && m.Hz > max) max = m.Hz;
        string e = Edid(); info.Poe(Estado.Ok, (e != "" ? e + ", " : "") + "em " + a.Larg + " x " + a.Alt + (Screen.AllScreens.Length > 1 ? " (" + Screen.AllScreens.Length + " telas ligadas)" : ""));
        if (hz.Est != Estado.Ok) hz.Poe(a.Hz >= max ? Estado.Ok : Estado.Atencao, "usando " + a.Hz + " Hz" + (max > a.Hz ? ", aceita até " + max + " Hz. Clique em testar" : ", que é o máximo nesta resolução")); bHz.Visible = max > a.Hz; Fecha();
    }
    static string Edid() {
        List<string> r = new List<string>();
        try {
            Dictionary<string, string> tam = new Dictionary<string, string>(); using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorBasicDisplayParams")) foreach (ManagementObject o in q.Get()) { double w = Convert.ToDouble(o["MaxHorizontalImageSize"]), h = Convert.ToDouble(o["MaxVerticalImageSize"]); if (w > 0) tam[(string)o["InstanceName"]] = Math.Round(Math.Sqrt(w * w + h * h) / 2.54) + " polegadas"; }
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"root\wmi", "SELECT * FROM WmiMonitorID")) foreach (ManagementObject o in q.Get()) { ushort[] n = o["UserFriendlyName"] as ushort[]; string s = n == null ? "" : new string(n.Where(x => x != 0).Select(x => (char)x).ToArray()), t; tam.TryGetValue((string)o["InstanceName"], out t); r.Add((s + " " + t).Trim() + " (fabricado em " + o["YearOfManufacture"] + ")"); }
        } catch (ManagementException) { } catch (COMException) { } return string.Join(" + ", r.ToArray());
    }
    public void TestaHz() {
        string d = Disp; Modo m = Atual(d); m.Hz = max; m.Campos = 0x400000 | 0x80000 | 0x100000; int alvo = max;
        int r = ChangeDisplaySettingsExW(d, ref m, IntPtr.Zero, 0, IntPtr.Zero); if (r != 0) { hz.Poe(Estado.Atencao, "o Windows recusou " + max + " Hz (código " + r + ")"); Fecha(); return; }
        ocupado = mudou = true; bHz.Enabled = false; hz.Poe(Estado.Pendente, "em " + max + " Hz, medindo...");
        new Thread(delegate() { Thread.Sleep(3000); double v = Mede(); Thread.Sleep(3000); NaTela(delegate { Volta(); bool ok = v > alvo * 0.95; hz.Poe(ok ? Estado.Ok : Estado.Atencao, ok ? "funcionou em " + alvo + " Hz (medido: " + Math.Round(v) + ")" : "aceitou " + alvo + " Hz, mas só mediu " + Math.Round(v)); ocupado = false; bHz.Enabled = true; Fecha(); }); }) { IsBackground = true }.Start();
    }
    public static double Mede() { for (int i = 0; i < 5; i++) DwmFlush(); Stopwatch r = Stopwatch.StartNew(); int n = 0; while (r.Elapsed.TotalSeconds < 3 && DwmFlush() == 0) n++; return n / r.Elapsed.TotalSeconds; }
    void Volta() { if (mudou) { mudou = false; ChangeDisplaySettingsExW(null, IntPtr.Zero, IntPtr.Zero, 0, IntPtr.Zero); } } // volta ao que está salvo no Windows
    public override void Fechar() { Volta(); }
    void Fecha() { Define(cor.Est == Estado.Ok && hz.Est == Estado.Ok ? Estado.Ok : cor.Est == Estado.Ok || hz.Est == Estado.Atencao ? Estado.Atencao : Estado.Pendente, info.Info + "; " + hz.Info + "; cores: " + (cor.Est == Estado.Ok ? cor.Info : "não testado")); }
}
