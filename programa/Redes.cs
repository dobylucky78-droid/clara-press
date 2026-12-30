// (23/12/2026) Área "Nas redes" do site: as postagens públicas do YouTube, Facebook e Instagram, que o Clara Mídias
// grava na nuvem da paróquia ("MiguelAngelus/Midias/redes-publicas.json"). Varredura com o programa aberto:
//  - lê a lista (só baixa se mudou), guarda uma cópia pequena de cada capa (a da Meta expira em poucos dias) e grava
//    tudo na redação (redes.json + redes/<arquivo>.jpg), para qualquer computador da equipe publicar igual;
//  - se o site usa a área ou o bloco "Nas redes" e está ligado "publicar sozinho", atualiza o site (só quem é revisor).
// Acesso ao Drive: o da Secretaria ou do MiguelAngelus deste computador (google.dat), senão a conta Google do próprio
// Press. Teste: PRESS_REDES_TESTE = caminho de um redes-publicas.json local (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class PostRede
    {
        public string Rede { get; set; } = "";
        public string Id { get; set; } = "";
        public string Tipo { get; set; } = "";
        public string Data { get; set; } = "";       // aaaa-mm-ddTHH:mm
        public string Titulo { get; set; } = "";
        public string Link { get; set; } = "";
        public string Capa { get; set; } = "";       // nome do arquivo em redes/ (cópia guardada) ou "" (sem capa)
        public bool Destaque { get; set; }           // (23/12, noite) entre as de mais engajamento da rede (o Mídias marca; sem números)
        public List<OutraRede> Tambem { get; set; } = new List<OutraRede>();   // (24/12) a mesma postagem em outra rede (fica só este cartão)
    }
    sealed class OutraRede
    {
        public string Rede { get; set; } = "";
        public string Link { get; set; } = "";
    }

    static class Redes
    {
        public const int PorRede = 10;
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        internal static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(40) };
        internal const string Api = "https://www.googleapis.com/drive/v3/";
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_REDES_TESTE") : null;

        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string modVisto = "";
        static bool rodando;

        // ---------------------------------------------------------------- o que está na redação
        public static async Task<List<PostRede>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("redes.json"); return b == null ? new List<PostRede>() : JsonSerializer.Deserialize<List<PostRede>>(b, js) ?? new List<PostRede>(); }
            catch { return new List<PostRede>(); }
        }
        public static Task<byte[]> Capa(string arquivo) => Repos.Redacao.Ler("redes/" + arquivo);

        // ---------------------------------------------------------------- acesso ao Drive (só leitura)
        static (string fonte, string cliente, string segredo, string refresh)? DosOutros()
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var (pasta, nome) in new[] { ("SecretariaMiguelAngelus", "Secretaria"), ("MiguelAngelus", "MiguelAngelus") })
            {
                var arq = Path.Combine(local, pasta, "google.dat");
                if (!File.Exists(arq)) continue;
                try
                {
                    var d = JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(arq), null, DataProtectionScope.CurrentUser)));
                    if (d != null && d.TryGetValue("refresh", out var r) && !string.IsNullOrEmpty(r) && d.TryGetValue("cliente", out var c) && !string.IsNullOrEmpty(c))
                        return (nome, c, d.GetValueOrDefault("segredo") ?? "", r);
                }
                catch { }
            }
            return null;
        }
        internal static async Task<string> Token()
        {
            var cr = DosOutros();
            if (cr == null)
            {
                if (Config.Atual.NoDrive) return await GoogleConta.Atual.Acesso();   // a conta Google do próprio Press
                throw new ErroUsuario("este computador não tem acesso à nuvem da paróquia (abra a Secretaria ou o MiguelAngelus conectados, ou ligue a redação do Press ao Drive)");
            }
            var r = await http.PostAsync("https://oauth2.googleapis.com/token", new FormUrlEncodedContent(new Dictionary<string, string>
            { ["client_id"] = cr.Value.cliente, ["client_secret"] = cr.Value.segredo, ["refresh_token"] = cr.Value.refresh, ["grant_type"] = "refresh_token" }));
            var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new ErroUsuario($"o acesso da {cr.Value.fonte} ao Google Drive expirou: conecte de novo nela");
            return (string)JsonNode.Parse(t)["access_token"];
        }
        internal static async Task<JsonNode> Get(string url, string tok)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
            using var r = await http.SendAsync(req); var t = await r.Content.ReadAsStringAsync();
            if (!r.IsSuccessStatusCode) throw new ErroUsuario($"Google Drive ({(int)r.StatusCode})");
            return JsonNode.Parse(t);
        }
        internal static string Q(string q) => Uri.EscapeDataString(q);
        internal const string TipoPasta = "application/vnd.google-apps.folder";

        // devolve (conteúdo, data de modificação); conteúdo null = não mudou desde "jaVi"; null = não existe ainda
        static Task<(byte[] b, string mod)?> LerDaNuvem(string jaVi, string vitrine) =>
            vitrine != null ? LerVitrine(vitrine, jaVi) : LerArquivo("Midias", "redes-publicas.json", jaVi, Teste);

        // (30/12/2026, fase 3) 📱 a vitrine de uma conta do Clara Mídias: o arquivo das redes fica no Drive DAQUELA conta, aberto
        // para leitura com o link (só o que qualquer pessoa já vê nas redes). O Press lê pelo código, sem entrar com conta Google,
        // de qualquer computador. "Mudou" = o conteúdo mudou (sha256). Teste: PRESS_VITRINE_PASTA = pasta com <código>.json
        // (só junto com PRESS_REPO_LOCAL).
        internal static async Task<(byte[] b, string mod)?> LerVitrine(string codigo, string jaVi)
        {
            codigo = TiposSite.CodigoVitrine(codigo);
            if (codigo == "") throw new ErroUsuario("o código da vitrine do Clara Mídias não está certo (copie de novo no Clara Mídias: 🔌 Conexões › 📱 Nas redes do site)");
            byte[] b;
            var pasta = Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_VITRINE_PASTA") : null;
            if (!string.IsNullOrEmpty(pasta))
            {
                var arq = Path.Combine(pasta, codigo + ".json");
                if (!File.Exists(arq)) return null;
                b = File.ReadAllBytes(arq);
            }
            else
            {
                using var r = await http.GetAsync("https://drive.usercontent.google.com/download?export=download&confirm=t&id=" + codigo);
                if (r.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
                if (!r.IsSuccessStatusCode) throw new ErroUsuario($"não deu para ler a vitrine do Clara Mídias ({(int)r.StatusCode}): confira o código em ⚙ Dados do site");
                b = await r.Content.ReadAsByteArrayAsync();
            }
            var ini = Encoding.UTF8.GetString(b, 0, Math.Min(b.Length, 64)).TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
            if (!ini.StartsWith("{")) throw new ErroUsuario("a vitrine do Clara Mídias não abriu (o arquivo não está aberto para leitura): no Clara Mídias daquela conta, clique em ⬆ Mandar agora");
            var mod = Convert.ToHexString(SHA256.HashData(b));
            return mod == jaVi ? (null, mod) : (b, mod);
        }

        // um arquivo de MiguelAngelus/<sub>/<nome> (só leitura); "teste" = caminho de um arquivo local no lugar da nuvem
        static readonly Dictionary<string, string> pastasVistas = new Dictionary<string, string>();
        internal static async Task<(byte[] b, string mod)?> LerArquivo(string sub, string nome, string jaVi, string teste)
        {
            if (teste != null)
            {
                if (!File.Exists(teste)) return null;
                var m = File.GetLastWriteTimeUtc(teste).ToString("o");
                return m == jaVi ? (null, m) : (File.ReadAllBytes(teste), m);
            }
            var tok = await Token();
            async Task<string> Achar(string q, string campos = "id") { var l = (await Get(Api + "files?fields=files(" + campos + ")&q=" + Q(q), tok))["files"]?.AsArray(); return l != null && l.Count > 0 ? l[0].ToJsonString() : null; }
            if (!pastasVistas.TryGetValue(sub, out var pid))
            {
                var raiz = await Achar($"name='MiguelAngelus' and mimeType='{TipoPasta}' and trashed=false and 'root' in parents");
                if (raiz == null) return null;
                pid = (string)JsonNode.Parse(raiz)["id"];
                foreach (var parte in sub.Split('/'))   // (23/12/2026) aceita subpasta: "Studio/Tirinhas"
                {
                    var pm = await Achar($"name='{parte}' and mimeType='{TipoPasta}' and trashed=false and '{pid}' in parents");
                    if (pm == null) return null;
                    pid = (string)JsonNode.Parse(pm)["id"];
                }
                pastasVistas[sub] = pid;
            }
            var arq = await Achar($"name='{nome}' and trashed=false and '{pid}' in parents", "id,modifiedTime");
            if (arq == null) return null;
            var a = JsonNode.Parse(arq); var mod = (string)a["modifiedTime"] ?? "";
            if (mod != "" && mod == jaVi) return (null, mod);
            using var req = new HttpRequestMessage(HttpMethod.Get, Api + "files/" + (string)a["id"] + "?alt=media"); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
            using var r = await http.SendAsync(req);
            if (!r.IsSuccessStatusCode) throw new ErroUsuario($"Google Drive ({(int)r.StatusCode}) ao baixar {nome}");
            return (await r.Content.ReadAsByteArrayAsync(), mod);
        }
        internal static void EsquecerPastas() => pastasVistas.Clear();
        // ---------------------------------------------------------------- capas: cópia pequena (lado maior 960: a mais nova vira a manchete do portal)
        static readonly Regex ImgOk = new Regex(@"^https://([a-z0-9-]+\.)*(ytimg\.com|fbcdn\.net|cdninstagram\.com|facebook\.com|instagram\.com|tiktokcdn\.com|tiktokcdn-us\.com|tiktokcdn-eu\.com)/", RegexOptions.IgnoreCase);
        static string NomeCapa(PostRede p) => p.Rede + "-" + Regex.Replace(p.Id, "[^A-Za-z0-9_-]", "_") + ".jpg";
        internal static async Task<byte[]> BaixarCapa(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            byte[] b;
            if (Repos.ModoLocal && File.Exists(url)) b = File.ReadAllBytes(url);   // teste: caminho local (só com PRESS_REPO_LOCAL)
            else
            {
                if (!ImgOk.IsMatch(url)) return null;   // só imagens das próprias redes
                using var r = await http.GetAsync(url);
                if (!r.IsSuccessStatusCode || r.Content.Headers.ContentLength > 8_000_000) return null;
                b = await r.Content.ReadAsByteArrayAsync();
            }
            try
            {
                var tmp = Path.Combine(Path.GetTempPath(), "clarapress-capa-" + Guid.NewGuid().ToString("N") + ".jpg");
                using (var ms = new MemoryStream(b)) using (var img = Image.FromStream(ms)) Fotos.Reduzir(img, 960, tmp, 78);
                var saida = File.ReadAllBytes(tmp); try { File.Delete(tmp); } catch { }
                return saida;
            }
            catch { return null; }
        }

        // ---------------------------------------------------------------- a varredura
        // devolve true se a lista da redação mudou
        // (24/12/2026) a mesma postagem no Instagram e no Facebook (ou o mesmo vídeo no YouTube e no Facebook) aparece uma vez só:
        //  - até 10 por rede, as de mais engajamento (se o Mídias marcar) e o resto com as mais novas;
        //  - o Instagram ganha do Facebook; o YouTube também (vídeos). O cartão que fica ganha "também no Facebook" e,
        //    se a cópia era destaque, vira destaque;
        //  - só conta como repetida enquanto a do Instagram/YouTube está entre as 10 dela; quando sai, a do Facebook volta a
        //    disputar as vagas normalmente. As 10 do Facebook são escolhidas DEPOIS de tirar as repetidas (só exclusivas).
        //  - "mesma" = texto praticamente igual (sem acentos, emojis, #hashtags, @menções e links; um pode ser o começo do
        //    outro, porque o Mídias corta em 140) e até 2 h de diferença (24 h com o YouTube); sem texto nos dois: até 10 min
        //    (só Instagram × Facebook).
        internal static List<PostRede> Escolher(List<PostRede> todos)
        {
            List<PostRede> Top(string rede, IEnumerable<PostRede> l) =>
                l.Where(p => p.Rede == rede).OrderByDescending(p => p.Destaque).ThenByDescending(p => p.Data).Take(PorRede).ToList();
            todos = SemRepetidasNaRede(todos);
            var ig = Top("instagram", todos); var yt = Top("youtube", todos);
            var usados = new HashSet<PostRede>(); var livres = new List<PostRede>(); var usadosTt = new HashSet<PostRede>();
            foreach (var f in todos.Where(p => p.Rede == "facebook").OrderByDescending(p => p.Data))
            {
                var par = Par(f, ig, 120, true, usados) ?? Par(f, yt, 24 * 60, false, usados);
                if (par == null) { livres.Add(f); continue; }
                usados.Add(par);
                par.Tambem.Add(new OutraRede { Rede = "facebook", Link = f.Link });
                if (f.Destaque) par.Destaque = true;
            }
            // (25/12/2026) TikTok: o mesmo vídeo que está no Instagram (Reels) ou no YouTube (Shorts) aparece uma vez só —
            // o cartão de lá ganha "também no TikTok"; até 24 h de diferença e texto parecido
            var ttLivres = new List<PostRede>();
            foreach (var t in todos.Where(p => p.Rede == "tiktok").OrderByDescending(p => p.Data))
            {
                var par = Par(t, ig, 24 * 60, false, usadosTt) ?? Par(t, yt, 24 * 60, false, usadosTt);
                if (par == null) { ttLivres.Add(t); continue; }
                usadosTt.Add(par);
                par.Tambem.Add(new OutraRede { Rede = "tiktok", Link = t.Link });
                if (t.Destaque) par.Destaque = true;
            }
            return ig.Concat(yt).Concat(Top("facebook", livres)).Concat(Top("tiktok", ttLivres)).OrderByDescending(p => p.Data).ToList();
        }
        // (24/12/2026) a mesma postagem repetida NA MESMA rede (publicada duas vezes, ou o mesmo vídeo subido de novo): fica uma
        // só — a de destaque, senão a mais nova. "Mesma" = texto parecido (como entre as redes) e até 3 dias de diferença;
        // sem texto: até 10 minutos.
        internal static List<PostRede> SemRepetidasNaRede(List<PostRede> todos)
        {
            var ficam = new List<PostRede>();
            foreach (var p in todos.OrderByDescending(p => p.Destaque).ThenByDescending(p => p.Data))
            {
                var np = Normal(p.Titulo); var temData = Quando(p.Data, out var tp);
                var repetida = temData && ficam.Any(f =>
                {
                    if (f.Rede != p.Rede || !Quando(f.Data, out var tf)) return false;
                    var d = Math.Abs((tf - tp).TotalMinutes); var nf = Normal(f.Titulo);
                    return nf == "" && np == "" ? d <= 10 : d <= 3 * 24 * 60 && Igual(nf, np);
                });
                if (!repetida) ficam.Add(p);
            }
            return ficam;
        }
        // na mesma rede a comparação é mais rígida que entre redes ("Novena · 1º dia" e "Novena · 2º dia" são postagens
        // diferentes): texto igual; ou os dois longos (cortados pelo Mídias em 140) e um é o começo do outro; ou quase as
        // mesmas palavras (90%, a partir de 6)
        internal static bool Igual(string a, string b)
        {
            if (a == "" || b == "") return false;
            if (a == b) return true;
            var (c, l) = a.Length <= b.Length ? (a, b) : (b, a);
            if (c.Length >= 100 && l.StartsWith(c.Contains(' ') ? c.Substring(0, c.LastIndexOf(' ')) : c)) return true;
            var pa = a.Split(' ').Where(w => w.Length >= 3).ToList(); var pb = b.Split(' ').Where(w => w.Length >= 3).ToList();
            if (pa.Count < 6 || pb.Count < 6) return false;
            if (a.Where(char.IsDigit).Count() > 0 && new string(a.Where(char.IsDigit).ToArray()) != new string(b.Where(char.IsDigit).ToArray())) return false;   // números diferentes (dia, hora, data) = postagens diferentes
            var sa = new HashSet<string>(pa); var sb = new HashSet<string>(pb); var com = sa.Intersect(sb).Count();
            return com >= 0.9 * sa.Count && com >= 0.9 * sb.Count;
        }
        static bool Quando(string d, out DateTime t) =>
            DateTime.TryParseExact(d ?? "", "yyyy-MM-ddTHH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t);
        static PostRede Par(PostRede f, List<PostRede> l, int minutos, bool semTextoVale, HashSet<PostRede> usados)
        {
            if (!Quando(f.Data, out var tf)) return null;
            var nf = Normal(f.Titulo); PostRede melhor = null; var dm = double.MaxValue;
            foreach (var p in l)
            {
                if (usados.Contains(p) || !Quando(p.Data, out var tp)) continue;
                var d = Math.Abs((tp - tf).TotalMinutes); var np = Normal(p.Titulo);
                var ok = nf == "" && np == "" ? semTextoVale && d <= 10 : d <= minutos && Parecido(nf, np);
                if (ok && d < dm) { melhor = p; dm = d; }
            }
            return melhor;
        }
        internal static string Normal(string t)
        {
            t = Regex.Replace(t ?? "", @"https?://\S+|www\.\S+|[#@][\p{L}\p{N}_.]+", " ").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(t.Length);
            foreach (var ch in t)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }
        internal static bool Parecido(string a, string b)
        {
            if (a == "" || b == "") return false;
            if (a == b) return true;
            var (c, l) = a.Length <= b.Length ? (a, b) : (b, a);
            if (c.Length >= 20)
            {
                var sem = c.Contains(' ') ? c.Substring(0, c.LastIndexOf(' ')) : c;   // a última palavra pode ter sido cortada
                if (sem.Length >= 16 && l.Contains(sem)) return true;
            }
            var pa = new HashSet<string>(a.Split(' ').Where(w => w.Length >= 3)); var pb = new HashSet<string>(b.Split(' ').Where(w => w.Length >= 3));
            if (pa.Count < 4 || pb.Count < 4) return false;
            return pa.Intersect(pb).Count() >= 0.8 * Math.Min(pa.Count, pb.Count) && pa.Intersect(pb).Count() >= 0.6 * Math.Max(pa.Count, pb.Count);
        }

        // vitrine = código da vitrine de uma conta do Clara Mídias (tipos novos); null = a nuvem da paróquia
        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false, string vitrine = null)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                var lido = await LerDaNuvem(forcar ? "" : modVisto, vitrine);
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (lido == null) { UltimoResultado = "o Clara Mídias ainda não mandou a lista das redes"; return false; }
                if (lido.Value.b == null) { UltimoResultado = "nada novo nas redes"; return false; }
                // (23/12, noite) a lista só conta como vista DEPOIS de guardada: se a gravação falhar, a próxima leitura tenta de novo
                var modLido = lido.Value.mod;
                var lista = (JsonNode.Parse(lido.Value.b)?["lista"]?.AsArray() ?? new JsonArray())
                    .Select(x => new PostRede
                    {
                        Rede = (string)x["rede"] ?? "", Id = (string)x["id"] ?? "", Tipo = (string)x["tipo"] ?? "", Data = (string)x["data"] ?? "",
                        Titulo = (string)x["titulo"] ?? "", Link = (string)x["link"] ?? "", Capa = (string)x["capa"] ?? "",
                        Destaque = x["destaque"]?.GetValueKind() == System.Text.Json.JsonValueKind.True,
                    })
                    .Where(p => (p.Rede == "youtube" || p.Rede == "facebook" || p.Rede == "instagram" || p.Rede == "tiktok") && p.Id != "" && p.Link.StartsWith("https://"))
                    .ToList();
                lista = Escolher(lista);

                var antes = await Ler(); var porChave = antes.ToDictionary(p => p.Rede + "|" + p.Id);
                var mud = new Dictionary<string, byte[]>(); int novas = 0;
                foreach (var p in lista)
                {
                    var url = p.Capa; p.Capa = "";
                    if (porChave.TryGetValue(p.Rede + "|" + p.Id, out var a) && a.Capa != "") { p.Capa = a.Capa; continue; }   // capa já guardada
                    if (a == null) novas++;
                    andamento?.Invoke($"guardando a capa de {p.Rede}…");
                    var b = await BaixarCapa(url);
                    if (b != null) { p.Capa = NomeCapa(p); mud["redes/" + p.Capa] = b; }
                }
                // capas de postagens que saíram da lista
                var ficam = new HashSet<string>(lista.Select(p => p.Capa).Where(c => c != ""));
                foreach (var a in antes.Where(a => a.Capa != "" && !ficam.Contains(a.Capa))) mud["redes/" + a.Capa] = null;
                var novo = JsonSerializer.SerializeToUtf8Bytes(lista, js);
                if (antes.Count == lista.Count && JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { modVisto = modLido; UltimoResultado = "nada novo nas redes"; return false; }
                mud["redes.json"] = novo;
                await Repos.Redacao.Gravar(mud, $"Nas redes: {lista.Count} postagens" + (novas > 0 ? $" ({novas} nova(s))" : ""), Equipe.Logado?.Nome ?? "Clara Press");
                modVisto = modLido;
                UltimoResultado = novas > 0 ? $"{novas} postagem(ns) nova(s) das redes" : "lista das redes atualizada";
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { EsquecerPastas(); modVisto = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}
