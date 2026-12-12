// A redação no Google Drive da paróquia (como a nuvem do MiguelAngelus).
// - Login: navegador do sistema + retorno em 127.0.0.1 (OAuth para apps de computador, com PKCE).
// - Escopo drive.file: o Clara Press só enxerga os arquivos que ele mesmo criou.
// - O acesso fica cifrado com o usuário do Windows (DPAPI), em google.bin, na pasta do site.
//   O convite leva esse acesso (cifrado pelo código), então quem recebe não precisa da senha da conta Google.
// - A redação é uma pasta do Drive; cada arquivo guarda o caminho no nome ("rascunhos/1957-x.json")
//   e o sha do git em appProperties, para só mandar o que mudou.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class ErroGoogle : Exception { public ErroGoogle(string m) : base(m) { } }

    // a conta Google do site escolhido
    sealed class GoogleConta
    {
        const string Escopo = "https://www.googleapis.com/auth/drive.file";
        static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        static GoogleConta atual; static string atualPasta;
        public static GoogleConta Atual { get { if (atual == null || atualPasta != Program.PastaSite) { atual = new GoogleConta(); atualPasta = Program.PastaSite; } return atual; } }
        public static void Esquecer() { atual = null; }

        static string Arquivo => Path.Combine(Program.PastaSite, "google.bin");
        public string Cliente { get; private set; } = "";
        public string Segredo { get; private set; } = "";
        public string Refresh { get; private set; } = "";
        string acesso; DateTime expira;

        GoogleConta()
        {
            try
            {
                if (!File.Exists(Arquivo)) return;
                var d = JsonSerializer.Deserialize<Dictionary<string, string>>(ProtectedData.Unprotect(File.ReadAllBytes(Arquivo), Encoding.UTF8.GetBytes("ClaraPress-Google"), DataProtectionScope.CurrentUser));
                Cliente = d.GetValueOrDefault("cliente", ""); Segredo = d.GetValueOrDefault("segredo", ""); Refresh = d.GetValueOrDefault("refresh", "");
            }
            catch (Exception e) { Registro.Erro("abrir o acesso ao Google", e); }
        }
        void Guardar()
        {
            var b = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, string> { ["cliente"] = Cliente, ["segredo"] = Segredo, ["refresh"] = Refresh });
            Directory.CreateDirectory(Program.PastaSite);
            File.WriteAllBytes(Arquivo, ProtectedData.Protect(b, Encoding.UTF8.GetBytes("ClaraPress-Google"), DataProtectionScope.CurrentUser));
        }
        public bool TemCliente => Cliente != "";
        public bool Conectada => Cliente != "" && Refresh != "";

        // JSON baixado do Google Cloud ("App para computador")
        public void DefinirCliente(string textoJson)
        {
            JsonNode raiz; try { raiz = JsonNode.Parse(textoJson); } catch { throw new ErroUsuario("este arquivo não é um JSON do Google Cloud"); }
            var inst = raiz?["installed"] ?? raiz?["web"] ?? raiz;
            var id = inst?["client_id"]?.GetValue<string>() ?? "";
            if (!id.EndsWith(".apps.googleusercontent.com")) throw new ErroUsuario("este arquivo não é um ID do cliente OAuth do Google (\"App para computador\")");
            if (id != Cliente) { Refresh = ""; acesso = null; }
            Cliente = id; Segredo = inst?["client_secret"]?.GetValue<string>() ?? ""; Guardar();
        }
        // o acesso que veio no convite
        public void DefinirTudo(string cliente, string segredo, string refresh) { Cliente = cliente ?? ""; Segredo = segredo ?? ""; Refresh = refresh ?? ""; acesso = null; Guardar(); }
        public void Apagar() { try { File.Delete(Arquivo); } catch { } atual = null; }

        static string B64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public async Task Conectar()
        {
            if (!TemCliente) throw new ErroUsuario("carregue primeiro o arquivo do ID do cliente (JSON do Google Cloud)");
            var ouvinte = new TcpListener(IPAddress.Loopback, 0); ouvinte.Start();
            try
            {
                var retorno = $"http://127.0.0.1:{((IPEndPoint)ouvinte.LocalEndpoint).Port}/";
                var verificador = B64Url(RandomNumberGenerator.GetBytes(32));
                var desafio = B64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
                var estado = Guid.NewGuid().ToString("N");
                var url = "https://accounts.google.com/o/oauth2/v2/auth?response_type=code&access_type=offline&prompt=consent" +
                          "&client_id=" + Uri.EscapeDataString(Cliente) + "&redirect_uri=" + Uri.EscapeDataString(retorno) +
                          "&scope=" + Uri.EscapeDataString(Escopo) + "&code_challenge=" + desafio + "&code_challenge_method=S256&state=" + estado;
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

                var aceitar = ouvinte.AcceptTcpClientAsync();
                if (await Task.WhenAny(aceitar, Task.Delay(TimeSpan.FromMinutes(5))) != aceitar) throw new ErroUsuario("o login no navegador não foi concluído (passaram 5 minutos)");
                string codigo, erro;
                using (var cli = aceitar.Result)
                using (var fluxo = cli.GetStream())
                {
                    var buf = new byte[8192]; var n = await fluxo.ReadAsync(buf, 0, buf.Length);
                    var linha = Encoding.ASCII.GetString(buf, 0, n).Split('\n')[0];
                    var consulta = linha.Split(' ').ElementAtOrDefault(1) ?? "";
                    var q = consulta.Contains('?') ? consulta[(consulta.IndexOf('?') + 1)..].Split('&').Select(p => p.Split('='))
                        .GroupBy(p => p[0]).ToDictionary(g => g.Key, g => g.First().Length > 1 ? Uri.UnescapeDataString(g.First()[1]) : "") : new Dictionary<string, string>();
                    q.TryGetValue("code", out codigo); q.TryGetValue("error", out erro);
                    if (!q.TryGetValue("state", out var est) || est != estado) { codigo = null; erro ??= "resposta inválida"; }
                    var html = codigo != null
                        ? "<h2 style='font-family:Segoe UI'>&#10004; Clara Press ligado ao Google Drive.</h2><p style='font-family:Segoe UI'>Pode fechar esta aba e voltar ao programa.</p>"
                        : "<h2 style='font-family:Segoe UI'>N&atilde;o foi poss&iacute;vel ligar.</h2><p style='font-family:Segoe UI'>" + WebUtility.HtmlEncode(erro ?? "") + "</p>";
                    var corpo = Encoding.UTF8.GetBytes(html);
                    var cab = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {corpo.Length}\r\nConnection: close\r\n\r\n");
                    await fluxo.WriteAsync(cab); await fluxo.WriteAsync(corpo);
                }
                if (codigo == null) throw new ErroUsuario("o Google recusou: " + erro);
                var tok = await Token(new Dictionary<string, string>
                {
                    ["code"] = codigo, ["client_id"] = Cliente, ["client_secret"] = Segredo,
                    ["redirect_uri"] = retorno, ["grant_type"] = "authorization_code", ["code_verifier"] = verificador,
                });
                Refresh = tok["refresh_token"]?.GetValue<string>() ?? "";
                if (Refresh == "") throw new ErroUsuario("o Google não devolveu o acesso permanente (tente de novo)");
                Guardar();
            }
            finally { ouvinte.Stop(); }
        }

        async Task<JsonNode> Token(Dictionary<string, string> campos)
        {
            var r = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(campos));
            var texto = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode)
            {
                if (texto.Contains("invalid_grant")) throw new ErroGoogle("o acesso ao Google Drive deste site foi cancelado ou venceu — o administrador precisa ligar de novo (Equipe › Nuvem) e mandar convites novos");
                throw new ErroGoogle("Google: " + texto);
            }
            var d = JsonNode.Parse(texto);
            acesso = d["access_token"]?.GetValue<string>();
            expira = DateTime.UtcNow.AddSeconds((d["expires_in"]?.GetValue<int>() ?? 3600) - 60);
            return d;
        }

        public async Task<string> Acesso()
        {
            if (!Conectada) throw new ErroUsuario("este site ainda não está ligado ao Google Drive");
            if (acesso == null || DateTime.UtcNow >= expira)
                await Token(new Dictionary<string, string> { ["client_id"] = Cliente, ["client_secret"] = Segredo, ["refresh_token"] = Refresh, ["grant_type"] = "refresh_token" });
            return acesso;
        }

        public async Task<HttpResponseMessage> Enviar(Func<HttpRequestMessage> criar, bool aceitar404 = false)
        {
            for (int t = 0; ; t++)
            {
                var req = criar();
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await Acesso());
                var r = await http.SendAsync(req);
                if (r.IsSuccessStatusCode || (aceitar404 && r.StatusCode == HttpStatusCode.NotFound)) return r;
                if (r.StatusCode == HttpStatusCode.Forbidden)
                {
                    var corpo = await r.Content.ReadAsStringAsync();
                    if (corpo.Contains("SERVICE_DISABLED") || corpo.Contains("accessNotConfigured"))
                        throw new ErroGoogle("a Google Drive API não está ativada no projeto do Google Cloud deste JSON — no console do Google Cloud: APIs e serviços › Biblioteca › Google Drive API › Ativar; espere 2 minutos e tente de novo");
                    if (corpo.Contains("storageQuotaExceeded")) throw new ErroGoogle("o Google Drive desta conta está cheio");
                    if (t >= 2) throw new ErroGoogle("o Google Drive recusou (403): " + corpo);
                    await Task.Delay(700 * (t + 1)); continue;
                }
                if (((int)r.StatusCode == 429 || (int)r.StatusCode >= 500 || r.StatusCode == HttpStatusCode.Unauthorized || r.StatusCode == HttpStatusCode.Forbidden) && t < 4)
                {
                    if (r.StatusCode == HttpStatusCode.Unauthorized) acesso = null;
                    await Task.Delay(700 * (t + 1)); continue;
                }
                throw new ErroGoogle($"Google Drive ({(int)r.StatusCode}): " + await r.Content.ReadAsStringAsync());
            }
        }
        public async Task<JsonNode> Json(Func<HttpRequestMessage> criar) => JsonNode.Parse(await (await Enviar(criar)).Content.ReadAsStringAsync());

        public async Task<string> Email()
        {
            var d = await Json(() => new HttpRequestMessage(HttpMethod.Get, DriveRepo.Api + "about?fields=user(emailAddress)"));
            return d?["user"]?["emailAddress"]?.GetValue<string>() ?? "";
        }
        public async Task<string> CriarPasta(string nome)
        {
            var corpo = JsonSerializer.Serialize(new { name = nome, mimeType = "application/vnd.google-apps.folder" });
            var d = await Json(() => new HttpRequestMessage(HttpMethod.Post, DriveRepo.Api + "files?fields=id") { Content = new StringContent(corpo, Encoding.UTF8, "application/json") });
            return d["id"].GetValue<string>();
        }
    }

    sealed class DriveRepo : IRepo
    {
        public const string Api = "https://www.googleapis.com/drive/v3/";
        const string ApiUpload = "https://www.googleapis.com/upload/drive/v3/";
        readonly GoogleConta conta; readonly string pasta;
        Dictionary<string, (string id, string sha)> indice;   // caminho → (id, sha)

        public DriveRepo(GoogleConta conta, string pasta) { this.conta = conta; this.pasta = pasta; }
        public string Nome => "Google Drive";

        async Task Indexar()
        {
            var r = new Dictionary<string, (string, string)>(); string pagina = null;
            do
            {
                var q = Uri.EscapeDataString($"'{pasta}' in parents and trashed=false");
                var url = Api + $"files?q={q}&pageSize=1000&fields=nextPageToken,files(id,name,appProperties)" + (pagina == null ? "" : "&pageToken=" + Uri.EscapeDataString(pagina));
                var d = await conta.Json(() => new HttpRequestMessage(HttpMethod.Get, url));
                foreach (var f in d["files"].AsArray())
                {
                    var nome = f["name"].GetValue<string>();
                    var sha = f["appProperties"]?["sha"]?.GetValue<string>() ?? "";
                    r[nome] = (f["id"].GetValue<string>(), sha);   // se houver repetido, fica um (o Clara Press nunca cria dois)
                }
                pagina = d["nextPageToken"]?.GetValue<string>();
            } while (pagina != null);
            indice = r;
        }

        public async Task<byte[]> Ler(string caminho)
        {
            if (indice == null || !indice.ContainsKey(caminho)) await Indexar();
            if (!indice.TryGetValue(caminho, out var a)) return null;
            var r = await conta.Enviar(() => new HttpRequestMessage(HttpMethod.Get, Api + $"files/{a.id}?alt=media"), aceitar404: true);
            if (r.StatusCode == HttpStatusCode.NotFound) { indice = null; return null; }
            return await r.Content.ReadAsByteArrayAsync();
        }

        public async Task<Dictionary<string, string>> Listar(string pastaRel = "")
        {
            await Indexar();
            var pre = pastaRel == "" ? "" : pastaRel.TrimEnd('/') + "/";
            return indice.Where(k => k.Key.StartsWith(pre)).ToDictionary(k => k.Key, k => k.Value.sha);
        }

        public async Task<bool> Gravar(Dictionary<string, byte[]> mudancas, string mensagem, string autor)
        {
            await Indexar(); bool mudou = false;
            foreach (var (caminho, b) in mudancas)
            {
                indice.TryGetValue(caminho, out var a);
                if (b == null)
                {
                    if (a.id == null) continue;
                    await conta.Enviar(() => new HttpRequestMessage(HttpMethod.Delete, Api + $"files/{a.id}"), aceitar404: true);
                    indice.Remove(caminho); mudou = true; continue;
                }
                var sha = Repos.ShaGit(b);
                if (a.id != null && a.sha == sha) continue;
                var meta = a.id == null
                    ? JsonSerializer.Serialize(new { name = caminho, parents = new[] { pasta }, appProperties = new { sha, autor = Curto(autor, 40) }, description = Curto(mensagem, 300) })
                    : JsonSerializer.Serialize(new { appProperties = new { sha, autor = Curto(autor, 40) }, description = Curto(mensagem, 300) });
                HttpRequestMessage Pedido()
                {
                    var multi = new MultipartContent("related");
                    multi.Add(new StringContent(meta, Encoding.UTF8, "application/json"));
                    var arq = new ByteArrayContent(b); arq.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream"); multi.Add(arq);
                    return a.id == null
                        ? new HttpRequestMessage(HttpMethod.Post, ApiUpload + "files?uploadType=multipart&fields=id") { Content = multi }
                        : new HttpRequestMessage(HttpMethod.Patch, ApiUpload + $"files/{a.id}?uploadType=multipart&fields=id") { Content = multi };
                }
                var d = await conta.Json(Pedido);
                indice[caminho] = (d["id"].GetValue<string>(), sha); mudou = true;
            }
            return mudou;
        }
        static string Curto(string s, int max) { s ??= ""; return s.Length > max ? s[..max] : s; }   // appProperties: até 124 bytes por par
    }

    // mudar a redação de um site do GitHub (privado) para o Drive da paróquia
    static class Nuvem
    {
        public const string Marcador = "nuvem.json";   // fica no GitHub: avisa os computadores antigos que a redação mudou

        public static async Task<string> MudarParaDrive(Action<string> andamento)
        {
            if (Equipe.Logado?.Admin != true) throw new ErroUsuario("só o administrador muda a redação de lugar");
            if (Config.Atual.NoDrive) throw new ErroUsuario("a redação deste site já está no Google Drive");
            var conta = GoogleConta.Atual;
            if (!conta.Conectada) throw new ErroUsuario("primeiro entre com a conta Google da paróquia");
            var email = await conta.Email();
            var nome = Sites.NomeAtual == "" ? Config.Atual.RepoSite : Sites.NomeAtual;
            andamento?.Invoke("criando a pasta no Drive…");
            var pasta = await conta.CriarPasta("Clara Press — redação — " + nome);
            var origem = Repos.Redacao; var destino = new DriveRepo(conta, pasta);
            var lista = (await origem.Listar()).Keys.Where(k => k != Nuvem.Marcador).ToList();
            int feitos = 0;
            foreach (var lote in lista.Chunk(15))
            {
                var mud = new Dictionary<string, byte[]>();
                foreach (var c in lote) { var b = await origem.Ler(c); if (b != null) mud[c] = b; }
                await destino.Gravar(mud, "Cópia da redação do GitHub", Equipe.Logado.Nome);
                feitos += lote.Length; andamento?.Invoke($"copiando a redação para o Drive… {feitos} de {lista.Count}");
            }
            var noDrive = await destino.Listar();
            var faltam = lista.Where(c => !noDrive.ContainsKey(c)).ToList();
            if (faltam.Count > 0) throw new ErroUsuario($"a cópia não terminou ({faltam.Count} arquivos faltando, ex.: {faltam[0]}) — nada mudou; tente de novo");
            await origem.Gravar(new Dictionary<string, byte[]> { [Marcador] = JsonSerializer.SerializeToUtf8Bytes(new { nuvem = "drive", desde = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), conta = email }) },
                "A redação mudou para o Google Drive da paróquia", Equipe.Logado.Nome);
            Config.Atual.Nuvem = "drive"; Config.Atual.DrivePasta = pasta; Config.Atual.DriveConta = email; Config.Salvar();
            Repos.Esquecer();
            Registro.Info($"redação mudou para o Drive ({email}, {lista.Count} arquivos)");
            andamento?.Invoke($"pronto: a redação está no Drive ({lista.Count} arquivos)");
            return email;
        }
    }
}