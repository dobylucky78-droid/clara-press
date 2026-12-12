// Os dois repositórios: "redação" (privado) e "site" (público, GitHub Pages).
// GitHubRepo fala com a API do GitHub (uma mudança = um commit, com o nome de quem fez);
// PastaRepo faz o mesmo numa pasta do computador (testes, sem internet).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    interface IRepo
    {
        string Nome { get; }
        Task<byte[]> Ler(string caminho);                                  // null = não existe
        Task<Dictionary<string, string>> Listar(string pasta = "");        // caminho → sha do git (blob)
        // grava várias mudanças de uma vez (valor null = apagar). Devolve false se não havia nada a mudar.
        Task<bool> Gravar(Dictionary<string, byte[]> mudancas, string mensagem, string autor);
    }

    static class Repos
    {
        public static bool ModoLocal => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PRESS_REPO_LOCAL"));
        static IRepo redacao, site;
        public static IRepo Redacao => redacao ??= (!ModoLocal && Config.Atual.NoDrive ? new DriveRepo(GoogleConta.Atual, Config.Atual.DrivePasta) : Criar(Config.Atual.RepoRedacao, "redacao"));
        public static IRepo Site => site ??= Criar(Config.Atual.RepoSite, "site");
        public static void Esquecer() { redacao = null; site = null; GoogleConta.Esquecer(); }
        static IRepo Criar(string repo, string local)
        {
            if (ModoLocal) return new PastaRepo(Path.Combine(Environment.GetEnvironmentVariable("PRESS_REPO_LOCAL"), local));
            return new GitHubRepo(Config.Atual.Dono, repo, Segredo.LerToken());
        }

        // sha do git para um conteúdo (o mesmo que o GitHub calcula): sha1("blob <tamanho>\0" + conteúdo)
        public static string ShaGit(byte[] b)
        {
            var cab = Encoding.ASCII.GetBytes("blob " + b.Length + "\0");
            using var sha = SHA1.Create();
            sha.TransformBlock(cab, 0, cab.Length, null, 0); sha.TransformFinalBlock(b, 0, b.Length);
            return Convert.ToHexString(sha.Hash).ToLowerInvariant();
        }
    }

    sealed class PastaRepo : IRepo
    {
        readonly string raiz;
        public PastaRepo(string raiz) { this.raiz = raiz; Directory.CreateDirectory(raiz); }
        public string Nome => raiz;
        string Cam(string c) => Path.Combine(raiz, c.Replace('/', Path.DirectorySeparatorChar));
        public Task<byte[]> Ler(string c) => Task.FromResult(File.Exists(Cam(c)) ? File.ReadAllBytes(Cam(c)) : null);
        public Task<Dictionary<string, string>> Listar(string pasta = "")
        {
            var r = new Dictionary<string, string>();
            foreach (var f in Directory.EnumerateFiles(raiz, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(raiz, f).Replace('\\', '/');
                if (rel.StartsWith("_historico")) continue;
                if (pasta == "" || rel.StartsWith(pasta.TrimEnd('/') + "/")) r[rel] = Repos.ShaGit(File.ReadAllBytes(f));
            }
            return Task.FromResult(r);
        }
        public async Task<bool> Gravar(Dictionary<string, byte[]> mud, string msg, string autor)
        {
            var atuais = await Listar();
            var reais = mud.Where(m => m.Value == null ? atuais.ContainsKey(m.Key) : !(atuais.TryGetValue(m.Key, out var s) && s == Repos.ShaGit(m.Value))).ToList();
            if (reais.Count == 0) return false;
            foreach (var m in reais)
            {
                if (m.Value == null) { File.Delete(Cam(m.Key)); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(Cam(m.Key)));
                File.WriteAllBytes(Cam(m.Key), m.Value);
            }
            File.AppendAllText(Path.Combine(raiz, "_historico.txt"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {autor}: {msg} ({reais.Count} arquivo(s))\n", Encoding.UTF8);
            return true;
        }
    }

    sealed class GitHubRepo : IRepo
    {
        readonly string dono, repo, ramo = "main";
        readonly HttpClient http;
        public GitHubRepo(string dono, string repo, string token)
        {
            this.dono = dono; this.repo = repo;
            http = new HttpClient { BaseAddress = new Uri("https://api.github.com/"), Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("MiguelAngelus-Press/" + Program.Versao);
            http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            http.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
            if (!string.IsNullOrEmpty(token)) http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }
        public string Nome => dono + "/" + repo;
        string R(string resto) => $"repos/{dono}/{repo}/{resto}";

        static async Task<JsonNode> Json(HttpResponseMessage r)
        {
            var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new ErroGitHub(r.StatusCode, t);
            return string.IsNullOrWhiteSpace(t) ? null : JsonNode.Parse(t);
        }
        async Task<JsonNode> Get(string url) => await Json(await http.GetAsync(url));
        async Task<JsonNode> Post(string url, object o) => await Json(await http.PostAsync(url, new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json")));

        public async Task<byte[]> Ler(string c)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, R("contents/" + Uri.EscapeDataString(c).Replace("%2F", "/") + "?ref=" + ramo));
            req.Headers.Accept.Clear(); req.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
            using var r = await http.SendAsync(req);
            if (r.StatusCode == HttpStatusCode.NotFound) return null;
            if (!r.IsSuccessStatusCode) throw new ErroGitHub(r.StatusCode, await r.Content.ReadAsStringAsync());
            return await r.Content.ReadAsByteArrayAsync();
        }

        async Task<string> Cabeca()
        {
            using var r = await http.GetAsync(R("git/ref/heads/" + ramo));
            if (r.StatusCode == HttpStatusCode.NotFound || r.StatusCode == HttpStatusCode.Conflict) return null;   // repositório vazio
            return (await Json(r))["object"]["sha"].GetValue<string>();
        }

        public async Task<Dictionary<string, string>> Listar(string pasta = "")
        {
            var r = new Dictionary<string, string>();
            var cab = await Cabeca(); if (cab == null) return r;
            var arv = await Get(R("git/trees/" + cab + "?recursive=1"));
            foreach (var n in arv["tree"].AsArray())
            {
                if (n["type"].GetValue<string>() != "blob") continue;
                var p = n["path"].GetValue<string>();
                if (pasta == "" || p.StartsWith(pasta.TrimEnd('/') + "/")) r[p] = n["sha"].GetValue<string>();
            }
            return r;
        }

        public async Task<bool> Gravar(Dictionary<string, byte[]> mud, string msg, string autor)
        {
            for (int tentativa = 1; ; tentativa++)
            {
                try { return await GravarUmaVez(mud, msg, autor); }
                catch (ErroGitHub e) when (tentativa < 4 && (e.Codigo == HttpStatusCode.UnprocessableEntity || e.Codigo == HttpStatusCode.Conflict))
                { await Task.Delay(800 * tentativa); }   // alguém publicou ao mesmo tempo: refaz sobre a versão nova
            }
        }

        async Task<bool> GravarUmaVez(Dictionary<string, byte[]> mud, string msg, string autor)
        {
            var cab = await Cabeca();
            if (cab == null)
            {
                // repositório vazio: a API de árvores não funciona; cria o primeiro arquivo pela API de conteúdo
                await Json(await http.PutAsync(R("contents/LEIA-ME.md"), new StringContent(JsonSerializer.Serialize(new
                {
                    message = "Início pelo Clara Press",
                    content = Convert.ToBase64String(Encoding.UTF8.GetBytes("Repositório mantido pelo Clara Press.\n"))
                }), Encoding.UTF8, "application/json")));
                cab = await Cabeca();
            }
            var atuais = await Listar();
            var itens = new List<object>();
            foreach (var m in mud)
            {
                if (m.Value == null)
                {
                    if (atuais.ContainsKey(m.Key)) itens.Add(new { path = m.Key, mode = "100644", type = "blob", sha = (string)null });
                    continue;
                }
                var sha = Repos.ShaGit(m.Value);
                if (atuais.TryGetValue(m.Key, out var s) && s == sha) continue;          // igual: não manda de novo
                var blob = await Post(R("git/blobs"), new { content = Convert.ToBase64String(m.Value), encoding = "base64" });
                itens.Add(new { path = m.Key, mode = "100644", type = "blob", sha = blob["sha"].GetValue<string>() });
            }
            if (itens.Count == 0) return false;
            var commit = await Get(R("git/commits/" + cab));
            var arvore = await Post(R("git/trees"), new { base_tree = commit["tree"]["sha"].GetValue<string>(), tree = itens });
            var novo = await Post(R("git/commits"), new
            {
                message = msg,
                tree = arvore["sha"].GetValue<string>(),
                parents = new[] { cab },
                author = new { name = autor, email = "press@miguelangelus.invalid", date = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ") }
            });
            var req = new HttpRequestMessage(HttpMethod.Patch, R("git/refs/heads/" + ramo))
            { Content = new StringContent(JsonSerializer.Serialize(new { sha = novo["sha"].GetValue<string>(), force = false }), Encoding.UTF8, "application/json") };
            await Json(await http.SendAsync(req));
            return true;
        }

        // para a tela de configuração: o token enxerga o repositório e pode gravar?
        public async Task<string> Testar()
        {
            using var r = await http.GetAsync($"repos/{dono}/{repo}");
            if (r.StatusCode == HttpStatusCode.NotFound) return $"não achei o repositório {dono}/{repo} (ou a chave não tem acesso a ele)";
            if (r.StatusCode == HttpStatusCode.Unauthorized) return "a chave do GitHub não foi aceita (vencida ou copiada errado)";
            if (!r.IsSuccessStatusCode) return "o GitHub respondeu " + (int)r.StatusCode;
            var j = JsonNode.Parse(await r.Content.ReadAsStringAsync());
            var push = j["permissions"]?["push"]?.GetValue<bool>() ?? false;
            return push ? "" : $"a chave só consegue ler {dono}/{repo} — precisa da permissão \"Contents: Read and write\"";
        }
        public async Task<bool> Privado()
        {
            var j = await Get($"repos/{dono}/{repo}");
            return j["private"]?.GetValue<bool>() ?? false;
        }
    }

    sealed class ErroGitHub : Exception
    {
        public HttpStatusCode Codigo { get; }
        public ErroGitHub(HttpStatusCode c, string corpo) : base($"GitHub {(int)c}: {(corpo?.Length > 300 ? corpo.Substring(0, 300) : corpo)}") { Codigo = c; }
    }
}
