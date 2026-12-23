// Som (winmm) e câmera (Media Foundation), só com o que já vem no Windows.
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

static class Audio {
    public const int Taxa = 16000;
    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Formato { public short Tag, Canais; public int Taxa, Bytes; public short Bloco, Bits, Extra; }
    [StructLayout(LayoutKind.Sequential)] struct Cab { public IntPtr Dados; public uint Tam, Gravado; public IntPtr Usuario; public uint Flags, Voltas; public IntPtr Prox, Res; }
    [DllImport("winmm.dll")] static extern int waveInOpen(out IntPtr h, int dev, ref Formato f, IntPtr cb, IntPtr inst, int fl);
    [DllImport("winmm.dll")] static extern int waveInPrepareHeader(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveInUnprepareHeader(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveInAddBuffer(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveInStart(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveInClose(IntPtr h);

    [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
    [DllImport("winmm.dll")] static extern int waveOutGetNumDevs();
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveInGetDevCapsW(IntPtr id, ref CapsEnt c, int t);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int waveOutGetDevCapsW(IntPtr id, ref CapsSai c, int t);
    [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int dev, ref Formato f, IntPtr cb, IntPtr inst, int fl);
    [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr c, int t);
    [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct CapsEnt { public short Mid, Pid; public int Ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome; public int Formatos; public short Canais, R; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 1)] struct CapsSai { public short Mid, Pid; public int Ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Nome; public int Formatos; public short Canais, R; public int Suporte; }
    public static int Entrada = -1, Saida = -1; // -1 = padrão do Windows
    public static string[] Entradas() { return Enumerable.Range(0, waveInGetNumDevs()).Select(i => { CapsEnt c = new CapsEnt(); waveInGetDevCapsW(new IntPtr(i), ref c, Marshal.SizeOf(typeof(CapsEnt))); return c.Nome ?? "?"; }).ToArray(); }
    public static string[] Saidas() { return Enumerable.Range(0, waveOutGetNumDevs()).Select(i => { CapsSai c = new CapsSai(); waveOutGetDevCapsW(new IntPtr(i), ref c, Marshal.SizeOf(typeof(CapsSai))); return c.Nome ?? "?"; }).ToArray(); }
    // Prefere o dispositivo do próprio notebook: o padrão pode ser um microfone virtual ou a TV no HDMI.
    public static int Fisico(string[] nomes) {
        int melhor = -1, nota = int.MinValue;
        for (int i = 0; i < nomes.Length; i++) {
            string n = nomes[i].ToLowerInvariant(); int v = 0;
            if (new[] { "virtual", "relay", "cable", "voicemeeter", "stereo mix", "mixagem" }.Any(n.Contains)) v -= 10;
            if (new[] { "hdmi", "display", "high definition", "nvidia", "monitor" }.Any(n.Contains)) v -= 5;
            if (new[] { "realtek", "conexant", "intel", "cirrus", "synaptics", "senary" }.Any(n.Contains)) v += 3;
            if (new[] { "alto-falante", "speaker", "microfone", "microphone" }.Any(n.Contains)) v += 2;
            if (v > nota) { nota = v; melhor = i; }
        }
        return melhor;
    }
    // Grava em blocos de 100 ms, para mostrar o nível enquanto a pessoa fala.
    public static short[] Gravar(int ms, Action aoIniciar, Action<double> nivel) {
        Formato f = new Formato { Tag = 1, Canais = 1, Taxa = Taxa, Bytes = Taxa * 2, Bloco = 2, Bits = 16 };
        IntPtr h; int r = waveInOpen(out h, Entrada, ref f, IntPtr.Zero, IntPtr.Zero, 0);
        if (r != 0) throw new Exception(r == 2 || r == 6 ? "nenhum microfone encontrado" : "microfone bloqueado ou em uso. Veja Configurações > Privacidade > Microfone (código " + r + ")");
        int n = Taxa / 10, blocos = ms / 100, tc = Marshal.SizeOf(typeof(Cab)); IntPtr dados = Marshal.AllocHGlobal(n * 2 * blocos), cabs = Marshal.AllocHGlobal(tc * blocos);
        short[] tudo = new short[n * blocos]; int total = 0;
        try {
            for (int i = 0; i < blocos; i++) {
                IntPtr c = new IntPtr(cabs.ToInt64() + i * tc); Marshal.StructureToPtr(new Cab { Dados = new IntPtr(dados.ToInt64() + i * n * 2), Tam = (uint)(n * 2) }, c, false);
                if (waveInPrepareHeader(h, c, tc) != 0 || waveInAddBuffer(h, c, tc) != 0) throw new Exception("o microfone não aceitou a gravação");
            }
            if (waveInStart(h) != 0) throw new Exception("o microfone não iniciou a gravação");
            if (aoIniciar != null) aoIniciar();
            DateTime limite = DateTime.UtcNow.AddMilliseconds(ms + 2000);
            for (int i = 0; i < blocos; i++) {
                IntPtr c = new IntPtr(cabs.ToInt64() + i * tc); Cab k = (Cab)Marshal.PtrToStructure(c, typeof(Cab));
                while ((k.Flags & 1) == 0 && DateTime.UtcNow < limite) { Thread.Sleep(10); k = (Cab)Marshal.PtrToStructure(c, typeof(Cab)); }
                if ((k.Flags & 1) == 0) break;
                int lido = (int)k.Gravado / 2; Marshal.Copy(k.Dados, tudo, total, lido);
                if (nivel != null) nivel(tudo.Skip(total).Take(lido).Select(v => Math.Abs((int)v)).DefaultIfEmpty(0).Max() / 32768.0);
                total += lido;
            }
        } finally {
            waveInReset(h); for (int i = 0; i < blocos; i++) waveInUnprepareHeader(h, new IntPtr(cabs.ToInt64() + i * tc), tc);
            waveInClose(h); Marshal.FreeHGlobal(cabs); Marshal.FreeHGlobal(dados);
        }
        if (total < tudo.Length / 2) throw new Exception("o microfone parou no meio da gravação");
        Array.Resize(ref tudo, total); return tudo;
    }
    // Sobe o volume de uma gravação baixa para dar para ouvir
    public static short[] Reforca(short[] s) { double g = Math.Min(20, 0.85 / Math.Max(Pico(s), 0.0001)); return s.Select(v => (short)Math.Max(-32767, Math.Min(32767, v * g))).ToArray(); }
    public static double Pico(short[] s) { return s.Length == 0 ? 0 : s.Max(v => Math.Abs((int)v)) / 32768.0; }
    // Toca em estéreo no dispositivo escolhido e espera terminar
    public static void Tocar(short[] esq, short[] dir, int taxa) {
        Formato f = new Formato { Tag = 1, Canais = 2, Taxa = taxa, Bytes = taxa * 4, Bloco = 4, Bits = 16 }; IntPtr h; int r = waveOutOpen(out h, Saida, ref f, IntPtr.Zero, IntPtr.Zero, 0);
        if (r != 0) throw new Exception("a saída de som não abriu (código " + r + ")");
        short[] m = new short[esq.Length * 2]; for (int i = 0; i < esq.Length; i++) { m[2 * i] = esq[i]; m[2 * i + 1] = dir[i]; }
        int tc = Marshal.SizeOf(typeof(Cab)); IntPtr dados = Marshal.AllocHGlobal(m.Length * 2), c = Marshal.AllocHGlobal(tc);
        try {
            Marshal.Copy(m, 0, dados, m.Length); Marshal.StructureToPtr(new Cab { Dados = dados, Tam = (uint)(m.Length * 2) }, c, false);
            if (waveOutPrepareHeader(h, c, tc) != 0 || waveOutWrite(h, c, tc) != 0) throw new Exception("a saída de som não tocou");
            DateTime limite = DateTime.UtcNow.AddSeconds((double)esq.Length / taxa + 3);
            while ((((Cab)Marshal.PtrToStructure(c, typeof(Cab))).Flags & 1) == 0 && DateTime.UtcNow < limite) Thread.Sleep(20);
        } finally { waveOutReset(h); waveOutUnprepareHeader(h, c, tc); waveOutClose(h); Marshal.FreeHGlobal(c); Marshal.FreeHGlobal(dados); }
    }
    // Energia de uma única frequência no trecho (Goertzel)
    public static double Energia(short[] s, int ini, int n, double freq) { double k = 2 * Math.Cos(2 * Math.PI * freq / Taxa), a = 0, b = 0; for (int i = ini; i < ini + n; i++) { double c = s[i] / 32768.0 + k * a - b; b = a; a = c; } return Math.Sqrt(Math.Max(0, a * a + b * b - k * a * b)) / n; }
    public static bool Detecta(short[] s, double freq) {
        int bl = Taxa / 10, n = s.Length / bl; if (n < 12) return false;
        double fundo = 0; for (int i = 1; i < 6; i++) fundo = Math.Max(fundo, Energia(s, i * bl, bl, freq));
        int achou = 0; for (int i = 6; i < n; i++) if (Energia(s, i * bl, bl, freq) > Math.Max(fundo * 5, 0.00005)) achou++;
        return achou >= 4;
    }
    public static short[] Tom(double freq, int taxa, double seg) { int n = (int)(taxa * seg); short[] t = new short[n]; for (int i = 0; i < n; i++) { double env = Math.Min(1, Math.Min(i, n - i) / (taxa * 0.03)); t[i] = (short)(Math.Sin(2 * Math.PI * freq * i / taxa) * 12000 * env); } return t; }
    // Bipes curtos: o cancelamento de ruído dos notebooks apaga tons contínuos
    public static short[] Bipes(double freq, int taxa) { short[] b = Tom(freq, taxa, 0.16); int passo = (int)(taxa * 0.26); short[] t = new short[passo * 7]; for (int i = 0; i < 7; i++) Array.Copy(b, 0, t, i * passo, b.Length); return t; }
    public static bool TomCaptado(bool esquerdo, double freq) {
        short[] t = Bipes(freq, 44100), z = new short[t.Length]; Exception erro = null;
        Thread toca = new Thread(delegate() { try { Thread.Sleep(700); Tocar(esquerdo ? t : z, esquerdo ? z : t, 44100); } catch (Exception e) { erro = e; } }) { IsBackground = true };
        bool achou = false; try { achou = Detecta(Gravar(3200, delegate { toca.Start(); }, null), freq); }
        catch (Exception) { if ((toca.ThreadState & ThreadState.Unstarted) != 0) toca.Start(); } // sem microfone: toca mesmo assim para a pessoa ouvir
        toca.Join(6000); if (erro != null) throw erro; return achou;
    }
}
class Camera {
    public volatile bool Livre = true; volatile bool parar; readonly Action<Bitmap> quadro; readonly Action<string, bool> aviso;
    public Camera(Action<Bitmap> q, Action<string, bool> a) { quadro = q; aviso = a; }
    public void Iniciar() { Thread t = new Thread(Rodar) { IsBackground = true }; t.SetApartmentState(ApartmentState.MTA); t.Start(); }
    public void Parar() { parar = true; }

    [DllImport("mfplat.dll")] static extern int MFStartup(int v, int f);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IntPtr a, int n);
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IntPtr t);
    [DllImport("mf.dll")] static extern int MFEnumDeviceSources(IntPtr a, out IntPtr lista, out int n);
    [DllImport("mfreadwrite.dll")] static extern int MFCreateSourceReaderFromMediaSource(IntPtr fonte, IntPtr a, out IntPtr leitor);
    // Chamadas COM pela posição na tabela de métodos das interfaces IMF*
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGuid(IntPtr t, ref Guid k, ref Guid v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSet32(IntPtr t, ref Guid k, int v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGet32(IntPtr t, ref Guid k, out int v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGet64(IntPtr t, ref Guid k, out long v);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DTexto(IntPtr t, ref Guid k, out IntPtr v, out int n);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DAtiva(IntPtr t, ref Guid iid, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DNada(IntPtr t);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSetTipo(IntPtr t, int s, IntPtr res, IntPtr tipo);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DGetTipo(IntPtr t, int s, out IntPtr tipo);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DLer(IntPtr t, int s, int fl, out int idx, out int stat, out long ts, out IntPtr am);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DSai(IntPtr t, out IntPtr o);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int DTrava(IntPtr t, out IntPtr p, out int max, out int n);
    static T M<T>(IntPtr o, int i) where T : class { return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size), typeof(T)) as T; }
    static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr, new IntPtr(-1)); }
    static void Solta(ref IntPtr p) { if (p != IntPtr.Zero) { Marshal.Release(p); p = IntPtr.Zero; } }
    static Guid kFonte = new Guid("c60ac5fe-252a-478f-a0ef-bc8fa5f7cad3"), vVideoCap = new Guid("8ac3587a-4ae7-42d8-99e0-0a6013eef90f"), kNome = new Guid("60d0e559-52f8-4fa2-bbce-acdb34a8ec01"), iFonte = new Guid("279a808d-aec7-40c8-9c6b-a6b492c78a66"),
        kProc = new Guid("fb394f3d-ccf1-42ee-bbb3-f9b845d5681d"), kMaior = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), vVideo = new Guid("73646976-0000-0010-8000-00AA00389B71"), kSub = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), vRgb = new Guid("00000016-0000-0010-8000-00AA00389B71"),
        kTam = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), kPasso = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");
    const int PrimeiroVideo = unchecked((int)0xFFFFFFFC);

    void Rodar() {
        bool iniciou = false;
        try {
            Ok(MFStartup(0x20070, 0)); iniciou = true; IntPtr at = IntPtr.Zero, lista; int n;
            Ok(MFCreateAttributes(out at, 1)); try { Ok(M<DGuid>(at, 24)(at, ref kFonte, ref vVideoCap)); Ok(MFEnumDeviceSources(at, out lista, out n)); } finally { Solta(ref at); }
            if (n == 0) { aviso("Nenhuma câmera encontrada. Verifique a trava física.", false); return; }
            string erro = ""; bool foi = false;
            for (int i = 0; i < n; i++) { IntPtr d = Marshal.ReadIntPtr(lista, i * IntPtr.Size); try { if (!foi && !parar) { Usar(d); foi = true; } } catch (Exception e) { erro = Marshal.GetHRForException(e) == unchecked((int)0x80070005) ? "Acesso negado. Libere em Configurações > Privacidade > Câmera." : "A câmera não abriu: " + e.Message; } finally { Solta(ref d); } }
            Marshal.FreeCoTaskMem(lista); if (!foi && !parar) aviso(erro, false);
        } catch (Exception e) { aviso("Falha na câmera: " + e.Message, false); } finally { if (iniciou) MFShutdown(); }
    }
    void Usar(IntPtr disp) {
        IntPtr fonte = IntPtr.Zero, at = IntPtr.Zero, leitor = IntPtr.Zero, tipo = IntPtr.Zero, real = IntPtr.Zero, txt; int tn; string nome = "Câmera";
        if (M<DTexto>(disp, 13)(disp, ref kNome, out txt, out tn) >= 0) { nome = Marshal.PtrToStringUni(txt); Marshal.FreeCoTaskMem(txt); }
        try {
            Ok(M<DAtiva>(disp, 33)(disp, ref iFonte, out fonte)); Ok(MFCreateAttributes(out at, 1)); Ok(M<DSet32>(at, 21)(at, ref kProc, 1)); Ok(MFCreateSourceReaderFromMediaSource(fonte, at, out leitor));
            Ok(MFCreateMediaType(out tipo)); Ok(M<DGuid>(tipo, 24)(tipo, ref kMaior, ref vVideo)); Ok(M<DGuid>(tipo, 24)(tipo, ref kSub, ref vRgb)); Ok(M<DSetTipo>(leitor, 7)(leitor, PrimeiroVideo, IntPtr.Zero, tipo));
            Ok(M<DGetTipo>(leitor, 6)(leitor, PrimeiroVideo, out real)); long wh; Ok(M<DGet64>(real, 8)(real, ref kTam, out wh)); int w = (int)(wh >> 32), h = (int)wh, passo; if (M<DGet32>(real, 7)(real, ref kPasso, out passo) < 0) passo = w * 4;
            DLer ler = M<DLer>(leitor, 9); int bons = 0, total = 0; bool disse = false;
            while (!parar) {
                int ix, st; long ts; IntPtr am, buf = IntPtr.Zero, p; Ok(ler(leitor, PrimeiroVideo, 0, out ix, out st, out ts, out am)); if ((st & 3) != 0) { Solta(ref am); throw new Exception("a transmissão foi interrompida"); }
                if (am == IntPtr.Zero) continue;
                try {
                    total++; if (!Livre) continue; Ok(M<DSai>(am, 41)(am, out buf)); int mx, tam; Ok(M<DTrava>(buf, 3)(buf, out p, out mx, out tam));
                    try { if (tam < w * h * 4) continue; Bitmap b = Copia(p, w, h, passo); if (Contraste(b) > 8) bons++; Livre = false; quadro(b); } finally { M<DNada>(buf, 4)(buf); }
                } finally { Solta(ref buf); Solta(ref am); }
                if (!disse && bons >= 10) { disse = true; aviso("Imagem recebida: " + nome + ", " + w + "x" + h, true); }
                else if (!disse && total == 90) aviso("A imagem está preta ou lisa. Verifique a trava física da câmera.", false);
            }
        } finally { Solta(ref real); Solta(ref tipo); Solta(ref leitor); Solta(ref at); Solta(ref fonte); M<DNada>(disp, 34)(disp); }
    }
    static Bitmap Copia(IntPtr p, int w, int h, int passo) {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb); BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, b.PixelFormat); byte[] l = new byte[w * 4];
        for (int y = 0; y < h; y++) { Marshal.Copy(new IntPtr(p.ToInt64() + (long)(passo < 0 ? h - 1 - y : y) * w * 4), l, 0, l.Length); Marshal.Copy(l, 0, new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), l.Length); }
        b.UnlockBits(d); return b;
    }
    static double Contraste(Bitmap b) { double s = 0, q = 0; int n = 0; for (int y = 4; y < b.Height; y += b.Height / 12) for (int x = 4; x < b.Width; x += b.Width / 16) { double v = b.GetPixel(x, y).G; s += v; q += v * v; n++; } return Math.Sqrt(Math.Max(0, q / n - s / n * (s / n))); }
}
