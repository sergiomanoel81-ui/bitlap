// Lançador: extrai o script e a tela de testes para uma pasta temporária, executa e apaga.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Principal;

[assembly: AssemblyTitle("Teste de notebook usado")]
[assembly: AssemblyProduct("Teste de notebook")]
[assembly: AssemblyVersion("1.1.0.0")]

static class Programa {
    static int Main(string[] args) {
        Console.Title = "Teste de notebook";
        bool semAdmin = args.Contains("--sem-admin");
        string extras = string.Join(" ", args.Where(a => a != "--sem-admin").ToArray());
        string exe = Assembly.GetExecutingAssembly().Location;

        if (!semAdmin && !Admin()) {
            Console.WriteLine("Pedindo permissão de administrador...");
            try {
                Process.Start(new ProcessStartInfo(exe, extras) { UseShellExecute = true, Verb = "runas" });
                return 0;
            } catch (Win32Exception) { Console.WriteLine("Permissão negada. Continuando com testes limitados."); }
        }

        string tmp = Path.Combine(Path.GetTempPath(), "teste-notebook-" + Guid.NewGuid().ToString("N"));
        int codigo = 1;
        try {
            Directory.CreateDirectory(tmp);
            Extrair("coleta.ps1", tmp);
            Extrair("teste.html", tmp);
            string saida = Path.GetDirectoryName(exe).TrimEnd('\\');
            string ps = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            string a = "-NoProfile -ExecutionPolicy Bypass -File \"" + Path.Combine(tmp, "coleta.ps1") + "\" -PastaSaida \"" + saida + "\" " + extras;
            using (Process p = Process.Start(new ProcessStartInfo(ps, a) { UseShellExecute = false })) { p.WaitForExit(); codigo = p.ExitCode; }
        } catch (Exception e) { Console.WriteLine("Erro: " + e.Message); }
        finally { try { Directory.Delete(tmp, true); } catch { } }

        if (!Console.IsInputRedirected) { Console.WriteLine("\nAperte qualquer tecla para fechar esta janela."); Console.ReadKey(true); }
        return codigo;
    }
    static bool Admin() { return new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); }
    static void Extrair(string nome, string pasta) {
        using (Stream r = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
        using (FileStream f = File.Create(Path.Combine(pasta, nome))) r.CopyTo(f);
    }
}