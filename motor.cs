// Motor dos testes de desktop: sensores (NVML/ADL), carga 3D (OpenGL), memória de vídeo (OpenCL), processador e RAM.
// Só usa o que o driver de vídeo e o Windows já trazem.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

class Leitura {
    public string Et = ""; public double Temp = -1, Fan = -1, Watts = -1, Clock = -1, Uso = -1, Cpu = -1; // -1 = a placa não informou
    public int Pcie = -1; public ulong Limites;
}

// ---------- Sensores ----------
static class Sensores {
    [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong Total, Livre, Usada; }
    [StructLayout(LayoutKind.Sequential)] struct Uso { public uint Gpu, Mem; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)] struct Pci { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 16)] public string Antigo; public uint Dominio, Bus, Disp, Id, Sub; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string BusId; }
    [DllImport("nvml.dll")] static extern int nvmlInit_v2();
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCount_v2(out uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetName(IntPtr d, StringBuilder s, uint n);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetUUID(IntPtr d, StringBuilder s, uint n);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlDeviceGetVbiosVersion(IntPtr d, StringBuilder s, uint n);
    [DllImport("nvml.dll", CharSet = CharSet.Ansi)] static extern int nvmlSystemGetDriverVersion(StringBuilder s, uint n);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Mem m);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPciInfo_v3(IntPtr d, out Pci p);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int tipo, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr d, int tipo, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out Uso u);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetNumGpuCores(IntPtr d, out uint v);
    [DllImport("nvml.dll")] static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr d, out ulong v);

    delegate IntPtr Aloca(int n);
    [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Create(Aloca a, int conectados, out IntPtr ctx);
    [DllImport("atiadlxx.dll")] static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, out int n);
    [DllImport("atiadlxx.dll")] static extern int ADL2_Adapter_AdapterInfo_Get(IntPtr ctx, IntPtr info, int tam);
    [DllImport("atiadlxx.dll")] static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx, int adaptador, IntPtr saida);
    static readonly Aloca aloca = delegate(int n) { return Marshal.AllocCoTaskMem(n); };

    static IntPtr nv, adl; static int adlIdx = -1; static bool aberto; static readonly object trava = new object();
    public static bool Nvidia { get { return nv != IntPtr.Zero; } }
    public static string Nome = "", Uuid = "", Vbios = "", Driver = ""; public static ulong MemTotal, MemLivre; public static uint Nucleos, PciId, PciSub, LargMax, GerMax; public static double Limite = -1;

    public static void Abrir() {
        lock (trava) {
            if (aberto) return; aberto = true;
            try { AbrirNv(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (BadImageFormatException) { }
            if (nv == IntPtr.Zero) try { AbrirAdl(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { } catch (BadImageFormatException) { }
        }
    }
    static uint U(int r, uint v) { return r == 0 ? v : 0; }
    static void AbrirNv() {
        uint n, v; IntPtr d; if (nvmlInit_v2() != 0 || nvmlDeviceGetCount_v2(out n) != 0 || n == 0 || nvmlDeviceGetHandleByIndex_v2(0, out d) != 0) return;
        nv = d; StringBuilder s = new StringBuilder(96); if (nvmlDeviceGetName(d, s, 96) == 0) Nome = s.ToString();
        s = new StringBuilder(96); if (nvmlDeviceGetUUID(d, s, 96) == 0) Uuid = s.ToString();
        s = new StringBuilder(96); if (nvmlDeviceGetVbiosVersion(d, s, 96) == 0) Vbios = s.ToString();
        s = new StringBuilder(96); if (nvmlSystemGetDriverVersion(s, 96) == 0) Driver = s.ToString();
        Pci p; if (nvmlDeviceGetPciInfo_v3(d, out p) == 0) { PciId = p.Id; PciSub = p.Sub; }
        Nucleos = Opcional(delegate { uint x; return U(nvmlDeviceGetNumGpuCores(d, out x), x); });
        LargMax = U(nvmlDeviceGetMaxPcieLinkWidth(d, out v), v); GerMax = U(nvmlDeviceGetMaxPcieLinkGeneration(d, out v), v);
        if (nvmlDeviceGetEnforcedPowerLimit(d, out v) == 0) Limite = v / 1000.0;
        AtualizaMem();
    }
    static uint Opcional(Func<uint> f) { try { return f(); } catch (EntryPointNotFoundException) { return 0; } }
    public static void AtualizaMem() { Mem m; if (nv != IntPtr.Zero && nvmlDeviceGetMemoryInfo(nv, out m) == 0) { MemTotal = m.Total; MemLivre = m.Livre; } }
    static void AbrirAdl() {
        int n; if (ADL2_Main_Control_Create(aloca, 1, out adl) != 0 || ADL2_Adapter_NumberOfAdapters_Get(adl, out n) != 0 || n < 1) return;
        const int tam = 1572; IntPtr b = Marshal.AllocHGlobal(tam * n);
        try {
            for (int i = 0; i < tam * n; i++) Marshal.WriteByte(b, i, 0);
            if (ADL2_Adapter_AdapterInfo_Get(adl, b, tam * n) != 0) return;
            for (int i = 0; i < n; i++) {
                int idx = Marshal.ReadInt32(b, i * tam + 4); int[] s = Pm(idx); if (s == null || (s[8] < 0 && s[27] < 0 && s[28] < 0)) continue;
                bool ventoinha = s[14] >= 0; if (adlIdx < 0 || ventoinha) { adlIdx = idx; Nome = Marshal.PtrToStringAnsi(new IntPtr(b.ToInt64() + i * tam + 280)); } if (ventoinha) break; // ventoinha = placa dedicada
            }
        } finally { Marshal.FreeHGlobal(b); }
    }
    static int[] Pm(int idx) {
        const int tam = 4 + 256 * 8; IntPtr b = Marshal.AllocHGlobal(tam);
        try {
            for (int i = 0; i < tam; i++) Marshal.WriteByte(b, i, 0); Marshal.WriteInt32(b, tam);
            if (ADL2_New_QueryPMLogData_Get(adl, idx, b) != 0) return null;
            int[] r = new int[256]; for (int i = 0; i < 256; i++) r[i] = Marshal.ReadInt32(b, 4 + i * 8) != 0 ? Marshal.ReadInt32(b, 8 + i * 8) : -1; return r;
        } finally { Marshal.FreeHGlobal(b); }
    }
    public static bool Tem { get { return nv != IntPtr.Zero || adlIdx >= 0; } }
    public static Leitura Ler() {
        Leitura l = new Leitura(); uint v;
        lock (trava) {
            if (nv != IntPtr.Zero) {
                Uso u; ulong t;
                if (nvmlDeviceGetTemperature(nv, 0, out v) == 0) l.Temp = v; if (nvmlDeviceGetPowerUsage(nv, out v) == 0) l.Watts = v / 1000.0;
                if (nvmlDeviceGetFanSpeed(nv, out v) == 0) l.Fan = v; if (nvmlDeviceGetClockInfo(nv, 0, out v) == 0) l.Clock = v;
                if (nvmlDeviceGetUtilizationRates(nv, out u) == 0) l.Uso = u.Gpu; if (nvmlDeviceGetCurrPcieLinkWidth(nv, out v) == 0) l.Pcie = (int)v;
                if (nvmlDeviceGetCurrentClocksThrottleReasons(nv, out t) == 0) l.Limites = t;
            } else if (adlIdx >= 0) {
                int[] s = Pm(adlIdx); if (s != null) { l.Temp = s[8] >= 0 ? s[8] : s[28] >= 0 ? s[28] : s[27]; l.Watts = s[23]; l.Fan = s[15]; l.Clock = s[1]; l.Uso = s[19]; l.Pcie = s[41]; }
            }
        }
        return l;
    }
}

// ---------- Carga 3D com conferência de imagem ----------
class Carga3D {
    [StructLayout(LayoutKind.Sequential)] struct Pfd { public short Tam, Versao; public uint Flags; public byte Tipo, Cor, R, Rs, G, Gs, B, Bs, A, As, Ac, Acr, Acg, Acb, Aca, Prof, Sten, Aux, Camada, Res; public uint Mc, Mv, Md; }
    [StructLayout(LayoutKind.Sequential)] struct Ret { public int L, T, R, B; }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out Ret r);
    [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(IntPtr dc, ref Pfd p);
    [DllImport("gdi32.dll")] static extern bool SetPixelFormat(IntPtr dc, int f, ref Pfd p);
    [DllImport("gdi32.dll")] static extern bool SwapBuffers(IntPtr dc);
    const string GL = "opengl32.dll";
    [DllImport(GL)] static extern IntPtr wglGetCurrentContext();
    [DllImport(GL)] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport(GL)] static extern bool wglMakeCurrent(IntPtr dc, IntPtr rc);
    [DllImport(GL)] static extern bool wglDeleteContext(IntPtr rc);
    [DllImport(GL, CharSet = CharSet.Ansi)] static extern IntPtr wglGetProcAddress(string n);
    [DllImport(GL)] static extern IntPtr glGetString(int n);
    [DllImport(GL)] static extern int glGetError();
    [DllImport(GL)] static extern void glGenTextures(int n, out uint t);
    [DllImport(GL)] static extern void glBindTexture(int a, uint t);
    [DllImport(GL)] static extern void glTexImage2D(int a, int nivel, int fi, int w, int h, int borda, int f, int tipo, IntPtr d);
    [DllImport(GL)] static extern void glTexParameteri(int a, int p, int v);
    [DllImport(GL)] static extern void glViewport(int x, int y, int w, int h);
    [DllImport(GL)] static extern void glDrawArrays(int modo, int i, int n);
    [DllImport(GL)] static extern void glFinish();
    [DllImport(GL)] static extern void glReadPixels(int x, int y, int w, int h, int f, int t, byte[] d);
    delegate uint DCria(int t); delegate uint DCriaP(); delegate void DFonte(uint s, int n, string[] t, IntPtr tam); delegate void DUm(uint s); delegate void DDois(uint a, uint b);
    delegate void DIv(uint s, int p, out int v); delegate void DLog(uint s, int n, out int t, StringBuilder b); delegate int DLoc(uint p, string n); delegate void DF1(int l, float a); delegate void DF2(int l, float a, float b);
    delegate void DGen(int n, out uint f); delegate void DBind(int a, uint f); delegate void DAnexa(int a, int p, int tt, uint t, int n); delegate int DEstado(int a); delegate void DBlit(int a, int b, int c, int d, int e, int f, int g, int h, int m, int l); delegate bool DInt(int n);
    static T P<T>(string n) where T : class { IntPtr p = wglGetProcAddress(n); long v = p.ToInt64(); if (v >= -1 && v <= 3) throw new Exception("o driver de vídeo não oferece " + n + ". Instale o driver do fabricante"); return (T)(object)Marshal.GetDelegateForFunctionPointer(p, typeof(T)); }

    const string Vert = "#version 130\nvoid main(){ vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2); gl_Position=vec4(p*2.0-1.0,0.0,1.0); }";
    const string Frag = @"#version 130
uniform float t; uniform vec2 r; out vec4 cor;
float de(vec3 p, out float o){ vec3 z=p; float dr=1.0,R=0.0; o=9.0;
 for(int i=0;i<9;i++){ R=max(length(z),1e-5); if(R>2.0) break; o=min(o,dot(z,z)); float a=acos(clamp(z.z/R,-1.0,1.0))*8.0+t*0.4,b=atan(z.y,z.x)*8.0,q=pow(R,7.0); dr=q*8.0*dr+1.0; z=q*R*vec3(sin(a)*cos(b),sin(a)*sin(b),cos(a))+p; }
 return 0.5*log(R)*R/dr; }
void main(){ vec2 u=(gl_FragCoord.xy*2.0-r)/r.y; float c=cos(t*0.25),s=sin(t*0.25),o=0.0,k; mat3 m=mat3(c,0.0,s,0.0,1.0,0.0,-s,0.0,c);
 vec3 ro=m*vec3(0.0,0.35,-2.35),rd=m*normalize(vec3(u.x,u.y-0.2,1.75)); float d=0.0,h=1.0; int i;
 for(i=0;i<140;i++){ h=de(ro+rd*d,o); if(h<0.0006*d||d>5.0) break; d+=h*0.8; }
 vec3 f=mix(vec3(0.03,0.04,0.09),vec3(0.16,0.05,0.24),u.y*0.5+0.5);
 if(d<5.0){ vec3 p=ro+rd*d; vec2 e=vec2(0.0008,0.0); vec3 n=normalize(vec3(de(p+e.xyy,k)-de(p-e.xyy,k),de(p+e.yxy,k)-de(p-e.yxy,k),de(p+e.yyx,k)-de(p-e.yyx,k)));
  vec3 l=normalize(vec3(0.6,0.8,-0.5)); float so=1.0,x=0.02; for(int j=0;j<40;j++){ float g=de(p+n*0.002+l*x,k); so=min(so,10.0*g/x); if(g<0.0004) break; x+=clamp(g,0.005,0.1); if(x>2.0) break; }
  vec3 b=0.5+0.5*cos(vec3(0.0,1.2,2.6)+o*5.0+0.6); f=b*(0.15+max(dot(n,l),0.0)*max(so,0.0))*(1.0-float(i)/160.0)+pow(max(dot(reflect(rd,n),l),0.0),24.0)*0.4*max(so,0.0); }
 cor=vec4(pow(clamp(f,0.0,1.0),vec3(0.75)),1.0); }";

    readonly IntPtr janela; Thread th; volatile bool parar;
    public volatile string Placa = "", Falha = ""; public volatile int Fps, Conferidas; long erros; public long Erros { get { return Interlocked.Read(ref erros); } }
    public int LargTeste, AltTeste;
#if AUTOTESTE
    public static bool Estraga; // controle: simula um artefato
#endif
    public Carga3D(IntPtr hwnd) { janela = hwnd; }
    public void Iniciar() { th = new Thread(delegate() { try { Roda(); } catch (Exception x) { Falha = x.Message; } }) { IsBackground = true }; th.Start(); }
    public void Parar() { parar = true; if (th != null) th.Join(5000); }

    void Roda() {
        wglGetCurrentContext(); // carrega o OpenGL antes de escolher o formato
        IntPtr dc = GetDC(janela), rc = IntPtr.Zero;
        Pfd p = new Pfd { Tam = (short)Marshal.SizeOf(typeof(Pfd)), Versao = 1, Flags = 0x25, Cor = 32, Prof = 0 };
        try {
            int f = ChoosePixelFormat(dc, ref p); if (f == 0 || !SetPixelFormat(dc, f, ref p)) throw new Exception("o Windows não abriu a tela 3D");
            rc = wglCreateContext(dc); if (rc == IntPtr.Zero || !wglMakeCurrent(dc, rc)) throw new Exception("o driver de vídeo não iniciou o OpenGL");
            Placa = Marshal.PtrToStringAnsi(glGetString(0x1F01)) ?? ""; Desenha(dc);
        } finally { wglMakeCurrent(IntPtr.Zero, IntPtr.Zero); if (rc != IntPtr.Zero) wglDeleteContext(rc); ReleaseDC(janela, dc); }
    }
    void Desenha(IntPtr dc) {
        DCria cria = P<DCria>("glCreateShader"); DFonte fonte = P<DFonte>("glShaderSource"); DUm comp = P<DUm>("glCompileShader"), liga = P<DUm>("glLinkProgram"), usa = P<DUm>("glUseProgram"); DIv iv = P<DIv>("glGetShaderiv"), piv = P<DIv>("glGetProgramiv"); DLog lg = P<DLog>("glGetShaderInfoLog"); DDois anexaS = P<DDois>("glAttachShader");
        DLoc loc = P<DLoc>("glGetUniformLocation"); DF1 f1 = P<DF1>("glUniform1f"); DF2 f2 = P<DF2>("glUniform2f"); DGen gen = P<DGen>("glGenFramebuffers"); DBind bind = P<DBind>("glBindFramebuffer"); DAnexa anexa = P<DAnexa>("glFramebufferTexture2D"); DEstado est = P<DEstado>("glCheckFramebufferStatus"); DBlit blit = P<DBlit>("glBlitFramebuffer");
        try { P<DInt>("wglSwapIntervalEXT")(0); } catch (Exception) { } // sem limite de quadros
        uint prog = P<DCriaP>("glCreateProgram")(); int ok, n;
        foreach (KeyValuePair<int, string> k in new Dictionary<int, string> { { 0x8B31, Vert }, { 0x8B30, Frag } }) { uint s = cria(k.Key); fonte(s, 1, new[] { k.Value }, IntPtr.Zero); comp(s); iv(s, 0x8B81, out ok); if (ok == 0) { StringBuilder b = new StringBuilder(2048); lg(s, 2048, out n, b); throw new Exception("shader: " + b); } anexaS(prog, s); }
        liga(prog); piv(prog, 0x8B82, out ok); if (ok == 0) throw new Exception("o driver não montou o programa 3D"); usa(prog);
        int lt = loc(prog, "t"), lr = loc(prog, "r"); uint tex, fbo; glGenTextures(1, out tex); gen(1, out fbo);
        int w = 640, h = 360;
        Action prepara = delegate { glBindTexture(0xDE1, tex); glTexImage2D(0xDE1, 0, 0x8058, w, h, 0, 0x1908, 0x1401, IntPtr.Zero); glTexParameteri(0xDE1, 0x2801, 0x2601); glTexParameteri(0xDE1, 0x2800, 0x2601); bind(0x8D40, fbo); anexa(0x8D40, 0x8CE0, 0xDE1, tex, 0); if (est(0x8D40) != 0x8CD5) throw new Exception("o driver não criou a tela interna"); glViewport(0, 0, w, h); f2(lr, w, h); };
        Stopwatch r = Stopwatch.StartNew(); Func<float, double> passe = delegate(float t) { double a = r.Elapsed.TotalMilliseconds; f1(lt, t); glDrawArrays(4, 0, 3); glFinish(); return r.Elapsed.TotalMilliseconds - a; };
        prepara(); passe(1); double ms = 0; for (int i = 0; i < 5; i++) ms = passe(1);
        // Escolhe a resolução para cada desenho ficar curto: acima de 2 s o Windows reiniciaria o driver.
        double cabe = Math.Sqrt(30 / Math.Max(ms, 0.05)); foreach (int l in new[] { 2560, 1920, 1280, 960 }) if (l <= 640 * cabe) { w = l; h = l * 9 / 16; prepara(); break; }
        LargTeste = w; AltTeste = h; byte[] certa = null; int vezes = 1, quadros = 0; double ultimo = 0, conf = -99999;
        for (int i = 0; i < 40 && !parar; i++) passe(1); // aquece antes de guardar a imagem de referência
        while (!parar) {
            double ini = r.Elapsed.TotalMilliseconds; float t = (float)(ini / 1000 % 600);
            if (ini - conf > 4000) { // a mesma cena tem de sair idêntica, pixel a pixel; diferença = artefato
                conf = ini; passe(1); byte[] px = new byte[w * h * 4]; glReadPixels(0, 0, w, h, 0x1908, 0x1401, px);
#if AUTOTESTE
                if (Estraga && certa != null) px[w * h * 2] ^= 1;
#endif
                if (certa == null) { if (px.Distinct().Count() < 8) throw new Exception("a placa devolveu uma imagem vazia"); certa = px; } else { long e = 0; for (int i = 0; i < px.Length; i++) if (px[i] != certa[i]) e++; Interlocked.Add(ref erros, e); Conferidas++; }
            }
            f1(lt, t); for (int i = 0; i < vezes; i++) glDrawArrays(4, 0, 3); glFinish();
            double gasto = r.Elapsed.TotalMilliseconds - ini; if (gasto < 14 && vezes < 60) vezes++; else if (gasto > 30 && vezes > 1) vezes--;
            Ret c; GetClientRect(janela, out c); if (c.R > 0 && c.B > 0) { bind(0x8CA9, 0); blit(0, 0, w, h, 0, 0, c.R, c.B, 0x4000, 0x2601); SwapBuffers(dc); bind(0x8D40, fbo); }
            quadros++; if (r.Elapsed.TotalMilliseconds - ultimo >= 1000) { Fps = (int)Math.Round(quadros * 1000 / (r.Elapsed.TotalMilliseconds - ultimo)); quadros = 0; ultimo = r.Elapsed.TotalMilliseconds; int g = glGetError(); if (g != 0) throw new Exception("o driver de vídeo falhou durante o teste (código " + g.ToString("X") + ")"); }
        }
    }
}

// ---------- Memória de vídeo ----------
class TesteVram {
    const string CL = "OpenCL.dll";
    [DllImport(CL)] static extern int clGetPlatformIDs(uint n, IntPtr[] p, out uint q);
    [DllImport(CL)] static extern int clGetDeviceIDs(IntPtr p, ulong tipo, uint n, IntPtr[] d, out uint q);
    [DllImport(CL)] static extern int clGetDeviceInfo(IntPtr d, int o, IntPtr n, byte[] v, out IntPtr q);
    [DllImport(CL)] static extern IntPtr clCreateContext(IntPtr p, uint n, IntPtr[] d, IntPtr cb, IntPtr u, out int e);
    [DllImport(CL)] static extern IntPtr clCreateCommandQueue(IntPtr c, IntPtr d, ulong p, out int e);
    [DllImport(CL, CharSet = CharSet.Ansi)] static extern IntPtr clCreateProgramWithSource(IntPtr c, uint n, string[] s, IntPtr t, out int e);
    [DllImport(CL, CharSet = CharSet.Ansi)] static extern int clBuildProgram(IntPtr p, uint n, IntPtr[] d, string o, IntPtr cb, IntPtr u);
    [DllImport(CL, CharSet = CharSet.Ansi)] static extern IntPtr clCreateKernel(IntPtr p, string n, out int e);
    [DllImport(CL)] static extern IntPtr clCreateBuffer(IntPtr c, ulong f, IntPtr n, IntPtr h, out int e);
    [DllImport(CL)] static extern int clSetKernelArg(IntPtr k, uint i, IntPtr n, ref IntPtr v);
    [DllImport(CL)] static extern int clSetKernelArg(IntPtr k, uint i, IntPtr n, ref uint v);
    [DllImport(CL)] static extern int clEnqueueNDRangeKernel(IntPtr q, IntPtr k, uint d, IntPtr o, IntPtr[] g, IntPtr l, uint n, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clEnqueueReadBuffer(IntPtr q, IntPtr b, uint bl, IntPtr o, IntPtr n, uint[] v, uint c, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clEnqueueWriteBuffer(IntPtr q, IntPtr b, uint bl, IntPtr o, IntPtr n, uint[] v, uint c, IntPtr w, IntPtr e);
    [DllImport(CL)] static extern int clFinish(IntPtr q);
    [DllImport(CL)] static extern int clReleaseMemObject(IntPtr m);
    [DllImport(CL)] static extern int clReleaseCommandQueue(IntPtr q);
    [DllImport(CL)] static extern int clReleaseContext(IntPtr c);
    const string Fonte = @"uint v(uint i,uint s){ return ((i*2654435761u)^(i>>15))^s; }
kernel void grava(global uint4*a,uint b,uint s){ uint g=get_global_id(0),i=g*4u+b; a[g]=(uint4)(v(i,s),v(i+1u,s),v(i+2u,s),v(i+3u,s)); }
kernel void confere(global uint4*a,uint b,uint s,volatile global uint*e){ uint g=get_global_id(0),i=g*4u+b; uint4 c=(uint4)(v(i,s),v(i+1u,s),v(i+2u,s),v(i+3u,s)); if(any(a[g]!=c)) atomic_inc(e); }";
#if AUTOTESTE
    public static bool Estraga; // controle: troca um valor já gravado
#endif
    public string Placa = ""; public long Mb, TotalMb; public long Erros; public int Voltas; public double GBs; public bool Integrada;
    static byte[] Info(IntPtr d, int o) { byte[] b = new byte[512]; IntPtr q; return clGetDeviceInfo(d, o, new IntPtr(512), b, out q) == 0 ? b.Take((int)q).ToArray() : new byte[8]; }
    static string Txt(IntPtr d, int o) { return Encoding.ASCII.GetString(Info(d, o)).Trim('\0', ' '); }
    static void Ck(int e, string onde) { if (e != 0) throw new Exception(onde + " falhou (código " + e + ")"); }
    public void Rodar(int segundos, Func<bool> cancelou, Action<string> diz) {
        uint n; Ck(clGetPlatformIDs(0, null, out n), "Procurar a placa"); IntPtr[] ps = new IntPtr[n]; clGetPlatformIDs(n, ps, out n); IntPtr dev = IntPtr.Zero, plat = IntPtr.Zero; long melhor = -1;
        foreach (IntPtr p in ps) { uint k; if (clGetDeviceIDs(p, 4, 0, null, out k) != 0 || k == 0) continue; IntPtr[] ds = new IntPtr[k]; clGetDeviceIDs(p, 4, k, ds, out k); foreach (IntPtr d in ds) { bool uni = BitConverter.ToInt32(Info(d, 0x1035), 0) != 0; long m = BitConverter.ToInt64(Info(d, 0x101F), 0), nota = uni ? 0 : m; if (nota > melhor) { melhor = nota; dev = d; plat = p; Integrada = uni; TotalMb = m >> 20; Placa = Txt(d, 0x102B); } } }
        if (dev == IntPtr.Zero) throw new Exception("nenhuma placa de vídeo com OpenCL. Instale o driver do fabricante");
        Sensores.AtualizaMem(); long livre = Sensores.Nvidia ? (long)(Sensores.MemLivre >> 20) : TotalMb * 85 / 100;
        long alvo = Integrada ? Math.Min(512, TotalMb / 4) : livre * 92 / 100, maxB = BitConverter.ToInt64(Info(dev, 0x1010), 0) >> 20, bloco = Math.Min(256, maxB);
        int e; IntPtr c = clCreateContext(IntPtr.Zero, 1, new[] { dev }, IntPtr.Zero, IntPtr.Zero, out e); Ck(e, "Abrir a placa"); IntPtr q = IntPtr.Zero; List<IntPtr> bs = new List<IntPtr>(); IntPtr be = IntPtr.Zero;
        try {
            q = clCreateCommandQueue(c, dev, 0, out e); Ck(e, "Criar a fila"); IntPtr pr = clCreateProgramWithSource(c, 1, new[] { Fonte }, IntPtr.Zero, out e); Ck(e, "Preparar o teste"); Ck(clBuildProgram(pr, 1, new[] { dev }, "", IntPtr.Zero, IntPtr.Zero), "Compilar o teste");
            IntPtr kg = clCreateKernel(pr, "grava", out e); Ck(e, "Gravação"); IntPtr kc = clCreateKernel(pr, "confere", out e); Ck(e, "Conferência"); IntPtr pt = new IntPtr(IntPtr.Size), t4 = new IntPtr(4); IntPtr[] g = { new IntPtr(bloco * 1048576 / 16) };
            be = clCreateBuffer(c, 1, t4, IntPtr.Zero, out e); Ck(e, "Contador de erros"); uint[] z = { 0 }; Ck(clEnqueueWriteBuffer(q, be, 1, IntPtr.Zero, t4, z, 0, IntPtr.Zero, IntPtr.Zero), "Contador de erros"); Ck(clSetKernelArg(kc, 3, pt, ref be), "Contador de erros");
            Func<IntPtr, IntPtr, int, uint, int> roda = delegate(IntPtr k, IntPtr b, int i, uint s) { uint ini = (uint)(i * bloco * 262144); IntPtr bb = b; clSetKernelArg(k, 0, pt, ref bb); clSetKernelArg(k, 1, t4, ref ini); clSetKernelArg(k, 2, t4, ref s); int r = clEnqueueNDRangeKernel(q, k, 1, IntPtr.Zero, g, IntPtr.Zero, 0, IntPtr.Zero, IntPtr.Zero); return r != 0 ? r : clFinish(q); };
            while ((bs.Count + 1) * bloco <= alvo) { IntPtr b = clCreateBuffer(c, 1, new IntPtr(bloco * 1048576), IntPtr.Zero, out e); if (e != 0) break; if (roda(kg, b, bs.Count, 0) != 0) { clReleaseMemObject(b); break; } bs.Add(b); }
            if (bs.Count == 0) throw new Exception("a placa não liberou memória para o teste"); Mb = bs.Count * bloco;
            uint[] sem = { 0xAAAAAAAA, 0x55555555, 0, 0xFFFFFFFF, 0x9E3779B9, 0x61C88646 }; Stopwatch r0 = Stopwatch.StartNew(); double bytes = 0;
            do {
                uint s = sem[Voltas % sem.Length] ^ (uint)(Voltas / sem.Length * 0x01234567);
                foreach (IntPtr k in new[] { kg, kc }) {
#if AUTOTESTE
                    if (Estraga && k == kc) clEnqueueWriteBuffer(q, bs[bs.Count - 1], 1, new IntPtr(4096), t4, new uint[] { 12345 }, 0, IntPtr.Zero, IntPtr.Zero);
#endif
                    for (int i = 0; i < bs.Count; i++) { if (cancelou()) return; Ck(roda(k, bs[i], i, s), k == kg ? "Gravar na memória de vídeo" : "Conferir a memória de vídeo"); bytes += bloco * 1048576.0; }
                }
                Voltas++; uint[] res = new uint[1]; Ck(clEnqueueReadBuffer(q, be, 1, IntPtr.Zero, t4, res, 0, IntPtr.Zero, IntPtr.Zero), "Ler o resultado"); Erros = res[0]; GBs = bytes / 1e9 / r0.Elapsed.TotalSeconds;
                diz(Mb + " MB conferidos " + Voltas + " vez(es), " + Erros + " erro(s)");
            } while (r0.Elapsed.TotalSeconds < segundos);
        } finally { foreach (IntPtr b in bs) clReleaseMemObject(b); if (be != IntPtr.Zero) clReleaseMemObject(be); if (q != IntPtr.Zero) clReleaseCommandQueue(q); clReleaseContext(c); }
    }
}

// ---------- Processador e RAM ----------
class CargaCpu {
    volatile bool parar; int erros; readonly List<Thread> ts = new List<Thread>(); public int Erros { get { return erros; } }
    static double Conta() {
        double a = 1.0001, b = 0.9997, c = 1.0003, d = 0.9999, s = 0; ulong x = 88172645463325252UL;
        for (int i = 1; i < 3000000; i++) { a = a * 1.0000001 + b * 1e-9; b = b * 0.9999999 + c * 1e-9; c = c * 1.0000002 - d * 1e-9; d = Math.Sqrt(a * c) * 0.99999; x ^= x << 13; x ^= x >> 7; x ^= x << 17; s += d + (x & 255); }
        return s + a + b + c;
    }
    public void Iniciar() {
        double certo = Conta();
        for (int n = 0; n < Environment.ProcessorCount; n++) { Thread t = new Thread(delegate() { while (!parar) if (Conta() != certo) Interlocked.Increment(ref erros); }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start(); ts.Add(t); }
    }
    public void Parar() { parar = true; foreach (Thread t in ts) t.Join(3000); }
}

static class TesteRam {
    [StructLayout(LayoutKind.Sequential)] struct Mem { public uint Tam, Carga; public ulong Total, Livre, TotalP, LivreP, TotalV, LivreV, Ext; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    public static long LivreMb() { Mem m = new Mem { Tam = 64 }; return GlobalMemoryStatusEx(ref m) ? (long)(m.Livre >> 20) : 0; }
    // Preenche a maior parte da memória livre e confere, trocando o padrão até acabar o tempo. Devolve { MB, erros, voltas }.
    public static long[] Rodar(int segundos, Func<bool> cancelou, Action<string> diz) {
        const int N = 64 * 1024 * 1024 / 8; List<ulong[]> bs = new List<ulong[]>(); long alvo = LivreMb() * 75 / 100; long erros = 0, voltas = 0; Stopwatch r = Stopwatch.StartNew();
        try { while ((bs.Count + 1) * 64L <= alvo && !cancelou()) { bs.Add(new ulong[N]); if (LivreMb() < 700) break; } } catch (OutOfMemoryException) { }
        if (bs.Count == 0) throw new Exception("não há memória livre suficiente. Feche outros programas");
        ulong[] ps = { 0xAAAAAAAAAAAAAAAAUL, 0x5555555555555555UL, 0UL, ~0UL, 0x9E3779B97F4A7C15UL }; int nt = Math.Max(1, Math.Min(Environment.ProcessorCount, 12));
        do {
            ulong p = ps[voltas % ps.Length] ^ (ulong)(voltas / ps.Length) * 0x0102030405060708UL;
            foreach (bool grava in new[] { true, false }) {
                int prox = -1; bool gr = grava; Thread[] ts = Enumerable.Range(0, nt).Select(q => new Thread(delegate() {
                    int b; while ((b = Interlocked.Increment(ref prox)) < bs.Count && !cancelou()) { ulong[] a = bs[b]; ulong k = p ^ ((ulong)b << 32); if (gr) for (int i = 0; i < a.Length; i++) a[i] = k ^ (ulong)i * 0x9E3779B1UL; else { long e = 0; for (int i = 0; i < a.Length; i++) if (a[i] != (k ^ (ulong)i * 0x9E3779B1UL)) e++; if (e > 0) Interlocked.Add(ref erros, e); } }
                }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }).ToArray(); foreach (Thread t in ts) t.Start(); foreach (Thread t in ts) t.Join();
                if (cancelou()) return new[] { bs.Count * 64L, erros, voltas };
            }
            voltas++; diz(bs.Count * 64 + " MB conferidos " + voltas + " vez(es), " + erros + " erro(s)");
        } while (r.Elapsed.TotalSeconds < segundos);
        return new[] { bs.Count * 64L, erros, voltas };
    }
}
