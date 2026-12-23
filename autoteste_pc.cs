// Só entra na compilação de teste (compilar.ps1 -Autoteste). Roda o teste pesado em versão curta, salva imagens e um registro.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

static class Autoteste {
    static Leitura L(double t, double w, double c, double f, ulong lim) { return new Leitura { Temp = t, Watts = w, Clock = c, Fan = f, Uso = 99, Limites = lim }; }
    static void Julga(StreamWriter log, string nome, Estado espera, List<Leitura> l, string falha, long erros, int cpu) { Estado e; string t; PagPesado.Julga(l, falha, erros, 9, cpu, out e, out t); log.WriteLine((e == espera ? "ok   " : "ERRO ") + nome + ": " + e + " | " + t); }
    public static void Ligar(Janela j) {
        string modo = Environment.GetEnvironmentVariable("BITLAP_AUTO") ?? ""; // "mata" derruba o programa no meio; "estraga" injeta erros; "hz" testa a taxa do monitor
        string dir = j.PastaSaida; StreamWriter log = new StreamWriter(Path.Combine(dir, "autoteste_pc" + modo + ".log")) { AutoFlush = true };
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { log.WriteLine("ERRO " + e.Exception); };
        Action<string> foto = delegate(string n) { Rectangle r = j.RectangleToScreen(j.ClientRectangle); using (Bitmap b = new Bitmap(r.Width, r.Height)) { using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); b.Save(Path.Combine(dir, "pc-" + n + ".png")); } };
        int passo = 0, seg = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 1000 };
        t.Tick += delegate {
            seg++;
            if (modo != "") {
                if (passo == 0) { passo = 1; log.WriteLine("ao abrir: " + j.Pesado.Situacao + " | " + j.Pesado.Detalhe); j.Abrir(j.Pesado); if (modo == "hz") { j.Abrir(j.Paginas[2]); log.WriteLine("antes: " + j.Atual.Detalhe); ((PagMonitor)j.Atual).TestaHz(); } else { foto("0-interrompido"); Carga3D.Estraga = TesteVram.Estraga = modo == "estraga"; j.Pesado.Iniciar(new[] { 4, 4, 12, 6 }); } }
                else if (modo == "mata" && seg >= 16) System.Diagnostics.Process.GetCurrentProcess().Kill();
                else if (modo == "hz" ? seg >= 14 : !j.Pesado.Rodando) { t.Stop(); log.WriteLine("fim: " + j.Atual.Situacao + " | " + j.Atual.Detalhe); log.Dispose(); j.Close(); }
                return;
            }
            if (passo == 0 && seg >= 4) {
                foto("1-placa"); log.WriteLine("medido " + Math.Round(PagMonitor.Mede()) + " Hz");
                Func<double, double, double, double, ulong, List<Leitura>> n = delegate(double a, double b, double c, double d, ulong m) { return Enumerable.Range(0, 60).Select(i => L(a, b, c, d, m)).ToList(); };
                Julga(log, "saudável", Estado.Ok, n(68, 144, 2700, 55, 4), "", 0, 0); Julga(log, "artefato", Estado.Problema, n(68, 144, 2700, 55, 0), "", 12, 0); Julga(log, "freio por calor", Estado.Problema, n(82, 144, 2700, 90, 0x40), "", 0, 0); Julga(log, "ventoinha parada", Estado.Problema, n(80, 144, 2700, 0, 0), "", 0, 0);
                Julga(log, "quente", Estado.Atencao, n(86, 144, 2700, 90, 0), "", 0, 0); Julga(log, "erro de cálculo", Estado.Problema, n(68, 144, 2700, 55, 0), "", 0, 3); Julga(log, "driver caiu", Estado.Problema, n(68, 144, 2700, 55, 0), "driver", 0, 0);
                List<Leitura> cai = n(70, 144, 2700, 55, 0); foreach (Leitura x in cai.Skip(20)) x.Clock = 1500; Julga(log, "perde velocidade", Estado.Atencao, cai, "", 0, 0); Julga(log, "sem sensores", Estado.Atencao, n(-1, -1, -1, -1, 0), "", 0, 0);
                Action<string, Estado, string, bool, string, uint, int> pl = delegate(string caso, Estado espera, string nome, bool resp, string chip, uint nuc, int mb) { Estado e; string v; PagPlaca.Avalia(nome, true, resp, false, chip, nuc, (ulong)mb << 20, out e, out v); log.WriteLine((e == espera ? "ok   " : "ERRO ") + caso + ": " + e + " | " + v); };
                pl("5060 verdadeira", Estado.Ok, "NVIDIA GeForce RTX 5060", true, "2D05", 3840, 8151); pl("5060 falsa", Estado.Problema, "NVIDIA GeForce RTX 5060", true, "1C82", 768, 4096); pl("5060 Ti", Estado.Ok, "NVIDIA GeForce RTX 5060 Ti", true, "2D04", 4608, 16311); pl("sem resposta", Estado.Atencao, "NVIDIA GeForce RTX 5060", false, "2D05", 0, 8151);
                j.Abrir(j.Pesado); j.Pesado.Iniciar(new[] { 6, 6, 14, 14 }); passo = 1; seg = 0;
            } else if (passo == 1) {
                if (seg == 25) foto("2-pesado-3d"); if (seg == 36) { foto("3-pesado-junto"); string d = Path.Combine(dir, "bitlap_em_andamento.txt"); log.WriteLine("diário: " + (File.Exists(d) ? File.ReadAllLines(d).Last() : "NÃO EXISTE")); }
                if (!j.Pesado.Rodando) { foto("4-pesado-fim"); log.WriteLine("diário apagado: " + !File.Exists(Path.Combine(dir, "bitlap_em_andamento.txt"))); passo = 2; } else if (seg > 150) { log.WriteLine("ERRO: teste pesado não terminou"); passo = 2; }
            } else if (passo >= 2 && passo < j.Paginas.Count) { j.Abrir(j.Paginas[passo]); Application.DoEvents(); Thread.Sleep(300); foto((passo + 3) + "-" + new string(j.Atual.Nome.Where(char.IsLetter).ToArray())); passo++; }
            else if (passo >= j.Paginas.Count && (j.Hardware.Terminou || seg > 200)) { t.Stop(); foreach (Pagina q in j.Testes) log.WriteLine(q.Nome + ": " + q.Situacao + " | " + q.Detalhe); j.Abrir(j.Hardware); Application.DoEvents(); foto("90-hardware"); PagResultado pr = (PagResultado)j.Paginas.Last(); pr.Silencioso = true; pr.Codigo = "TESTE-1"; log.WriteLine("laudo: " + pr.Exportar()); j.Abrir(pr); Application.DoEvents(); foto("91-resultado"); log.WriteLine("relatorio: " + ((PagResultado)j.Paginas.Last()).Salvar(dir)); log.Dispose(); j.Close(); }
        };
        j.Shown += delegate { t.Start(); };
    }
}
