// Só entra na compilação de teste (compilar.ps1 -Autoteste). Simula o uso, salva imagens das telas e um registro. Não liga câmera nem microfone.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Autoteste {
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, int fl, IntPtr x);
    public static void Ligar(Janela j) {
        string dir = j.PastaSaida; StreamWriter log = new StreamWriter(Path.Combine(dir, "autoteste.log")) { AutoFlush = true };
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { log.WriteLine("ERRO " + e.Exception); };
        int passo = 0; System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 700 };
        Action<string> foto = delegate(string n) { using (Bitmap b = new Bitmap(j.Width, j.Height)) { j.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, n + ".png")); } };
        t.Tick += delegate {
            int p = passo++;
            if (p == 0) {
                bool frente = Janela.GetForegroundWindow() == j.Handle; log.WriteLine("na frente: " + frente);
                if (frente) { keybd_event(0xA0, 0x2A, 0, IntPtr.Zero); keybd_event(0xA0, 0x2A, 2, IntPtr.Zero); } // Shift esquerdo, inofensivo
            } else if (p == 1) {
                log.WriteLine("gancho: " + j.Teclado.Detalhe.Split(';')[0]);
                j.Teclado.Evento(0x21D, false, true, "falso"); j.Teclado.Evento(0x38, true, true, "AltGr"); j.Teclado.Evento(0x38, true, false, "AltGr"); log.WriteLine("com AltGr: " + j.Teclado.Detalhe.Split(';')[0]);
                foto("0-parcial");
                foreach (int c in Enumerable.Range(1, 0x73)) foreach (bool x in new[] { false, true }) { if ((c == 0x45 && x) || c == 0x54 || c == 0x2A || (c == 0x36 && x) || (c == 0x38 && x)) continue; // já simuladas ou equivalentes
                    j.Teclado.Evento(c, x, true, (Keys.None).ToString()); j.Teclado.Evento(c, x, false, "None"); }
                log.WriteLine("todas (esperado 102): " + j.Teclado.Situacao + " | " + j.Teclado.Detalhe);
                short[] tom = Audio.Tom(880, Audio.Taxa, 1.4), g = new short[Audio.Taxa * 3]; Random r = new Random(1); for (int i = 0; i < g.Length; i++) g[i] = (short)(r.Next(-300, 300) + (i >= 12000 && i < 12000 + tom.Length ? tom[i - 12000] / 8 : 0));
                log.WriteLine("tom 880 detectado: " + Audio.Detecta(g, 880) + "; 1320 (deve ser False): " + Audio.Detecta(g, 1320));
            } else if (p - 2 < j.Paginas.Count) { j.Abrir(j.Paginas[p - 2]); Application.DoEvents(); foto((p - 1) + "-" + new string(j.Atual.Nome.Where(char.IsLetter).ToArray())); }
            else if (j.Hardware.Terminou || p > 90) {
                t.Stop(); foreach (Pagina q in j.Testes) log.WriteLine(q.Nome + ": " + q.Situacao + " | " + q.Detalhe);
                j.Abrir(j.Hardware); Application.DoEvents(); foto("final-hardware"); PagResultado pr = (PagResultado)j.Paginas.Last(); pr.Silencioso = true; log.WriteLine("laudo: " + pr.Exportar()); log.WriteLine("relatorio: " + ((PagResultado)j.Paginas.Last()).Salvar(dir)); log.Dispose(); j.Close();
            }
        };
        j.Shown += delegate { t.Start(); };
    }
}