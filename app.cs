// Teste de computador usado: janela única, validação automática. Compila com o csc do Windows (C# 5).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

#if DESKTOP
[assembly: AssemblyTitle("BitLap PC")]
#else
[assembly: AssemblyTitle("BitLap")]
#endif
[assembly: AssemblyProduct("BitLap")]
[assembly: AssemblyVersion("2.3.0.0")]

enum Estado { Pendente, Ok, Atencao, Problema }

static class Ui {
    public static float Escala = 1f;
    public static readonly Color Fundo = Color.FromArgb(244, 246, 248), Texto = Color.FromArgb(23, 33, 43), Sub = Color.FromArgb(90, 104, 117),
        Linha = Color.FromArgb(213, 220, 227), Azul = Color.FromArgb(11, 92, 173), Verde = Color.FromArgb(27, 127, 59), VerdeClaro = Color.FromArgb(178, 226, 192),
        Amarelo = Color.FromArgb(154, 98, 0), Vermelho = Color.FromArgb(192, 38, 38), VermelhoClaro = Color.FromArgb(247, 197, 197);
    public static int S(int v) { return (int)Math.Round(v * Escala); }
    public static Font F(float pt, bool negrito) { return new Font("Segoe UI", pt, negrito ? FontStyle.Bold : FontStyle.Regular); }
    public static Color Cor(Estado e) { return e == Estado.Ok ? Verde : e == Estado.Atencao ? Amarelo : e == Estado.Problema ? Vermelho : Sub; }
    public static string Nome(Estado e) { return e == Estado.Ok ? "OK" : e == Estado.Atencao ? "Atenção" : e == Estado.Problema ? "Problema" : "Não testado"; }
    public static Button Botao(string t, bool principal) {
        Button b = new Button { Text = t, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlatStyle = FlatStyle.Flat, Font = F(10.5f, false), Padding = new Padding(S(10), S(4), S(10), S(4)), Margin = new Padding(0, 0, S(8), S(8)), Cursor = Cursors.Hand };
        b.BackColor = principal ? Azul : Color.White; b.ForeColor = principal ? Color.White : Texto; b.FlatAppearance.BorderColor = principal ? Azul : Linha;
        if (principal) b.EnabledChanged += delegate { b.BackColor = b.Enabled ? Azul : Fundo; b.FlatAppearance.BorderColor = b.Enabled ? Azul : Linha; };
        return b;
    }
    public static Label Rotulo(string t, float pt, bool negrito, Color c) {
        return new Label { Text = t, Font = F(pt, negrito), ForeColor = c, AutoSize = true, Margin = new Padding(0, 0, 0, S(8)) };
    }
    public static FlowLayoutPanel Coluna() { return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true }; }
    public static FlowLayoutPanel Barra() { return new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, S(6)) }; }
}

class Tela : Panel { public Tela() { DoubleBuffered = true; ResizeRedraw = true; } }

abstract class Pagina : Panel {
    public string Nome, Ajuda, Detalhe = "";
    public bool Defeito, PodeMarcar = true;
    Estado auto = Estado.Pendente;
    public event Action Mudou;
    protected Pagina(string nome, string ajuda) { Nome = nome; Ajuda = ajuda; Dock = DockStyle.Fill; BackColor = Color.White; }
    public Estado Situacao { get { return Defeito ? Estado.Problema : auto; } }
    protected void Define(Estado e, string detalhe) { auto = e; Detalhe = detalhe; Avisa(); }
    public void Avisa() { if (Mudou != null) Mudou(); }
    public virtual void Entrar() { }
    public virtual void Sair() { }
    public virtual void Fechar() { }
    // Volta para a thread da janela; ignora se ela já foi fechada.
    protected void NaTela(Action a) { try { if (IsHandleCreated && !IsDisposed) BeginInvoke(a); } catch (InvalidOperationException) { } }
}

// ---------- Teclado ----------
class PagTeclado : Pagina {
    class Tecla { public int Cod; public string Txt; public float Larg; public RectangleF R, Pos; public bool Num, Foi, Presa, Ignora, Ruim; public long Solta; }
    readonly List<List<Tecla>> filas = new List<List<Tecla>>();
    readonly Dictionary<int, Tecla> mapa = new Dictionary<int, Tecla>();
    bool comNum; readonly Button botaoNum = Ui.Botao("", false); // teclado numérico: opcional
    IEnumerable<Tecla> Ativas { get { return mapa.Values.Where(t => !t.Num || comNum); } }
    readonly SortedSet<string> extras = new SortedSet<string>();
    readonly Tela area = new Tela { Dock = DockStyle.Fill };
    readonly Label resumo = Ui.Rotulo("", 13, true, Ui.Texto), falta = Ui.Rotulo("", 10, false, Ui.Sub);

    public PagTeclado() : base("Teclado", "Aperte todas as teclas: cada uma fica verde sozinha. A que continuar branca não respondeu.") {
        // Códigos físicos (scan code); 0x100 = tecla estendida. Não dependem do idioma configurado.
        Fila("Esc:1 F1:3B F2:3C F3:3D F4:3E F5:3F F6:40 F7:41 F8:42 F9:43 F10:44 F11:57 F12:58 PrtSc:137 Ins:152 Del:153");
        Fila("'~\":29 1:2 2:3 3:4 4:5 5:6 6:7 7:8 8:9 9:A 0:B -:C =:D Backspace:E:2 Home:147");
        Fila("Tab:F:1.5 Q:10 W:11 E:12 R:13 T:14 Y:15 U:16 I:17 O:18 P:19 ´~`:1A [~{:1B Enter:1C:1.5 PgUp:149");
        Fila("Caps:3A:1.8 A:1E S:1F D:20 F:21 G:22 H:23 J:24 K:25 L:26 Ç:27 ^:28 ]~}:2B PgDn:151:2.2");
        Fila("Shift:2A:1.3 \\~|:56 Z:2C X:2D C:2E V:2F B:30 N:31 M:32 ,:33 .:34 ;:35 /~?:73 Shift~dir.:36:1.7 End:14F");
        Fila("Ctrl:1D:1.2 Fn:FFF Win:15B Alt:38 Espaço:39:5 AltGr:138 Ctrl~dir.:11D ←:14B ↑:148 ↓:150 →:14D");
        // Numérico: texto:código:coluna:linha:largura:altura
        foreach (string d in "Num:145:0:0:1:1 /:135:1:0:1:1 *:37:2:0:1:1 -:4A:3:0:1:1 7:47:0:1:1:1 8:48:1:1:1:1 9:49:2:1:1:1 +:4E:3:1:1:2 4:4B:0:2:1:1 5:4C:1:2:1:1 6:4D:2:2:1:1 1:4F:0:3:1:1 2:50:1:3:1:1 3:51:2:3:1:1 Enter:11C:3:3:1:2 0:52:0:4:2:1 ,:53:2:4:1:1".Split(' ')) {
            string[] c = d.Split(':'); Tecla t = new Tecla { Txt = c[0], Cod = Convert.ToInt32(c[1], 16), Num = true, Pos = new RectangleF(int.Parse(c[2]), int.Parse(c[3]), int.Parse(c[4]), int.Parse(c[5])) }; mapa.Add(t.Cod, t);
        }
        mapa[0xFFF].Ignora = true; // o Fn é tratado dentro do teclado e o Windows não o enxerga
        FlowLayoutPanel baixo = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Ui.S(150), FlowDirection = FlowDirection.TopDown, WrapContents = false };
        Button zera = Ui.Botao("Recomeçar", false);
        zera.Click += delegate { foreach (Tecla t in mapa.Values) { t.Foi = t.Presa = t.Ruim = false; t.Solta = 0; t.Ignora = t.Cod == 0xFFF; } extras.Clear(); Atualiza(); };
        botaoNum.Click += delegate { comNum = !comNum; Atualiza(); }; FlowLayoutPanel bs = Ui.Barra(); bs.Controls.Add(botaoNum); bs.Controls.Add(zera); baixo.Controls.AddRange(new Control[] { resumo, falta, bs });
        Controls.Add(area); Controls.Add(baixo);
        area.Paint += Pinta;
        area.MouseClick += delegate(object s, MouseEventArgs e) { foreach (Tecla t in Ativas) if (t.R.Contains(e.Location) && !t.Foi) { t.Ignora = !t.Ignora; Atualiza(); break; } };
        Resize += delegate { falta.MaximumSize = new Size(Math.Max(200, Width - Ui.S(20)), 0); };
        Atualiza();
    }
    void Fila(string def) {
        List<Tecla> l = new List<Tecla>();
        foreach (string p in def.Split(' ')) {
            string[] c = p.Split(':');
            Tecla t = new Tecla { Txt = c[0].Replace('~', ' '), Cod = Convert.ToInt32(c[1], 16), Larg = c.Length > 2 ? float.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture) : 1f };
            l.Add(t); mapa.Add(t.Cod, t);
        }
        filas.Add(l);
    }
    public void Evento(int scan, bool estendida, bool desce, string nomeVk) {
        if (scan > 0xFF) return;            // Ctrl falso que o Windows cria junto do AltGr
        if (scan == 0x36) estendida = false; // o Shift direito às vezes chega como estendido
        if (scan == 0x54) { scan = 0x37; estendida = true; } // Alt+PrtSc
        if (scan == 0x45) estendida = nomeVk != "Pause"; // NumLock e Pause dividem o mesmo código
        int cod = scan | (estendida ? 0x100 : 0);
        Tecla t;
        if (!mapa.TryGetValue(cod, out t)) { if (desce && cod != 0x12A && cod != 0x136) { extras.Add(nomeVk); Atualiza(); } return; }
        if (desce) {
            if (t.Num) comNum = true; // apertou uma tecla do numérico: ele existe
            if (t.Presa) return; // repetição normal de tecla segurada
            long agora = Stopwatch.GetTimestamp();
            if (t.Solta != 0 && (agora - t.Solta) * 1000.0 / Stopwatch.Frequency < 35) t.Ruim = true;
            t.Presa = t.Foi = true; t.Ignora = false;
        } else { t.Presa = false; t.Solta = Stopwatch.GetTimestamp(); }
        Atualiza();
    }
    public override void Sair() { foreach (Tecla t in mapa.Values) t.Presa = false; }
    void Atualiza() {
        botaoNum.Text = comNum ? "Tirar teclado numérico" : "Com teclado numérico"; List<Tecla> valem = Ativas.Where(t => !t.Ignora).ToList();
        int foi = valem.Count(t => t.Foi); string faltam = string.Join("  ", valem.Where(t => !t.Foi).Select(t => t.Num ? "Num" + (t.Txt == "Num" ? "Lock" : t.Txt) : t.Txt).ToArray()), ruins = string.Join(", ", valem.Where(t => t.Ruim).Select(t => t.Txt).ToArray());
        resumo.Text = foi + " de " + valem.Count + " teclas" + (faltam == "" ? ": todas responderam" : "");
        resumo.ForeColor = faltam == "" ? Ui.Verde : Ui.Texto;
        falta.Text = (ruins != "" ? "Repetindo sozinhas: " + ruins + "\n" : "") + "Se F1 a F12 mudarem volume ou brilho, aperte junto com Fn. Tecla que não existe neste modelo: clique nela para ignorar." + (extras.Count > 0 ? "\nTeclas especiais detectadas: " + string.Join(", ", extras.ToArray()) : "");
        int ign = Ativas.Count(t => t.Ignora && t.Cod != 0xFFF);
        string d = foi + " de " + valem.Count + " teclas" + (ign > 0 ? ", " + ign + " ignorada(s)" : "") + (ruins != "" ? "; repetindo: " + ruins : "") + (foi > 0 && faltam != "" ? "; sem resposta: " + faltam : "");
        Define(ruins != "" ? Estado.Problema : faltam == "" ? Estado.Ok : foi > 0 ? Estado.Atencao : Estado.Pendente, d);
        area.Invalidate();
    }
    void Pinta(object s, PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        float gap = Ui.S(5), alt = Math.Min(Ui.S(70), (area.Height - gap * 7) / 6f), y = gap, numW = comNum ? area.Width * 0.2f : 0, larg = area.Width - numW;
        using (Font f = Ui.F(10.5f, false)) using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) {
            foreach (List<Tecla> l in filas) {
                float un = (larg - gap * (l.Count + 1)) / l.Sum(t => t.Larg), x = gap;
                foreach (Tecla t in l) { t.R = new RectangleF(x, y, un * t.Larg, alt); x += un * t.Larg + gap; Desenha(g, t, f, sf); }
                y += alt + gap;
            }
            if (!comNum) return;
            float ini = larg + Ui.S(12), c = (area.Width - ini - gap * 4) / 4f, topo = gap + alt + gap; // alinhado à fila dos números
            foreach (Tecla t in mapa.Values.Where(k => k.Num)) { t.R = new RectangleF(ini + t.Pos.X * (c + gap), topo + t.Pos.Y * (alt + gap), t.Pos.Width * (c + gap) - gap, t.Pos.Height * (alt + gap) - gap); Desenha(g, t, f, sf); }
        }
    }
    static void Desenha(Graphics g, Tecla t, Font f, StringFormat sf) {
        Color c = t.Presa ? Ui.Azul : t.Ruim ? Ui.VermelhoClaro : t.Foi ? Ui.VerdeClaro : t.Ignora ? Color.FromArgb(222, 226, 230) : Color.White;
        using (Brush b = new SolidBrush(c)) g.FillRectangle(b, t.R);
        using (Pen p = new Pen(t.Ruim ? Ui.Vermelho : t.Foi ? Ui.Verde : Color.FromArgb(160, 170, 180))) g.DrawRectangle(p, t.R.X, t.R.Y, t.R.Width, t.R.Height);
        using (Brush b = new SolidBrush(t.Presa ? Color.White : t.Ignora ? Ui.Sub : Ui.Texto)) g.DrawString(t.Txt, f, b, t.R, sf);
    }
}
// ---------- Tela ----------
class PagTela : Pagina {
    public PagTela() : base("Tela", "Limpe a tela e procure pontos fixos, manchas, listras e luz vazando nas bordas.") {
        FlowLayoutPanel c = Ui.Coluna(); Button b = Ui.Botao("Iniciar teste de cores", true);
        b.Click += delegate { using (Cores f = new Cores()) { f.Bounds = Screen.FromControl(this).Bounds; f.ShowDialog(this); if (f.Completo) Define(Estado.Ok, "Todas as cores exibidas, nenhum defeito marcado"); } };
        c.Controls.Add(b);
        c.Controls.Add(Ui.Rotulo("Clique ou aperte espaço para trocar de cor. Esc sai.\nPassou por todas as cores: fica verde. Se viu algo errado, use o botão \"Marcar defeito\" abaixo.\n\nAproveite e mexa a tampa devagar: a imagem não pode piscar. Teste o brilho do mínimo ao máximo.", 11, false, Ui.Texto));
        Controls.Add(c);
    }
    public class Cores : Form {
        int i; public bool Completo;
        readonly Color[] cores = { Color.Red, Color.Lime, Color.Blue, Color.White, Color.Black, Color.Gray, Color.Empty };
        public Cores() {
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; TopMost = true; ShowInTaskbar = false; DoubleBuffered = true; BackColor = cores[0];
            MouseClick += delegate { Prox(); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); else Prox(); };
            Shown += delegate { Cursor.Hide(); }; FormClosed += delegate { Cursor.Show(); };
        }
        void Prox() { if (++i >= cores.Length) { Completo = true; Close(); return; } if (!cores[i].IsEmpty) BackColor = cores[i]; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e) {
            if (i < cores.Length && cores[i].IsEmpty) using (Brush b = new LinearGradientBrush(ClientRectangle, Color.Black, Color.White, 0f)) e.Graphics.FillRectangle(b, ClientRectangle);
        }
    }
}

// ---------- Touchpad ----------
class PagTouch : Pagina {
    const int C = 14, L = 6; readonly bool[] foi = new bool[C * L];
    readonly Tela area = new Tela { Dock = DockStyle.Fill, BackColor = Color.White };
    readonly string[] gestos = { "Clique esquerdo", "Clique direito", "Duplo clique", "Rolar com dois dedos", "Arrastar" }; readonly bool[] fez = new bool[5];
    Point inicio;
    public PagTouch() : base("Touchpad", "Sem mouse ligado: passe por todos os quadrados e faça os gestos aqui dentro. Tudo fica verde sozinho.") {
        Controls.Add(area); area.Paint += Pinta;
        area.MouseMove += delegate(object s, MouseEventArgs e) {
            int x = e.X * C / Math.Max(1, area.Width), y = (e.Y - Topo) * L / Math.Max(1, area.Height - Topo);
            if (e.Y >= Topo && x >= 0 && x < C && y >= 0 && y < L && !foi[y * C + x]) { foi[y * C + x] = true; Atualiza(); }
            if (e.Button == MouseButtons.Left && Math.Abs(e.X - inicio.X) + Math.Abs(e.Y - inicio.Y) > Ui.S(60)) Fez(4);
        };
        area.MouseDown += delegate(object s, MouseEventArgs e) { inicio = e.Location; if (e.Button == MouseButtons.Left) Fez(0); if (e.Button == MouseButtons.Right) Fez(1); };
        area.MouseDoubleClick += delegate { Fez(2); };
        MouseEventHandler roda = delegate { Fez(3); };
        area.MouseWheel += roda; MouseWheel += roda;
        area.MouseEnter += delegate { area.Focus(); };
    }
    int Topo { get { return Ui.S(48); } }
    public override void Entrar() { area.Focus(); }
    void Fez(int i) { if (!fez[i]) { fez[i] = true; Atualiza(); } }
    void Atualiza() {
        int n = foi.Count(v => v); bool tudo = n == foi.Length && fez.All(v => v);
        string faltam = string.Join(", ", gestos.Where((g, i) => !fez[i]).ToArray());
        Define(tudo ? Estado.Ok : Estado.Atencao, n + " de " + foi.Length + " quadrados" + (faltam != "" ? "; falta: " + faltam : "; todos os gestos")); area.Invalidate();
    }
    void Pinta(object s, PaintEventArgs e) {
        Graphics g = e.Graphics; float x = 0;
        using (Font f = Ui.F(11, true)) for (int i = 0; i < gestos.Length; i++) {
            string t = (fez[i] ? "✓ " : "○ ") + gestos[i]; using (Brush b = new SolidBrush(fez[i] ? Ui.Verde : Ui.Sub)) g.DrawString(t, f, b, x, Ui.S(10)); x += g.MeasureString(t, f).Width + Ui.S(14);
        }
        float w = (area.Width - 1) / (float)C, h = (area.Height - Topo - 1) / (float)L;
        using (Pen p = new Pen(Ui.Linha)) using (Brush b = new SolidBrush(Ui.VerdeClaro)) for (int i = 0; i < foi.Length; i++) {
            RectangleF r = new RectangleF(i % C * w, Topo + i / C * h, w, h); if (foi[i]) g.FillRectangle(b, r); g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height);
        }
    }
}

// ---------- Linhas com situação (som, portas) ----------
class LinhaTeste : Label {
    readonly string nome; public Estado Est; public string Info = "";
    public LinhaTeste(string n) { nome = n; AutoSize = true; Margin = new Padding(0, Ui.S(4), 0, Ui.S(4)); Font = Ui.F(12, false); Poe(Estado.Pendente, ""); }
    public void Poe(Estado e, string info) { Est = e; Info = info; ForeColor = e == Estado.Pendente ? Ui.Texto : Ui.Cor(e); Text = (e == Estado.Ok ? "✓  " : e == Estado.Pendente ? "○  " : "!  ") + nome + (info != "" ? ": " + info : ""); }
}

class PagSom : Pagina {
    readonly LinhaTeste esq = new LinhaTeste("Alto-falante esquerdo"), dir = new LinhaTeste("Alto-falante direito"), mic = new LinhaTeste("Microfone");
    readonly Label aviso = Ui.Rotulo("", 13, true, Ui.Azul); readonly ProgressBar nivel = new ProgressBar { Maximum = 100, Width = Ui.S(420), Height = Ui.S(18), Style = ProgressBarStyle.Continuous };
    readonly Button som = Ui.Botao("1. Testar alto-falantes", true), voz = Ui.Botao("2. Gravar minha voz", true), denovo = Ui.Botao("Ouvir de novo", false), ouvi = Ui.Botao("Ouvi os dois lados", false);
    short[] gravacao; readonly ComboBox ent = Lista(), sai = Lista();
    static ComboBox Lista() { return new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Ui.S(300), Font = Ui.F(10.5f, false), Margin = new Padding(0, 0, Ui.S(20), 0) }; }
    public PagSom() : base("Som e microfone", Programa.Desktop ? "Ligue um fone com microfone na frente do gabinete. Depois repita na saída de trás." : "Deixe o volume em 70%. Primeiro o som de cada lado, depois a sua voz.") {
        FlowLayoutPanel c = Ui.Coluna(), b = Ui.Barra(); b.Controls.AddRange(new Control[] { som, voz, denovo, ouvi }); ouvi.Visible = false; denovo.Enabled = false;
        FlowLayoutPanel disp = Ui.Barra(); disp.Controls.AddRange(new Control[] { Ui.Rotulo("Saída:", 10.5f, false, Ui.Sub), sai, Ui.Rotulo("Microfone:", 10.5f, false, Ui.Sub), ent }); c.Controls.AddRange(new Control[] { disp, b, aviso, nivel, esq, dir, mic, Ui.Rotulo("\nO som não pode chiar. Para testar o conector, repita com um fone ligado.\nSe a barra não mexer enquanto você fala, escolha outro microfone na lista. Se nenhum responder, está mudo, bloqueado ou com defeito.", 10.5f, false, Ui.Sub) }); Controls.Add(c);
        som.Click += delegate { Roda(TestarSom); }; voz.Click += delegate { Roda(TestarVoz); }; denovo.Click += delegate { Roda(delegate { Diz("Tocando a sua gravação..."); Audio.Tocar(gravacao, gravacao, Audio.Taxa); }); };
        ouvi.Click += delegate { if (esq.Est != Estado.Ok) esq.Poe(Estado.Ok, "confirmado por você"); if (dir.Est != Estado.Ok) dir.Poe(Estado.Ok, "confirmado por você"); Fecha(); };
    }
    // Relê os dispositivos ao abrir a aba (um fone ou a TV pode ter sido ligado) e mantém a escolha, se ainda existir.
    public override void Entrar() { if (!som.Enabled) return; Enche(sai, Audio.Saidas()); Enche(ent, Audio.Entradas()); }
    static void Enche(ComboBox c, string[] nomes) { string antes = c.SelectedItem as string; c.Items.Clear(); c.Items.AddRange(nomes); int i = antes == null ? -1 : c.Items.IndexOf(antes); if (i < 0) i = Audio.Fisico(nomes); if (i >= 0) c.SelectedIndex = i; }
    void Diz(string t) { NaTela(delegate { aviso.Text = t; }); }
    void Roda(Action a) {
        Audio.Entrada = ent.SelectedIndex; Audio.Saida = sai.SelectedIndex; som.Enabled = voz.Enabled = denovo.Enabled = ent.Enabled = sai.Enabled = false;
        new Thread(delegate() { string erro = ""; try { a(); } catch (Exception x) { erro = "Não funcionou: " + x.Message; } NaTela(delegate { aviso.Text = erro; Fecha(); }); }) { IsBackground = true }.Start();
    }
    void TestarSom() {
        Diz("Tocando no lado esquerdo..."); bool e = Audio.TomCaptado(true, 880); NaTela(delegate { esq.Poe(e ? Estado.Ok : Estado.Atencao, e ? "som captado" : "se você ouviu, clique em \"Ouvi os dois lados\""); });
        Diz("Tocando no lado direito..."); bool d = Audio.TomCaptado(false, 880); NaTela(delegate { dir.Poe(d ? Estado.Ok : Estado.Atencao, d ? "som captado" : "se você ouviu, clique em \"Ouvi os dois lados\""); });
    }
    void TestarVoz() {
        short[] v;
        try { v = Audio.Gravar(5000, delegate { Diz("Fale agora (5 segundos)..."); }, delegate(double n) { NaTela(delegate { nivel.Value = Math.Min(100, (int)(Math.Sqrt(n) * 100)); }); }); }
        catch (Exception x) { string m = x.Message; NaTela(delegate { mic.Poe(Estado.Problema, m); }); throw; }
        double pico = Audio.Pico(v); gravacao = Audio.Reforca(v); string pct = Math.Round(pico * 100) + "%";
        NaTela(delegate { nivel.Value = 0; mic.Poe(pico > 0.02 ? Estado.Ok : Estado.Problema, pico > 0.02 ? "som captado (nível " + pct + ")" : "quase nenhum som captado (nível " + pct + ")"); });
        Diz("Tocando a sua gravação..."); Audio.Tocar(gravacao, gravacao, Audio.Taxa);
    }
    void Fecha() {
        som.Enabled = voz.Enabled = ent.Enabled = sai.Enabled = true; denovo.Enabled = gravacao != null; LinhaTeste[] t = { esq, dir, mic };
        ouvi.Visible = esq.Est == Estado.Atencao || dir.Est == Estado.Atencao;
        Define(t.Any(l => l.Est == Estado.Problema) ? Estado.Problema : t.All(l => l.Est == Estado.Ok) ? Estado.Ok : t.Any(l => l.Est != Estado.Pendente) ? Estado.Atencao : Estado.Pendente, string.Join("; ", new[] { "esquerdo: " + esq.Info, "direito: " + dir.Info, "microfone: " + mic.Info }.Select(x => x.EndsWith(": ") ? x + "não testado" : x).ToArray()));
    }
}

class PagCamera : Pagina {
    readonly PictureBox img = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.FromArgb(30, 34, 38) };
    readonly Label info = Ui.Rotulo("", 11, false, Ui.Texto); Camera cam; readonly Button liga = Ui.Botao("Ligar câmera", true);
    public PagCamera() : base("Câmera", "Ligue a câmera: se aparecer imagem, fica verde sozinho. Nada é gravado.") {
        FlowLayoutPanel b = Ui.Barra(); b.Dock = DockStyle.Top; Button app = Ui.Botao("Abrir o app Câmera do Windows", false);
        info.Margin = new Padding(Ui.S(8), Ui.S(8), 0, 0); b.Controls.AddRange(new Control[] { liga, app, info }); Controls.Add(img); Controls.Add(b);
        liga.Click += delegate { Sair(); liga.Enabled = false; info.Text = "Abrindo..."; Camera nova = null; nova = new Camera(
            delegate(Bitmap f) { NaTela(delegate { if (cam != nova) { f.Dispose(); return; } Image v = img.Image; img.Image = f; if (v != null) v.Dispose(); nova.Livre = true; }); },
            delegate(string m, bool ok) { NaTela(delegate { if (cam != nova) return; info.Text = m; liga.Enabled = true; Define(ok ? Estado.Ok : Estado.Atencao, m); }); });
            cam = nova; nova.Iniciar(); };
        app.Click += delegate { Sair(); try { Process.Start("explorer.exe", "microsoft.windows.camera:"); } catch (Win32Exception x) { info.Text = x.Message; } };
    }
    public override void Sair() { if (cam != null) { cam.Parar(); cam = null; } Image v = img.Image; img.Image = null; if (v != null) v.Dispose(); liga.Enabled = true; }
}

class PagPortas : Pagina {
    readonly LinhaTeste carga = new LinhaTeste("Carregador"), usb = new LinhaTeste("Portas USB"), hdmi = new LinhaTeste("HDMI ou monitor externo"), wifi = new LinhaTeste(Programa.Desktop ? "Wi-Fi (só se a placa-mãe tiver)" : "Wi-Fi"), cabo = new LinhaTeste("Rede por cabo");
    readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer { Interval = 1000 }; readonly HashSet<string> portas = new HashSet<string>(); HashSet<string> antes;
    bool viuTomada, viuBateria; volatile bool visivel, lendo;
    public PagPortas() : base(Programa.Desktop ? "Portas e rede" : "Portas e carregador", "Conecte e desconecte cada coisa. O programa percebe e marca sozinho.") {
        FlowLayoutPanel c = Ui.Coluna(); c.Controls.AddRange(Programa.Desktop ? new Control[] { usb, cabo, wifi, Ui.Rotulo("\nUSB: use o mesmo pendrive em cada porta, da frente e de trás, e espere o número subir antes de passar para a próxima.\nRede: ligue um cabo do roteador. Sem cabo por perto, leve um curto e ligue no seu notebook.", 11, false, Ui.Sub) } : new Control[] { carga, usb, hdmi, wifi, Ui.Rotulo("\nCarregador: tire e coloque de volta.\nUSB: use o mesmo pendrive em cada porta e espere o número subir antes de passar para a próxima.\nHDMI: ligue em uma TV ou monitor.\nWi-Fi: conecte ao hotspot do seu celular.", 11, false, Ui.Sub) }); Controls.Add(c);
        relogio.Tick += delegate { Ler(); }; relogio.Start();
    }
    public override void Entrar() { visivel = true; Ler(); }
    public override void Sair() { visivel = false; }
    void Ler() {
        PowerStatus p = SystemInformation.PowerStatus; if (p.PowerLineStatus == PowerLineStatus.Online) viuTomada = true; if (p.PowerLineStatus == PowerLineStatus.Offline) viuBateria = true;
        string pct = p.BatteryLifePercent <= 1 ? ", bateria em " + Math.Round(p.BatteryLifePercent * 100) + "%" : "";
        carga.Poe(viuTomada && viuBateria ? Estado.Ok : Estado.Pendente, viuTomada && viuBateria ? "conectou e desconectou" + pct : (viuTomada ? "conectado, agora tire da tomada" : "na bateria, agora conecte") + pct);
        if (Screen.AllScreens.Length > 1) hdmi.Poe(Estado.Ok, "segunda tela detectada");
        if (visivel && !lendo) { lendo = true; new Thread(LerUsb) { IsBackground = true }.Start(); }
        if (visivel && wifi.Est != Estado.Ok && NetworkInterface.GetAllNetworkInterfaces().Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Count > 0)) wifi.Poe(Estado.Ok, "conectado a uma rede");
        if (Programa.Desktop) {
            if (cabo.Est != Estado.Ok) { NetworkInterface n = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(x => x.NetworkInterfaceType == NetworkInterfaceType.Ethernet && x.OperationalStatus == OperationalStatus.Up && x.Speed > 0 && !new[] { "virtual", "hyper-v", "vpn", "tap", "bluetooth", "vmware" }.Any(x.Description.ToLowerInvariant().Contains)); if (n != null) cabo.Poe(Estado.Ok, "ligada a " + n.Speed / 1000000 + " Mb/s" + (n.Speed < 1000000000 ? " (o normal é 1000: confira o cabo)" : "")); }
            string dd = portas.Count + " porta(s) USB; rede por cabo " + (cabo.Est == Estado.Ok ? cabo.Info : "não testada") + "; Wi-Fi " + (wifi.Est == Estado.Ok ? "OK" : "não testado");
            if (dd != Detalhe) Define(usb.Est == Estado.Ok && cabo.Est == Estado.Ok ? Estado.Ok : usb.Est == Estado.Ok || cabo.Est == Estado.Ok || wifi.Est == Estado.Ok ? Estado.Atencao : Estado.Pendente, dd); return;
        }
        LinhaTeste[] t = { carga, usb, hdmi, wifi }; int ok = t.Count(l => l.Est == Estado.Ok);
        string d = "carregador " + (carga.Est == Estado.Ok ? "OK" : "não confirmado") + "; " + portas.Count + " porta(s) USB; HDMI " + (hdmi.Est == Estado.Ok ? "OK" : "não testado") + "; Wi-Fi " + (wifi.Est == Estado.Ok ? "OK" : "não testado");
        if (d != Detalhe) Define(ok == 4 ? Estado.Ok : ok > 0 ? Estado.Atencao : Estado.Pendente, d);
    }
    void LerUsb() {
        try {
            HashSet<string> agora = new HashSet<string>();
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(@"SELECT PNPDeviceID FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB\\VID%'")) foreach (ManagementObject o in q.Get()) {
                string id = (string)o["PNPDeviceID"], local = Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Enum\" + id, "LocationInformation", null) as string;
                if (local != null && local.StartsWith("Port_#")) agora.Add(id + "|" + local);
            }
            NaTela(delegate {
                if (antes != null) foreach (string n in agora.Where(a => !antes.Contains(a))) portas.Add(n.Split('|')[1]);
                antes = agora; if (portas.Count > 0) usb.Poe(Estado.Ok, portas.Count + " porta(s) responderam. Compare com quantas o " + (Programa.Desktop ? "gabinete" : "notebook") + " tem"); else usb.Poe(Estado.Pendente, "conecte um pendrive");
            });
        } catch (ManagementException) { } catch (COMException) { } finally { lendo = false; }
    }
}

class PagHardware : Pagina {
    readonly ListView lista = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BorderStyle = BorderStyle.FixedSingle, ShowItemToolTips = true, MultiSelect = false };
    readonly Label fase = Ui.Rotulo("Iniciando...", 12, true, Ui.Azul), dica = new Label { Dock = DockStyle.Bottom, Height = Ui.S(64), Font = Ui.F(10.5f, false), ForeColor = Ui.Sub, Text = "Clique em uma linha para ver a explicação." };
    Process proc; string tmp; bool completo; public readonly List<Dictionary<string, object>> Itens = new List<Dictionary<string, object>>(); public bool Terminou; public string Serie = Programa.Desktop ? "pc" : "notebook", Modelo = "";
    public PagHardware() : base("Hardware", "Roda sozinho em segundo plano enquanto você testa o resto. O que estiver em vermelho merece atenção.") {
        PodeMarcar = false; lista.Font = Ui.F(10.5f, false); fase.Dock = DockStyle.Top; fase.AutoSize = false; fase.Height = Ui.S(34);
        lista.Columns.Add("Item"); lista.Columns.Add("Resultado"); lista.Columns.Add("Situação"); Controls.Add(lista); Controls.Add(fase); Controls.Add(dica);
        lista.Resize += delegate { int w = lista.ClientSize.Width - SystemInformation.VerticalScrollBarWidth; lista.Columns[0].Width = w * 30 / 100; lista.Columns[1].Width = w * 55 / 100; lista.Columns[2].Width = w * 15 / 100; };
        lista.SelectedIndexChanged += delegate { if (lista.SelectedItems.Count > 0) { ListViewItem i = lista.SelectedItems[0]; dica.Text = i.SubItems[1].Text + "\n" + i.ToolTipText; } };
    }
    public void Iniciar(string extras) {
        try {
            tmp = Path.Combine(Path.GetTempPath(), "bitlap-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(tmp);
            string ps1 = Path.Combine(tmp, "coleta.ps1");
            using (Stream r = Assembly.GetExecutingAssembly().GetManifestResourceStream("coleta.ps1")) using (FileStream f = File.Create(ps1)) r.CopyTo(f);
            ProcessStartInfo i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"), "-NoProfile -ExecutionPolicy Bypass -File \"" + ps1 + "\" -Interface " + (Programa.Desktop ? "-Desktop " : "") + extras) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            proc = new Process { StartInfo = i, EnableRaisingEvents = true };
            proc.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { string l = e.Data; if (l == null) NaTela(Fim); else NaTela(delegate { Linha(l); }); };
            proc.Start(); proc.BeginOutputReadLine();
        } catch (Exception x) { fase.Text = "Não foi possível iniciar o diagnóstico: " + x.Message; Define(Estado.Atencao, fase.Text); }
    }
    void Linha(string l) {
        l = l.TrimStart('\uFEFF');
        if (l == "##fim") { completo = true; return; }
        if (l.StartsWith("##")) { fase.Text = "Analisando: " + l.Substring(2); return; }
        if (!l.StartsWith("@@")) return;
        Dictionary<string, object> d = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(l.Substring(2)); Itens.Add(d);
        string g = (string)d["grupo"], st = (string)d["status"], nome = (string)d["nome"];
        if (nome.StartsWith("Número de série") && ((string)d["valor"]).Trim() != "") Serie = (string)d["valor"]; if (nome == "Modelo") Modelo = (string)d["valor"];
        ListViewGroup lg = lista.Groups.Cast<ListViewGroup>().FirstOrDefault(x => x.Header == g); if (lg == null) { lg = new ListViewGroup(g); lista.Groups.Add(lg); }
        ListViewItem it = new ListViewItem(new[] { nome, (string)d["valor"], st == "ok" ? "OK" : st == "alerta" ? "Atenção" : st == "falha" ? "Problema" : "Informação" }, lg) { ToolTipText = (string)d["dica"] ?? "", UseItemStyleForSubItems = false };
        it.SubItems[2].ForeColor = st == "ok" ? Ui.Verde : st == "alerta" ? Ui.Amarelo : st == "falha" ? Ui.Vermelho : Ui.Sub; it.SubItems[2].Font = Ui.F(10.5f, true); lista.Items.Add(it);
        Calcula();
    }
    int Conta(string s) { return Itens.Count(i => (string)i["status"] == s); }
    void Calcula() { int f = Conta("falha"), a = Conta("alerta"); Define(f > 0 ? Estado.Problema : a > 0 ? Estado.Atencao : Terminou ? Estado.Ok : Estado.Pendente, (Terminou ? "" : "em andamento; ") + f + " problema(s), " + a + " ponto(s) de atenção"); }
    void Fim() { Terminou = completo; fase.Text = completo ? "Análise concluída" : "A análise parou antes do fim"; if (completo) Calcula(); else Define(Estado.Atencao, "análise incompleta"); Limpa(); }
    void Limpa() { try { if (tmp != null) Directory.Delete(tmp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    public void Encerrar() { try { if (proc != null && !proc.HasExited) { proc.Kill(); proc.WaitForExit(3000); } } catch (InvalidOperationException) { } catch (Win32Exception) { } Limpa(); }
}

class PagChecklist : Pagina {
    static readonly string[] T = Programa.Desktop ? new[] { "Placa instalada é a do anúncio (aba Placa de vídeo) e a caixa é dela", "Número de série da placa igual ao da caixa e da nota fiscal", "Cabo de energia da placa bem encaixado, sem marca de queimado", "Etiqueta da fonte: marca conhecida, 650 W e selo 80 Plus", "Todas as ventoinhas giram, sem barulho de atrito", "Cooler do processador firme e sem pó grosso", "Placa-mãe sem capacitor estufado nem marca de queimado", "Vidro do gabinete sem trinca, painel frontal e botão de ligar funcionam", "Desligou da tomada, religou e o PC abriu normalmente", "Entra na BIOS (Del ou F2) sem pedir senha", "Monitor sem risco na tela e com fonte e cabo próprios", "Conta do vendedor removida do Windows", "Tudo do combinado está incluído (monitor, teclado, mouse, headset, caixas)" } : new[] { "Carcaça sem trincas ou marcas de abertura", "Dobradiça firme, sem estalos", "Fundo e touchpad planos (estufado indica bateria inchada)", "Luz do teclado acende", "Fecha a tampa, suspende e volta normalmente", "Liga usando só a bateria", "BIOS (F10 ao ligar) abre sem pedir senha", "Número de série igual na etiqueta e na nota fiscal", "Carregador original incluído", "Conta do vendedor removida e Windows sem login de empresa" };
    readonly Estado[] e = new Estado[T.Length]; readonly Button[] b = new Button[T.Length];
    public PagChecklist() : base("Checklist físico", "O que só você consegue ver. Clique uma vez: OK. Duas vezes: problema.") {
        PodeMarcar = false; FlowLayoutPanel c = Ui.Coluna(); Button todos = Ui.Botao("Marcar tudo como OK", true); todos.Click += delegate { for (int i = 0; i < e.Length; i++) e[i] = Estado.Ok; Atualiza(); }; c.Controls.Add(todos);
        for (int i = 0; i < T.Length; i++) { int n = i; b[i] = Ui.Botao(T[i], false); b[i].AutoSize = false; b[i].Size = new Size(Ui.S(620), Ui.S(38)); b[i].TextAlign = ContentAlignment.MiddleLeft; b[i].Margin = new Padding(0, 0, 0, Ui.S(5)); b[i].Click += delegate { e[n] = e[n] == Estado.Pendente ? Estado.Ok : e[n] == Estado.Ok ? Estado.Problema : Estado.Pendente; Atualiza(); }; c.Controls.Add(b[i]); }
        Controls.Add(c); Atualiza();
    }
    void Atualiza() {
        for (int i = 0; i < T.Length; i++) { b[i].Text = (e[i] == Estado.Ok ? "✓  " : e[i] == Estado.Problema ? "✗  " : "○  ") + T[i]; b[i].BackColor = e[i] == Estado.Ok ? Ui.VerdeClaro : e[i] == Estado.Problema ? Ui.VermelhoClaro : Color.White; }
        int ok = e.Count(x => x == Estado.Ok); string[] ruins = T.Where((t, i) => e[i] == Estado.Problema).ToArray(), falta = T.Where((t, i) => e[i] == Estado.Pendente).ToArray();
        Define(ruins.Length > 0 ? Estado.Problema : ok == T.Length ? Estado.Ok : ok > 0 ? Estado.Atencao : Estado.Pendente, ok + " de " + T.Length + " OK" + (ruins.Length > 0 ? "; problema: " + string.Join("; ", ruins) : "") + (ok > 0 && falta.Length > 0 ? "; falta ver: " + string.Join("; ", falta) : ""));
    }
}

class PagResultado : Pagina {
    readonly Janela j; readonly FlowLayoutPanel c = Ui.Coluna(); string codigo = "";
    public PagResultado(Janela dona) : base("Resultado", "Resumo de tudo. O que não está verde merece conversa com o vendedor.") { j = dona; PodeMarcar = false; Controls.Add(c); }
    public override void Entrar() {
        c.SuspendLayout(); foreach (Control x in c.Controls.Cast<Control>().ToArray()) x.Dispose(); c.Controls.Clear();
        foreach (Pagina p in j.Testes) c.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(Math.Max(300, Width - Ui.S(40)), 0), Font = Ui.F(11, false), ForeColor = Ui.Cor(p.Situacao), Margin = new Padding(0, 0, 0, Ui.S(9)), Text = Ui.Nome(p.Situacao).ToUpper() + "   " + p.Nome + (p.Defeito ? ": defeito marcado por você" : "") + (p.Detalhe != "" ? "\n" + p.Detalhe : "") });
        Button b = Ui.Botao("Salvar relatório", true); b.Click += delegate { try { string f = Salvar(j.PastaSaida); Process.Start("explorer.exe", "\"" + f + "\""); } catch (Exception x) { MessageBox.Show(this, "Não foi possível salvar: " + x.Message, "Relatório"); } }; c.Controls.Add(b);
        c.Controls.Add(Ui.Rotulo("O arquivo fica ao lado do programa e abre no navegador, onde Ctrl+P salva em PDF. Contém o número de série.", 10, false, Ui.Sub));
        c.Controls.Add(Ui.Rotulo("\nEnviar para o comprador", 14, true, Ui.Texto)); FlowLayoutPanel l = Ui.Barra(); TextBox t = new TextBox { Text = codigo, Width = Ui.S(180), MaxLength = 40, Font = Ui.F(12, false), Margin = new Padding(0, Ui.S(4), Ui.S(12), 0) }; t.TextChanged += delegate { codigo = t.Text; };
        Button g = Ui.Botao("Gerar arquivo criptografado", true); g.Click += delegate { Exportar(); }; Label r = Ui.Rotulo("Código que o comprador passou:", 11, false, Ui.Texto); r.Margin = new Padding(0, Ui.S(8), Ui.S(8), 0); l.Controls.AddRange(new Control[] { r, t, g }); c.Controls.Add(l);
        c.Controls.Add(Ui.Rotulo("Só o comprador consegue abrir, e qualquer alteração no arquivo é acusada. Nada é enviado sozinho: mande o arquivo .bitlap por WhatsApp (como documento) ou e-mail.\nVai dentro: os resultados acima, as leituras dos testes e os números de série das peças e do monitor. Não vão arquivos, senhas, contas nem o nome do computador.", 10, false, Ui.Sub)); c.ResumeLayout();
    }
    public string Exportar() {
        string[] falta = j.Testes.Where(p => p.Situacao == Estado.Pendente || !Pronto(p)).Select(p => p.Nome).ToArray();
        if (falta.Length > 0 && !Silencioso && MessageBox.Show(this, "Ainda não terminou: " + string.Join(", ", falta) + ".\n\nGerar o arquivo assim mesmo?", "Enviar para o comprador", MessageBoxButtons.YesNo) != DialogResult.Yes) return null;
        try {
            Cursor.Current = Cursors.WaitCursor; object leituras = null;
#if DESKTOP
            leituras = j.Pesado.Leituras();
#endif
            string f = Laudo.Gerar(j.PastaSaida, codigo.Trim(), j.Testes, j.Hardware, leituras); if (!Silencioso) Process.Start("explorer.exe", "/select,\"" + f + "\""); return f;
        } catch (Exception x) { if (Silencioso) throw; MessageBox.Show(this, "Não foi possível gerar: " + x.Message, "Enviar para o comprador"); return null; }
    }
    public bool Silencioso; public string Codigo { set { codigo = value; } } // usados pelo autoteste
    bool Pronto(Pagina p) {
#if DESKTOP
        if (p == j.Pesado) return !j.Pesado.Rodando;
#endif
        return p != j.Hardware || j.Hardware.Terminou;
    }
    static string H(object o) { return WebUtility.HtmlEncode(Convert.ToString(o)); }
    public string Salvar(string pasta) {
        StringBuilder s = new StringBuilder("<!DOCTYPE html><html lang=\"pt-BR\"><meta charset=\"utf-8\"><title>BitLap</title><style>body{font:14px Segoe UI,sans-serif;max-width:900px;margin:24px auto;color:#17212b}table{width:100%;border-collapse:collapse}td{border-top:1px solid #d5dce3;padding:6px;vertical-align:top}td:first-child{width:28%}td:last-child{width:90px;font-weight:600}small{display:block;color:#5a6875}.Ok,.ok{color:#1b7f3b}.Atencao,.alerta{color:#9a6200}.Problema,.falha{color:#c02626}</style>");
        PagHardware h = j.Hardware; s.Append("<h1>" + H(h.Modelo == "" ? "Computador" : h.Modelo) + "</h1><p>Série " + H(h.Serie) + " · " + DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "</p><h2>Testes</h2><table>");
        foreach (Pagina p in j.Testes) s.Append("<tr><td>" + H(p.Nome) + "<td>" + H((p.Defeito ? "Defeito marcado manualmente. " : "") + p.Detalhe) + "<td class=" + p.Situacao + ">" + Ui.Nome(p.Situacao));
        s.Append("</table><h2>Hardware</h2><table>"); foreach (Dictionary<string, object> i in h.Itens) { string st = (string)i["status"]; s.Append("<tr><td>" + H(i["nome"]) + "<td>" + H(i["valor"]) + "<small>" + H(i["dica"]) + "</small><td class=" + st + ">" + (st == "ok" ? "OK" : st == "alerta" ? "Atenção" : st == "falha" ? "Problema" : "Info")); }
        s.Append("</table></html>"); string nome = "bitlap_" + new string(h.Serie.Select(x => char.IsLetterOrDigit(x) || x == '-' ? x : '_').ToArray()) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".html", arq = Path.Combine(pasta, nome);
        try { File.WriteAllText(arq, s.ToString(), new UTF8Encoding(true)); } catch (UnauthorizedAccessException) { arq = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), nome); File.WriteAllText(arq, s.ToString(), new UTF8Encoding(true)); }
        return arq;
    }
}

// ---------- Janela ----------
class Janela : Form {
    public readonly List<Pagina> Paginas = new List<Pagina>(); public readonly PagHardware Hardware = new PagHardware(); public readonly PagTeclado Teclado = new PagTeclado(); public string PastaSaida; public string Extras = "";
    public IEnumerable<Pagina> Testes { get { return Paginas.Where(p => !(p is PagResultado)); } }
    readonly Panel meio = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Ui.S(22), Ui.S(4), Ui.S(22), Ui.S(8)), BackColor = Color.White }; readonly Tela menu = new Tela { Dock = DockStyle.Left, Width = Ui.S(230), BackColor = Ui.Fundo, Cursor = Cursors.Hand };
    readonly Label tit = Ui.Rotulo("", 18, true, Ui.Texto), sub = Ui.Rotulo("", 11, false, Ui.Sub), selo = Ui.Rotulo("", 12, true, Ui.Verde); readonly Button defeito = Ui.Botao("Marcar defeito", false), prox = Ui.Botao("Próximo teste", true);
#if DESKTOP
    public readonly PagPesado Pesado = new PagPesado();
#endif
    public Pagina Atual; IntPtr gancho; readonly Proc procGancho;

    public Janela() {
        Text = Programa.Desktop ? "BitLap PC" : "BitLap"; Font = Ui.F(10, false); BackColor = Color.White; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(Ui.S(1120), Ui.S(640)); MinimumSize = new Size(Ui.S(860), Ui.S(540)); WindowState = FormWindowState.Maximized;
        Paginas.AddRange(
#if DESKTOP
            new Pagina[] { new PagPlaca(), Pesado, new PagMonitor(), new PagSom(), new PagPortas(), Hardware, new PagChecklist(), new PagResultado(this) }
#else
            new Pagina[] { Teclado, new PagTela(), new PagTouch(), new PagSom(), new PagCamera(), new PagPortas(), Hardware, new PagChecklist(), new PagResultado(this) }
#endif
        );
        FlowLayoutPanel topo = new FlowLayoutPanel { Dock = DockStyle.Top, Height = Ui.S(88), FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(Ui.S(20), Ui.S(12), 0, 0) }; topo.Controls.Add(tit); topo.Controls.Add(sub);
        FlowLayoutPanel pe = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Ui.S(58), Padding = new Padding(Ui.S(22), Ui.S(8), 0, 0), BackColor = Ui.Fundo, WrapContents = false }; selo.Margin = new Padding(Ui.S(10), Ui.S(8), 0, 0); pe.Controls.AddRange(new Control[] { prox, defeito, selo });
        Controls.Add(meio); Controls.Add(topo); Controls.Add(pe); Controls.Add(menu);
        foreach (Pagina p in Paginas) { Pagina q = p; q.Visible = false; meio.Controls.Add(q); q.Mudou += delegate { menu.Invalidate(); if (q == Atual) Rodape(); }; }
        menu.Paint += PintaMenu; menu.MouseClick += delegate(object s, MouseEventArgs e) { int i = (e.Y - Ui.S(14)) / Ui.S(50); if (e.Y >= Ui.S(14) && i < Paginas.Count) Abrir(Paginas[i]); };
        prox.Click += delegate { Abrir(Paginas[(Paginas.IndexOf(Atual) + 1) % Paginas.Count]); };
        defeito.Click += delegate { Atual.Defeito = !Atual.Defeito; Atual.Avisa(); };
        procGancho = Gancho;
        Load += delegate { foreach (Pagina p in Paginas) { IntPtr h = p.Handle; }
#if DESKTOP
            Pesado.PastaSaida = PastaSaida; Pesado.VerInterrompido();
#endif
            if (!Programa.Desktop) gancho = SetWindowsHookEx(13, procGancho, GetModuleHandle(null), 0); if (!Programa.Desktop && gancho == IntPtr.Zero) MessageBox.Show(this, "O Windows não permitiu capturar o teclado."); Abrir(Paginas.FirstOrDefault(p => p.Situacao == Estado.Problema) ?? Paginas[0]); };
        Shown += delegate { Activate(); Hardware.Iniciar(Extras); };
        FormClosed += delegate { if (gancho != IntPtr.Zero) UnhookWindowsHookEx(gancho); foreach (Pagina p in Paginas) { p.Sair(); p.Fechar(); } Hardware.Encerrar(); };
    }
    public void Abrir(Pagina p) { if (Atual != null) { Atual.Sair(); Atual.Visible = false; } Atual = p; tit.Text = p.Nome; sub.Text = p.Ajuda; p.Visible = true; p.BringToFront(); p.Entrar(); Rodape(); menu.Invalidate(); }
    void Rodape() {
        defeito.Visible = Atual.PodeMarcar; defeito.Text = Atual.Defeito ? "Desfazer defeito" : "Marcar defeito"; prox.Visible = !(Atual is PagResultado); prox.Text = Paginas.IndexOf(Atual) == Paginas.Count - 2 ? "Ver resultado" : "Próximo teste";
        Estado e = Atual.Situacao; selo.Text = Atual is PagResultado || e == Estado.Pendente ? "" : e == Estado.Ok ? "✓ Teste aprovado" : e == Estado.Problema ? "Problema encontrado" : Atual == Hardware ? "Há pontos de atenção" : "Ainda falta algo"; selo.ForeColor = Ui.Cor(e);
    }
    void PintaMenu(object s, PaintEventArgs e) {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; int h = Ui.S(50), y = Ui.S(14);
        foreach (Pagina p in Paginas) {
            if (p == Atual) { g.FillRectangle(Brushes.White, 0, y, menu.Width, h); using (Brush b = new SolidBrush(Ui.Azul)) g.FillRectangle(b, 0, y, Ui.S(4), h); }
            if (!(p is PagResultado)) { Rectangle r = new Rectangle(Ui.S(18), y + (h - Ui.S(18)) / 2, Ui.S(18), Ui.S(18)); if (p.Situacao == Estado.Pendente) using (Pen k = new Pen(Ui.Sub, Ui.S(2))) g.DrawEllipse(k, r); else using (Brush b = new SolidBrush(Ui.Cor(p.Situacao))) g.FillEllipse(b, r); }
            using (Font f = Ui.F(11, p == Atual)) TextRenderer.DrawText(g, p.Nome, f, new Rectangle(Ui.S(46), y, menu.Width - Ui.S(48), h), Ui.Texto, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis); y += h;
        }
    }
    delegate IntPtr Proc(int n, IntPtr w, IntPtr l);
    // Só captura (e segura) as teclas com esta janela na frente e a aba Teclado aberta.
    IntPtr Gancho(int n, IntPtr w, IntPtr l) {
        if (n >= 0 && Atual == Teclado && GetForegroundWindow() == Handle) {
            int vk = Marshal.ReadInt32(l), scan = Marshal.ReadInt32(l, 4), fl = Marshal.ReadInt32(l, 8), m = w.ToInt32();
            Teclado.Evento(scan, (fl & 1) != 0, m == 0x100 || m == 0x104, ((Keys)vk).ToString()); return new IntPtr(1);
        }
        return CallNextHookEx(gancho, n, w, l);
    }
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Proc p, IntPtr mod, uint th);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
}

static class Programa {
#if DESKTOP
    public static readonly bool Desktop = true;
#else
    public static readonly bool Desktop = false;
#endif
    public static bool Admin;
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    [STAThread] static void Main(string[] args) {
        SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        string exe = Assembly.GetExecutingAssembly().Location, extras = string.Join(" ", args.Where(a => a != "--sem-admin").ToArray());
        Admin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
        if (!args.Contains("--sem-admin") && !Admin) {
            try { Process.Start(new ProcessStartInfo(exe, extras) { UseShellExecute = true, Verb = "runas" }); return; } catch (Win32Exception) { } // recusou: segue com leitura limitada
        }
        using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Escala = g.DpiX / 96f;
        Janela j = new Janela { PastaSaida = Path.GetDirectoryName(exe), Extras = extras };
#if AUTOTESTE
        Autoteste.Ligar(j);
#endif
        Application.Run(j);
    }
}
