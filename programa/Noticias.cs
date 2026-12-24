// (23/12/2026) 📰 Notícias da Igreja: as manchetes mais novas de sites católicos que têm RSS aberto, para o site da
// paróquia ficar vivo mesmo nos dias sem postagem. Só o título, a data e o link para a notícia NO SITE DE ORIGEM (com o
// nome da fonte): o texto e as fotos continuam lá (direitos de quem escreveu). A Pascom escolhe as fontes no wizard.
//  - Lê na varredura de hora em hora (como as redes); só regrava noticias.json na redação se mudou.
//  - Link só http(s) e do próprio site da fonte; título sem HTML e curto.
//  - Teste: PRESS_NOTICIAS_TESTE = pasta com <fonte>.xml (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace MiguelAngelusPress
{
    sealed class NoticiaSite
    {
        public string Fonte { get; set; } = "";     // id da fonte (Noticias.Fontes)
        public string Titulo { get; set; } = "";
        public string Link { get; set; } = "";
        public string Data { get; set; } = "";      // aaaa-mm-ddTHH:mm (hora local)
    }

    static class Noticias
    {
        public static readonly (string id, string nome, string url, string site)[] Fontes =
        {
            ("vaticannews", "Vatican News", "https://www.vaticannews.va/pt.rss.xml", "vaticannews.va"),
            ("papa", "Vatican News · Papa", "https://www.vaticannews.va/pt/papa.rss.xml", "vaticannews.va"),
            ("cnbb", "CNBB", "https://www.cnbb.org.br/feed/", "cnbb.org.br"),
            ("cancaonova", "Canção Nova Notícias", "https://noticias.cancaonova.com/feed/", "cancaonova.com"),
            ("arqrio", "Arquidiocese do Rio", "https://arqrio.org.br/feed/", "arqrio.org.br"),
        };
        public static string NomeFonte(string id) => Fontes.FirstOrDefault(f => f.id == id).nome ?? id;
        public static readonly string[] Padrao = { "vaticannews", "cnbb", "arqrio" };
        const int PorFonte = 6;

        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static readonly HttpClient http = Criar();
        static HttpClient Criar() { var h = new HttpClient { Timeout = TimeSpan.FromSeconds(25) }; h.DefaultRequestHeaders.UserAgent.ParseAdd("ClaraPress/1.0 (site de paroquia)"); return h; }
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_NOTICIAS_TESTE") : null;

        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static bool rodando;

        public static async Task<List<NoticiaSite>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("noticias.json"); return b == null ? new List<NoticiaSite>() : JsonSerializer.Deserialize<List<NoticiaSite>>(b, js) ?? new List<NoticiaSite>(); }
            catch { return new List<NoticiaSite>(); }
        }

        static string Limpo(string s)
        {
            s = WebUtility.HtmlDecode(Regex.Replace(s ?? "", "<[^>]+>", " "));
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s.Length > 160 ? s.Substring(0, 157).TrimEnd() + "…" : s;
        }
        static bool LinkOk(string link, string site) =>
            Uri.TryCreate(link, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http")
            && (u.Host.Equals(site, StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith("." + site, StringComparison.OrdinalIgnoreCase));

        // RSS 2.0 (item/title/link/pubDate) ou Atom (entry/title/link@href/updated)
        public static List<NoticiaSite> DoRss(string xml, string fonte, string site)
        {
            var l = new List<NoticiaSite>();
            XDocument d;
            try { d = XDocument.Parse(xml, LoadOptions.None); } catch { return l; }
            var itens = d.Descendants().Where(e => e.Name.LocalName == "item" || e.Name.LocalName == "entry");
            foreach (var it in itens)
            {
                string Filho(string n) => it.Elements().FirstOrDefault(e => e.Name.LocalName == n)?.Value ?? "";
                var titulo = Limpo(Filho("title"));
                var link = Filho("link").Trim();
                if (link == "") link = it.Elements().FirstOrDefault(e => e.Name.LocalName == "link")?.Attribute("href")?.Value ?? "";
                if (titulo == "" || !LinkOk(link, site)) continue;
                var quando = Filho("pubDate"); if (quando == "") quando = Filho("updated"); if (quando == "") quando = Filho("published");
                var data = DateTimeOffset.TryParse(Regex.Replace(quando, @"\s+(GMT|UT|UTC)$", " +0000"), CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var dt)
                    ? dt.ToLocalTime().ToString("yyyy-MM-ddTHH:mm") : "";
                l.Add(new NoticiaSite { Fonte = fonte, Titulo = titulo, Link = link, Data = data });
                if (l.Count >= PorFonte) break;
            }
            return l;
        }

        // true se a lista da redação mudou
        public static async Task<bool> Varrer(IEnumerable<string> fontes, Action<string> andamento)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                var lista = new List<NoticiaSite>(); var erros = new List<string>();
                foreach (var f in Fontes.Where(f => fontes.Contains(f.id)))
                {
                    andamento?.Invoke("lendo as notícias de " + f.nome + "…");
                    try
                    {
                        string xml;
                        if (Teste != null) { var a = Path.Combine(Teste, f.id + ".xml"); if (!File.Exists(a)) continue; xml = File.ReadAllText(a); }
                        else xml = await http.GetStringAsync(f.url);
                        lista.AddRange(DoRss(xml, f.id, f.site));
                    }
                    catch (Exception e) { erros.Add(f.nome + ": " + e.Message); }
                }
                UltimaLeitura = DateTime.Now; UltimoErro = erros.Count > 0 && lista.Count == 0 ? string.Join("; ", erros) : "";
                // a mesma notícia em duas fontes (Vatican News geral e Papa): fica uma
                lista = lista.GroupBy(n => n.Link).Select(g => g.First()).OrderByDescending(n => n.Data).ToList();
                var antes = await Ler();
                if (lista.Count == 0 || JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { UltimoResultado = lista.Count == 0 ? "nenhuma notícia lida" : "nada novo nas notícias"; return false; }
                await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["noticias.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js) },
                    $"Notícias da Igreja: {lista.Count} manchete(s)", Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = $"{lista.Count} manchete(s)" + (erros.Count > 0 ? $" ({erros.Count} fonte(s) sem resposta)" : "");
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; return false; }
            finally { rodando = false; }
        }
        public static void Esquecer() { UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}
