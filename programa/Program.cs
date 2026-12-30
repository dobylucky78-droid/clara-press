// Clara Press — início, ajustes deste computador e registro de erros.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;

namespace MiguelAngelusPress
{
    static class Program
    {
        public static readonly string Pasta = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string PastaDados = Environment.GetEnvironmentVariable("PRESS_DADOS") is string d && d != "" ? d   // só para testes
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaraPress");
        public static readonly string Versao = typeof(Program).Assembly.GetName().Version.ToString(3);
        // pasta do site escolhido (ajustes, chave, cache, fotos, prévia). No modo de teste há um site só.
        public static string PastaSite => Repos.ModoLocal ? PastaDados
            : Path.Combine(PastaDados, "sites", Sites.Atual == "" ? "_novo" : Sites.Atual);

        [STAThread]
        static int Main(string[] args)
        {
            Directory.CreateDirectory(PastaDados);
            if (args.Length >= 1 && args[0] == "--mcp") return ConectorIA.Repassar();   // (1.1.11) 🤖 o app da IA abre assim
            if (args.Length == 3 && args[0] == "--teste")
            {
                Sites.Carregar(); Config.Carregar();
                return Teste.Rodar(args[1], args[2]).GetAwaiter().GetResult();
            }
            if (args.Length == 2 && args[0] == "--ler-nuvem")   // (23/12/2026) teste só de leitura com o Drive de verdade
            {
                Sites.Carregar(); Config.Carregar();
                return Teste.LerNuvem(args[1]).GetAwaiter().GetResult();
            }
            // (23/12/2026) muda só o Endereço no site.json da redação (o resto do arquivo fica como está). O texto vem de um
            // arquivo UTF-8; a cópia de antes fica ao lado dele. Não publica: o site muda no próximo Publicar.
            if (args.Length == 2 && args[0] == "--endereco")
            {
                Sites.Carregar(); Config.Carregar();
                return Teste.AjustarEndereco(args[1]).GetAwaiter().GetResult();
            }
            Registro.Info("Clara Press " + Versao + " abriu");
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Registro.Erro("não tratado", e.ExceptionObject as Exception);
            Application.ThreadException += (s, e) => Registro.Erro("tela", e.Exception);
            Sites.Carregar(); Config.Carregar();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // aberto com dois cliques num arquivo do site (.clarapress): a tela de ligar já vem com o convite
            string convite = null;
            var arq = args.FirstOrDefault(a => a.EndsWith(".clarapress", StringComparison.OrdinalIgnoreCase) && File.Exists(a));
            if (arq != null) try { var tx = File.ReadAllText(arq).Trim(); if (tx.StartsWith("PRESS1:")) convite = tx; } catch { }
            if (convite != null && !Repos.ModoLocal && Sites.Todos.Count > 0) Sites.ComecarNovo();
            Application.Run(new Principal(convite));
            return 0;
        }
    }

    // ajustes deste computador (a chave do GitHub fica à parte, cifrada pelo Windows: Segredo.cs)
    sealed class Config
    {
        public string Dono { get; set; } = "";           // conta ou organização no GitHub
        public string RepoRedacao { get; set; } = "";    // privado: rascunhos, equipe, texto-fonte
        public string RepoSite { get; set; } = "";       // público: o site pronto (GitHub Pages)
        public string UltimoUsuario { get; set; } = "";
        public string Nuvem { get; set; } = "github";     // onde fica a redação: github | drive
        public string DrivePasta { get; set; } = "";      // id da pasta da redação no Drive da paróquia
        public string DriveConta { get; set; } = "";      // e-mail da conta Google (só para mostrar)
        public bool NoDrive => Nuvem == "drive";

        public static Config Atual = new Config();
        static string Arquivo => Path.Combine(Program.PastaSite, "ajustes.json");
        public static bool Configurado => Repos.ModoLocal || (Atual.Dono != "" && Atual.RepoSite != "" && Segredo.TemToken
            && (Atual.NoDrive ? Atual.DrivePasta != "" && GoogleConta.Atual.Conectada : Atual.RepoRedacao != ""));
        public static void Carregar()
        {
            Atual = new Config();
            try { if (File.Exists(Arquivo)) Atual = JsonSerializer.Deserialize<Config>(File.ReadAllText(Arquivo)) ?? new Config(); }
            catch (Exception e) { Registro.Erro("ler ajustes", e); }
        }
        public static void Salvar()
        {
            try { Directory.CreateDirectory(Program.PastaSite); File.WriteAllText(Arquivo, JsonSerializer.Serialize(Atual, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception e) { Registro.Erro("salvar ajustes", e); }
        }
    }

    // os sites que este computador edita (cada um com a sua conta, repositórios, chave, equipe e cache)
    sealed class SiteItem { public string Id { get; set; } = ""; public string Nome { get; set; } = ""; }
    static class Sites
    {
        sealed class Lista { public string Atual { get; set; } = ""; public List<SiteItem> Itens { get; set; } = new List<SiteItem>(); }
        static Lista l = new Lista();
        static string anterior = "";
        static string Arquivo => Path.Combine(Program.PastaDados, "sites.json");
        public static string Atual => l.Atual;
        public static List<SiteItem> Todos => l.Itens;
        public static string NomeAtual => l.Itens.FirstOrDefault(i => i.Id == l.Atual)?.Nome ?? "";

        public static void Carregar()
        {
            try { if (File.Exists(Arquivo)) l = JsonSerializer.Deserialize<Lista>(File.ReadAllText(Arquivo)) ?? new Lista(); }
            catch (Exception e) { Registro.Erro("ler sites", e); }
            if (!File.Exists(Arquivo)) Migrar();
            if (l.Atual != "" && !l.Itens.Any(i => i.Id == l.Atual)) l.Atual = l.Itens.FirstOrDefault()?.Id ?? "";
        }
        // até a 0.1.0 havia um site só, direto na pasta de dados: vira o primeiro da lista
        static void Migrar()
        {
            var velho = Path.Combine(Program.PastaDados, "ajustes.json");
            if (Repos.ModoLocal || !File.Exists(velho)) return;
            try
            {
                var c = JsonSerializer.Deserialize<Config>(File.ReadAllText(velho)) ?? new Config();
                var id = Entradas.Slug(c.Dono + "-" + c.RepoSite); if (id == "") id = "site";
                var dest = Path.Combine(Program.PastaDados, "sites", id); Directory.CreateDirectory(dest);
                foreach (var a in new[] { "ajustes.json", "chave.bin" }) { var o = Path.Combine(Program.PastaDados, a); if (File.Exists(o)) File.Move(o, Path.Combine(dest, a), true); }
                foreach (var d in new[] { "cache", "fotos", "previa" }) { var o = Path.Combine(Program.PastaDados, d); if (Directory.Exists(o) && !Directory.Exists(Path.Combine(dest, d))) Directory.Move(o, Path.Combine(dest, d)); }
                l = new Lista { Atual = id, Itens = { new SiteItem { Id = id, Nome = c.RepoSite } } };
                Salvar(); Registro.Info("sites: o site de antes virou " + id);
            }
            catch (Exception e) { Registro.Erro("migrar para vários sites", e); }
        }
        static void Salvar()
        {
            try { File.WriteAllText(Arquivo, JsonSerializer.Serialize(l, new JsonSerializerOptions { WriteIndented = true })); }
            catch (Exception e) { Registro.Erro("salvar sites", e); }
        }
        static void Recarregar() { Config.Carregar(); Repos.Esquecer(); Equipe.Logado = null; }

        public static void Escolher(string id)
        {
            if (!l.Itens.Any(i => i.Id == id)) throw new ErroUsuario("este site não está neste computador");
            l.Atual = id; Salvar(); Recarregar();
        }
        // "+ outro site": a tela de configuração aparece; se desistir, volta ao anterior
        public static void ComecarNovo() { if (l.Atual != "") anterior = l.Atual; l.Atual = ""; Recarregar(); }
        public static void Desistir() { var v = anterior != "" && l.Itens.Any(i => i.Id == anterior) ? anterior : l.Itens.FirstOrDefault()?.Id ?? ""; l.Atual = v; Recarregar(); }
        public static bool PodeDesistir => l.Atual == "" && l.Itens.Count > 0;

        public static void Adicionar(string dono, string repoSite, string nome)
        {
            var id = Entradas.Slug(dono + "-" + repoSite); if (id == "") id = "site";
            if (l.Itens.Any(i => i.Id == id)) throw new ErroUsuario("este site já está neste computador — escolha-o na lista de sites (no alto da tela)");
            l.Itens.Add(new SiteItem { Id = id, Nome = string.IsNullOrWhiteSpace(nome) ? repoSite : nome.Trim() });
            l.Atual = id; Salvar(); Directory.CreateDirectory(Program.PastaSite);
            Config.Atual = new Config(); Repos.Esquecer(); Equipe.Logado = null;
        }
        public static void Renomear(string nome)
        {
            var i = l.Itens.FirstOrDefault(x => x.Id == l.Atual);
            if (i == null || string.IsNullOrWhiteSpace(nome) || i.Nome == nome.Trim()) return;
            i.Nome = nome.Trim(); Salvar();
        }
        // tira o site deste computador (a pasta vai para a Lixeira; nada muda no GitHub)
        public static void RemoverAtual()
        {
            var id = l.Atual; if (id == "") return;
            var pasta = Program.PastaSite;
            l.Itens.RemoveAll(i => i.Id == id); l.Atual = l.Itens.FirstOrDefault()?.Id ?? ""; Salvar();
            try { if (Directory.Exists(pasta)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(pasta, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }
            catch (Exception e) { Registro.Erro("mandar o site para a Lixeira", e); }
            Recarregar();
        }
    }

    static class Registro
    {
        static readonly object trava = new object();
        static string Arquivo => Path.Combine(Program.PastaDados, "registro.txt");
        static void Escrever(string s)
        {
            lock (trava)
            {
                try
                {
                    var fi = new FileInfo(Arquivo);
                    if (fi.Exists && fi.Length > 2_000_000) File.Move(Arquivo, Arquivo + ".antigo", true);
                    File.AppendAllText(Arquivo, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine, Encoding.UTF8);
                }
                catch { }
            }
        }
        public static void Info(string s) => Escrever(s);
        public static void Erro(string onde, Exception e) => Escrever("ERRO " + onde + ": " + e);
    }
}
