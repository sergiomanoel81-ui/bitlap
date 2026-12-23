// Selo do relatório: cópia criptografada que só o comprador abre. O programa só tem a chave pública: fecha, mas não consegue abrir.
// Formato: "BITLAP01" | tamanho da chave (2 bytes) | chaves AES e HMAC em RSA-OAEP | IV | conteúdo gzip em AES-256-CBC | HMAC-SHA256 de tudo.
// Limite conhecido: o arquivo acusa edição, mas quem recompilar este código consegue criar um laudo falso do zero.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

static class Laudo {
    const string Publica = "<RSAKeyValue><Modulus>rT5DY33YlBF8ov2zziKRgtczRrgBL7PxuAP3ZyZJADSaTih/CDiwmlTeW3NsbfQfqmEyUooxg6E3fFveepyZoFKREmYita2i1ZHeUyD36kMlApt8yuBpf1Y0PoOK4cLaA46DtDbMwAopuw+FI0NACUHG0iAo44JImjQk3FIowec9m4MpH2mtuCz4ZTlPRWYB0UCX5gCS+Wfell8UoHAlZm9xYWu3VBCHmjGVYQwxwn4haMCquvx+AMhYPlf9d6EOiu/H6kj2KjX1XSgkIxHqFbw0IfW1h7o06lO1IpDpzOJWo0KorCY4wSbFpVBvC1vVdTdUTt/6+ps6uPmTl78M40gMr7yZxAdgUiD2+GfSUWuXm0MGyYb7KcWHsrrCsRsXfzl6SjVFEMVsfDvGTefOrJXiarK4EXJCV8ES+7V3O4jIg0HrOwlL2XHgs/2u4Z6jVnEblsntT4c5NpiQE8/PvFW4hQ9GrOwAm5IjrvPb/z+W4vVZIrZORDvt5INumWMh</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    public static readonly List<string> Historico = new List<string>(); // o que aconteceu nesta abertura do programa, inclusive testes refeitos
    public static readonly DateTime Aberto = DateTime.UtcNow;
    public static void Registra(string t) { lock (Historico) Historico.Add(DateTime.Now.ToString("dd/MM HH:mm:ss") + " " + t); }

    static List<string> Wmi(string escopo, string classe, params string[] campos) {
        List<string> r = new List<string>();
        try {
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(escopo, "SELECT * FROM " + classe)) foreach (ManagementObject o in q.Get()) r.Add(string.Join(" / ", campos.Select(c => { object v = o[c]; ushort[] u = v as ushort[]; return u != null ? new string(u.Where(x => x != 0).Select(x => (char)x).ToArray()) : Convert.ToString(v).Trim(); }).ToArray()));
        } catch (ManagementException) { } catch (COMException) { } catch (UnauthorizedAccessException) { }
        r.Sort(StringComparer.Ordinal); return r;
    }
    // Números de série das peças, para conferir pessoalmente que é o mesmo computador.
    static Dictionary<string, object> Pecas() {
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["placa-mãe"] = Wmi(@"root\cimv2", "Win32_BaseBoard", "Manufacturer", "Product", "SerialNumber"); d["identificador do PC"] = Wmi(@"root\cimv2", "Win32_ComputerSystemProduct", "UUID"); d["processador"] = Wmi(@"root\cimv2", "Win32_Processor", "Name", "ProcessorId");
        d["memória"] = Wmi(@"root\cimv2", "Win32_PhysicalMemory", "Manufacturer", "PartNumber", "SerialNumber"); d["discos"] = Wmi(@"root\cimv2", "Win32_DiskDrive", "Model", "SerialNumber"); d["vídeo"] = Wmi(@"root\cimv2", "Win32_VideoController", "Name", "PNPDeviceID");
#if DESKTOP
        d["identificador da placa NVIDIA"] = new List<string> { Sensores.Uuid };
#endif
        return d;
    }
    // Devolve o selo que vai no fim do relatório: uma cópia criptografada dos dados e o hash da parte visível.
    public static string Selo(string visivel, IEnumerable<Pagina> testes, PagHardware hw, object leituras) {
        string exe = Assembly.GetExecutingAssembly().Location, hash; using (SHA256 s = SHA256.Create()) using (FileStream f = File.OpenRead(exe)) hash = Hex(s.ComputeHash(f));
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["programa"] = (Programa.Desktop ? "BitLapPC " : "BitLap ") + Assembly.GetExecutingAssembly().GetName().Version.ToString(3); d["sha256"] = hash; d["gerado"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"); d["abertoUtc"] = Aberto.ToString("yyyy-MM-ddTHH:mm:ssZ"); d["ligadoHaMin"] = (long)(GetTickCount64() / 60000); d["administrador"] = Programa.Admin;
        d["testes"] = testes.Select(p => new Dictionary<string, object> { { "nome", p.Nome }, { "situacao", p.Situacao.ToString() }, { "detalhe", p.Detalhe }, { "defeitoMarcado", p.Defeito } }).ToArray(); d["hardware"] = hw.Itens; lock (Historico) d["historico"] = Historico.ToArray(); d["leituras"] = leituras; d["pecas"] = Pecas();
        using (SHA256 s = SHA256.Create()) d["sha256Visivel"] = Hex(s.ComputeHash(Encoding.UTF8.GetBytes(visivel.Replace("\r\n", "\n"))));
        return "<!--BITLAP-SELO:" + Convert.ToBase64String(Fecha(Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(d)))) + "-->";
    }
#if DESKTOP
    // Relatório em texto embaralhado: dificulta a leitura e acusa edição casual. Não é segredo (a regra está aqui); quem protege de verdade é o selo no fim.
    // Cada linha: número + conteúdo + verificador, invertida e com as letras trocadas; as linhas saem fora de ordem.
    static char Troca(char c) { return c == ' ' ? '\u00AA' : c >= 33 && c <= 126 ? (char)(33 + ((c - 33) * 37 + 11) % 94) : c >= 0xC0 && c <= 0xFF ? (char)(0xC0 + ((c - 0xC0) * 11 + 5) % 64) : c; }
    static string Sha(string t) { using (SHA256 s = SHA256.Create()) return Hex(s.ComputeHash(Encoding.UTF8.GetBytes(t))); }
    public static string Embaralha(IEnumerable<Pagina> testes, PagHardware hw, List<Leitura> leituras) {
        List<string> l = new List<string>(); Action<object[]> por = delegate(object[] c) { l.Add(string.Join("|", c.Select(x => new string((Convert.ToString(x) ?? "").Select(k => k == '|' ? '/' : char.IsControl(k) ? ' ' : k).ToArray())).ToArray())); };
        string hash; using (SHA256 s = SHA256.Create()) using (FileStream f = File.OpenRead(Assembly.GetExecutingAssembly().Location)) hash = Hex(s.ComputeHash(f));
        por(new object[] { "M", "BitLapPC " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3), hash, "gerado " + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"), "aberto " + Aberto.ToLocalTime().ToString("yyyy-MM-ddTHH:mm:sszzz"), "ligado ha " + GetTickCount64() / 60000 + " min", "administrador " + Programa.Admin });
        foreach (Pagina p in testes) por(new object[] { "T", p.Situacao, p.Nome + (p.Defeito ? " (defeito marcado)" : ""), p.Detalhe }); foreach (Dictionary<string, object> i in hw.Itens) por(new object[] { "H", i["status"], i["nome"], i["valor"] });
        lock (Historico) foreach (string h in Historico) por(new object[] { "E", h }); foreach (KeyValuePair<string, object> k in Pecas()) foreach (string v in (List<string>)k.Value) por(new object[] { "P", k.Key, v });
        // Leituras: máximos e médias a cada 10 s
        for (int i = 0; i < leituras.Count; i += 10) { List<Leitura> g = leituras.Skip(i).Take(10).ToList(); por(new object[] { "L", g[0].Et, g.Max(x => x.Temp), Math.Round(g.Average(x => x.Watts)), Math.Round(g.Average(x => x.Clock)), g.Max(x => x.Fan), Math.Round(g.Average(x => x.Uso)), g.Average(x => x.Cpu).ToString("0.0") }); }
        Random r = new Random(); string[] linhas = l.Select((t, i) => { string c = i.ToString("000") + t; c += Sha(c).Substring(0, 6); return new string(c.Reverse().Select(Troca).ToArray()); }).OrderBy(x => r.Next()).ToArray();
        string corpo = "BL2 " + l.Count + "\n" + string.Join("\n", linhas) + "\n"; return corpo + "#" + Sha(corpo) + "\n";
    }
#endif
    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static byte[] Fecha(byte[] claro) {
        byte[] ks = new byte[64], iv = new byte[16], env, cif; using (RNGCryptoServiceProvider g = new RNGCryptoServiceProvider()) { g.GetBytes(ks); g.GetBytes(iv); }
        using (RSACryptoServiceProvider r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.FromXmlString(Publica); env = r.Encrypt(ks, true); }
        using (MemoryStream z = new MemoryStream()) { using (GZipStream gz = new GZipStream(z, CompressionMode.Compress, true)) gz.Write(claro, 0, claro.Length); byte[] c = z.ToArray(); using (Aes a = Aes.Create()) { a.Key = ks.Take(32).ToArray(); a.IV = iv; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; using (ICryptoTransform t = a.CreateEncryptor()) cif = t.TransformFinalBlock(c, 0, c.Length); } }
        byte[] corpo = Encoding.ASCII.GetBytes("BITLAP01").Concat(new[] { (byte)(env.Length >> 8), (byte)env.Length }).Concat(env).Concat(iv).Concat(cif).ToArray();
        using (HMACSHA256 h = new HMACSHA256(ks.Skip(32).ToArray())) return corpo.Concat(h.ComputeHash(corpo)).ToArray();
    }
}
