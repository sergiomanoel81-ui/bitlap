// Laudo criptografado para o comprador. O programa só tem a chave pública: fecha o arquivo, mas não consegue abrir.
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
        d["memória"] = Wmi(@"root\cimv2", "Win32_PhysicalMemory", "Manufacturer", "PartNumber", "SerialNumber"); d["discos"] = Wmi(@"root\cimv2", "Win32_DiskDrive", "Model", "SerialNumber"); d["monitores"] = Wmi(@"root\wmi", "WmiMonitorID", "UserFriendlyName", "SerialNumberID"); d["vídeo"] = Wmi(@"root\cimv2", "Win32_VideoController", "Name", "PNPDeviceID");
#if DESKTOP
        d["identificador da placa NVIDIA"] = new List<string> { Sensores.Uuid };
#endif
        return d;
    }
    public static string Gerar(string pasta, string codigo, IEnumerable<Pagina> testes, PagHardware hw, object leituras) {
        string exe = Assembly.GetExecutingAssembly().Location, hash; using (SHA256 s = SHA256.Create()) using (FileStream f = File.OpenRead(exe)) hash = BitConverter.ToString(s.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
        Dictionary<string, object> d = new Dictionary<string, object>();
        d["programa"] = (Programa.Desktop ? "BitLapPC " : "BitLap ") + Assembly.GetExecutingAssembly().GetName().Version.ToString(3); d["sha256"] = hash; d["codigo"] = codigo; d["gerado"] = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:sszzz"); d["abertoUtc"] = Aberto.ToString("yyyy-MM-ddTHH:mm:ssZ"); d["ligadoHaMin"] = (long)(GetTickCount64() / 60000); d["administrador"] = Programa.Admin;
        d["testes"] = testes.Select(p => new Dictionary<string, object> { { "nome", p.Nome }, { "situacao", p.Situacao.ToString() }, { "detalhe", p.Detalhe }, { "defeitoMarcado", p.Defeito } }).ToArray(); d["hardware"] = hw.Itens; lock (Historico) d["historico"] = Historico.ToArray(); d["leituras"] = leituras; d["pecas"] = Pecas();
        byte[] arq = Fecha(Encoding.UTF8.GetBytes(new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Serialize(d))); string nome = "BitLap_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".bitlap", dest = Path.Combine(pasta, nome);
        try { File.WriteAllBytes(dest, arq); } catch (UnauthorizedAccessException) { dest = Desktop(nome); File.WriteAllBytes(dest, arq); } catch (IOException) { dest = Desktop(nome); File.WriteAllBytes(dest, arq); }
        return dest;
    }
    static string Desktop(string n) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), n); }
    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static byte[] Fecha(byte[] claro) {
        byte[] ks = new byte[64], iv = new byte[16], env, cif; using (RNGCryptoServiceProvider g = new RNGCryptoServiceProvider()) { g.GetBytes(ks); g.GetBytes(iv); }
        using (RSACryptoServiceProvider r = new RSACryptoServiceProvider()) { r.PersistKeyInCsp = false; r.FromXmlString(Publica); env = r.Encrypt(ks, true); }
        using (MemoryStream z = new MemoryStream()) { using (GZipStream gz = new GZipStream(z, CompressionMode.Compress, true)) gz.Write(claro, 0, claro.Length); byte[] c = z.ToArray(); using (Aes a = Aes.Create()) { a.Key = ks.Take(32).ToArray(); a.IV = iv; a.Mode = CipherMode.CBC; a.Padding = PaddingMode.PKCS7; using (ICryptoTransform t = a.CreateEncryptor()) cif = t.TransformFinalBlock(c, 0, c.Length); } }
        byte[] corpo = Encoding.ASCII.GetBytes("BITLAP01").Concat(new[] { (byte)(env.Length >> 8), (byte)env.Length }).Concat(env).Concat(iv).Concat(cif).ToArray();
        using (HMACSHA256 h = new HMACSHA256(ks.Skip(32).ToArray())) return corpo.Concat(h.ComputeHash(corpo)).ToArray();
    }
}
