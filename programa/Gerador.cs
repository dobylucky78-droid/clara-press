// Gera o site (HTML estático, sem nada para atualizar no servidor) a partir das entradas publicadas,
// e publica no repositório público (só manda o que mudou; apaga o que saiu).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    static class Gerador
    {
        static readonly CultureInfo pt = new CultureInfo("pt-BR");
        static string H(string s) => WebUtility.HtmlEncode(s ?? "");
        static string PastaMiniaturas => Path.Combine(Program.PastaSite, "cache", "miniaturas");
        public static string PastaPrevia => Path.Combine(Program.PastaSite, "previa");
        static string logo1, logo2;   // caminhos no site (img/...) ou null

        // ---------------------------------------------------------------- temas (editor de layout simplificado)
        public static readonly (string id, string nome)[] Temas = { ("livro", "Livro antigo (sépia)"), ("azul", "Azul"), ("verde", "Verde"), ("vinho", "Vinho"), ("moderno", "Claro e moderno") };
        static string TemaCss(SiteCfg s)
        {
            var v = s.Tema switch
            {
                "azul" => "--papel:#f2f5f9;--papel-escuro:#e1e8f1;--folha:#ffffff;--tinta:#1c2836;--tinta-suave:#4a5a6e;--rubrica:#1f4e8c;--ouro:#b8973e;--linha:#c9d6e6;",
                "verde" => "--papel:#f3f6ef;--papel-escuro:#e2eada;--folha:#ffffff;--tinta:#1e2a1b;--tinta-suave:#4c5b47;--rubrica:#2f6b3a;--ouro:#b0903c;--linha:#cfdcc4;",
                "vinho" => "--papel:#f8f1f1;--papel-escuro:#eedfe0;--folha:#fffafa;--tinta:#2b1a1d;--tinta-suave:#5e4448;--rubrica:#7a1f3d;--ouro:#b08a3e;--linha:#e0c8cc;",
                "moderno" => "--papel:#f5f5f3;--papel-escuro:#e9e9e5;--folha:#ffffff;--tinta:#222222;--tinta-suave:#555555;--rubrica:#b3261e;--ouro:#9a9a9a;--linha:#dddddd;--serifa:\"Segoe UI\",system-ui,-apple-system,Roboto,Arial,sans-serif;",
                _ => "",
            };
            if (!string.IsNullOrEmpty(s.CorDestaque)) v += "--rubrica:" + s.CorDestaque + ";";
            if (s.FonteTitulos == "moderna" || s.Tema == "moderno") v += "--titulo:\"Segoe UI\",system-ui,-apple-system,Roboto,Arial,sans-serif;";
            return "/* tema escolhido no Clara Press (Dados do site → Aparência) */\n" + (v == "" ? "" : ":root{" + v + "}\n");
        }

        // ---------------------------------------------------------------- datas: "19 de março de 1957", "março de 1957", "1957"
        public static string DataExtenso(Entrada e)
        {
            var d = e.Data ?? ""; string r;
            if (DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) r = t.Day == 1 ? "1º de " + t.ToString("MMMM 'de' yyyy", pt) : t.ToString("d 'de' MMMM 'de' yyyy", pt);
            else if (DateTime.TryParseExact(d, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out t)) r = t.ToString("MMMM 'de' yyyy", pt);
            else r = d;
            return (e.DataAproximada ? "por volta de " : "") + r;
        }
        static string Ano(Entrada e) => e.Data?.Length >= 4 ? e.Data.Substring(0, 4) : "";
        static string Chave(Entrada e) => (e.Data ?? "").PadRight(10, '0') + e.Titulo;

        // ---------------------------------------------------------------- texto simples → HTML
        // parágrafos (linha em branco), ## subtítulo, > citação, **negrito**, *itálico*, [texto](https://link)
        public static string Marcacao(string texto)
        {
            var sb = new StringBuilder();
            foreach (var bloco in Regex.Split((texto ?? "").Replace("\r", ""), @"\n\s*\n"))
            {
                var b = bloco.Trim('\n'); if (b.Trim() == "") continue;
                var linhas = b.Split('\n');
                if (b.StartsWith("## ")) { sb.Append("<h2>").Append(Inline(b.Substring(3).Trim())).Append("</h2>\n"); continue; }
                if (linhas.All(l => l.StartsWith(">")))
                {
                    sb.Append("<blockquote><p>").Append(string.Join("<br>", linhas.Select(l => Inline(l.TrimStart('>').Trim())))).Append("</p></blockquote>\n");
                    continue;
                }
                sb.Append("<p>").Append(string.Join("<br>", linhas.Select(l => Inline(l.Trim())))).Append("</p>\n");
            }
            return sb.ToString();
        }
        static string Inline(string s)
        {
            s = H(s);
            s = Regex.Replace(s, @"\*\*(.+?)\*\*", "<strong>$1</strong>");
            s = Regex.Replace(s, @"(?<![\*\w])\*(?!\s)(.+?)(?<!\s)\*(?![\*\w])", "<em>$1</em>");
            s = Regex.Replace(s, @"\[([^\]]+)\]\((https?://[^\s\)]+)\)", "<a href=\"$2\" rel=\"noopener\">$1</a>");
            return s;
        }
        public static string TextoPuro(string texto, int max)
        {
            var t = Regex.Replace(texto ?? "", @"[#>*\[\]]|\((https?://[^\)]+)\)", "");
            t = Regex.Replace(t, @"\s+", " ").Trim();
            if (t.Length <= max) return t;
            var corte = t.LastIndexOf(' ', max); return t.Substring(0, corte > max / 2 ? corte : max) + "…";
        }

        // ---------------------------------------------------------------- moldura comum das páginas
        static string Pagina(SiteCfg s, string titulo, string raiz, string ativo, string corpo, string descricao = null)
        {
            var nav = new StringBuilder();
            void Item(string href, string nome, string id) => nav.Append($"<a href=\"{raiz}{href}\"{(ativo == id ? " aria-current=\"page\"" : "")}>{nome}</a>");
            Item("index.html", "Início", "inicio"); Item("linha-do-tempo.html", "Linha do tempo", "tempo"); Item("secoes.html", "Seções", "secoes"); Item("sobre.html", "Sobre", "sobre");
            var tituloPag = titulo == null ? $"{H(s.Paroquia)} · {H(s.Titulo)}" : $"{H(titulo)} · {H(s.Paroquia)}";
            return $@"<!DOCTYPE html>
<html lang=""pt-BR"">
<head>
<meta charset=""utf-8"">
<meta name=""viewport"" content=""width=device-width, initial-scale=1"">
<title>{tituloPag}</title>
<meta name=""description"" content=""{H(descricao ?? s.Subtitulo)}"">
<link rel=""stylesheet"" href=""{raiz}estilo.css"">
<link rel=""stylesheet"" href=""{raiz}tema.css"">
{(logo1 != null ? $"<link rel=\"icon\" href=\"{raiz}{logo1}\" type=\"image/png\">" : $"<link rel=\"icon\" href=\"{raiz}icone.svg\" type=\"image/svg+xml\">")}
</head>
<body>
<header class=""topo"">
  <a class=""marca"" href=""{raiz}index.html"">
    {(logo1 != null ? $"<img class=\"brasao\" src=\"{raiz}{logo1}\" alt=\"\">" : "<span class=\"cruz\" aria-hidden=\"true\">✠</span>")}
    <span class=""marca-txt""><span class=""livro"">{H(s.Paroquia)}</span><span class=""paroquia"">{H(s.Titulo)}</span></span>
  </a>
  <nav class=""menu"">{nav}</nav>
</header>
<main>
{corpo}
</main>
<footer class=""rodape"">
  {(logo1 == null && logo2 == null ? "<p class=\"ornamento\" aria-hidden=\"true\">❦</p>" : "<p class=\"logos\">" + (logo1 != null ? $"<img src=\"{raiz}{logo1}\" alt=\"{H(s.Paroquia)}\">" : "") + (logo2 != null ? $"<img src=\"{raiz}{logo2}\" alt=\"{H(s.Logo2Texto)}\">" : "") + "</p>")}
  <p>{H(s.Paroquia)}{(string.IsNullOrWhiteSpace(s.Subtitulo) ? "" : " · " + H(s.Subtitulo))}</p>
  <p class=""miudo"">Versão digital de divulgação histórica. O Livro Tombo oficial é guardado na secretaria paroquial.{(string.IsNullOrWhiteSpace(s.Contato) ? "" : " Contato: " + H(s.Contato))}</p>
  <p class=""miudo"">{(string.IsNullOrWhiteSpace(s.Rodape) ? "" : H(s.Rodape.Trim()) + " · ")}feito com o Clara Press, da série MiguelAngelus.</p>
</footer>
</body>
</html>
";
        }

        static string Midia(Entrada e, Foto f, string raiz, bool miniatura)
        {
            var leg = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(f.Legenda)) leg.Append(H(f.Legenda));
            if (!string.IsNullOrWhiteSpace(f.Credito)) leg.Append($" <span class=\"credito\">{(f.Tipo == "foto" || f.Tipo == "gif" ? "Foto" : "Vídeo")}: {H(f.Credito)}</span>");
            var cap = leg.Length > 0 ? $"<figcaption>{leg}</figcaption>" : "";
            var src = $"{raiz}fotos/{e.Id}/{f.Arquivo}";
            string conteudo = f.Tipo switch
            {
                "youtube" => Fotos.IdYoutube(f.Url) is string yid
                    ? $"<div class=\"video\"><iframe src=\"https://www.youtube-nocookie.com/embed/{yid}\" title=\"{H(f.Legenda == "" ? e.Titulo : f.Legenda)}\" loading=\"lazy\" allow=\"accelerometer; encrypted-media; gyroscope; picture-in-picture\" allowfullscreen></iframe></div>"
                    : "",
                "video" => $"<video src=\"{src}\" controls playsinline preload=\"metadata\"></video>",
                "gif" => $"<img src=\"{src}\" alt=\"{H(f.Legenda)}\" loading=\"lazy\">",
                _ => $"<a href=\"{src}\"><img src=\"{raiz}fotos/{e.Id}/p-{f.Arquivo}\" alt=\"{H(f.Legenda)}\" loading=\"lazy\"></a>",
            };
            if (conteudo == "") return "";
            return $"<figure class=\"midia midia-{f.Tipo}\">{conteudo}{cap}</figure>\n";
        }

        static string Capa(Entrada e, string raiz)
        {
            var f = e.Fotos.FirstOrDefault(x => x.Tipo == "foto" || x.Tipo == "gif");
            if (f != null) return $"<img src=\"{raiz}fotos/{e.Id}/{(f.Tipo == "foto" ? "p-" : "")}{f.Arquivo}\" alt=\"\" loading=\"lazy\">";
            var y = e.Fotos.FirstOrDefault(x => x.Tipo == "youtube" && Fotos.IdYoutube(x.Url) != null);
            if (y != null) return $"<img src=\"https://i.ytimg.com/vi/{Fotos.IdYoutube(y.Url)}/hqdefault.jpg\" alt=\"\" loading=\"lazy\">";
            return "";
        }

        static string Cartao(SiteCfg s, Entrada e, string raiz)
        {
            var capa = Capa(e, raiz);
            return $@"<a class=""cartao{(capa == "" ? " sem-foto" : "")}"" href=""{raiz}registro/{e.Id}.html"">
  {(capa == "" ? "" : $"<span class=\"cartao-foto\">{capa}</span>")}
  <span class=""cartao-txt"">
    <span class=""data"">{H(DataExtenso(e))}</span>
    <span class=""titulo"">{H(e.Titulo)}</span>
    <span class=""resumo"">{H(TextoPuro(e.Texto, 150))}</span>
    <span class=""secao"">{H(Secoes.Nome(s, e.Secao))}{(e.AConfirmar ? " · <em>a confirmar</em>" : "")}</span>
  </span>
</a>";
        }

        // ---------------------------------------------------------------- o site todo (caminho → conteúdo)
        // fotosDe(entrada, arquivo) devolve os bytes da mídia (do cache local ou do repositório)
        public static async Task<Dictionary<string, byte[]>> Gerar(SiteCfg s, List<Entrada> pub, Func<Entrada, string, Task<byte[]>> midiaDe, string realce = null)
        {
            var arq = new Dictionary<string, byte[]>();
            void Txt(string c, string t) => arq[c] = Encoding.UTF8.GetBytes(t);
            var ordem = pub.OrderBy(Chave).ToList();
            var modelo = Path.Combine(Program.Pasta, "modelo-site");
            foreach (var f in Directory.GetFiles(modelo, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(modelo, f).Replace('\\', '/');
                if (!rel.StartsWith("img/")) arq[rel] = File.ReadAllBytes(f);   // os logos embutidos só entram se o site usar
            }
            async Task<string> PorLogo(string nome)
            {
                var b = await Entradas.LerLogo(nome); if (b == null) return null;
                var c = "img/" + (nome.StartsWith("embutido:") ? nome.Substring(9) : nome); arq[c] = b; return c;
            }
            logo1 = await PorLogo(s.Logo); logo2 = await PorLogo(s.Logo2);
            Txt("tema.css", TemaCss(s));
            arq[".nojekyll"] = Array.Empty<byte>();
            if (!string.IsNullOrWhiteSpace(s.Dominio)) Txt("CNAME", s.Dominio.Trim() + "\n");

            // início
            var ini = new StringBuilder();
            ini.Append($@"<section class=""capa"">
  {(logo1 != null ? $"<img class=\"brasao-capa\" src=\"{logo1}\" alt=\"{H(s.Paroquia)}\">" : "")}
  <p class=""sobretitulo"">{H(s.Titulo)}</p>
  <h1>{H(s.Paroquia)}</h1>
  {(string.IsNullOrWhiteSpace(s.Subtitulo) ? "" : $"<p class=\"subtitulo\">{H(s.Subtitulo)}</p>")}
  {(logo1 != null ? "" : "<p class=\"ornamento\" aria-hidden=\"true\">✠</p>")}
</section>
");
            if (!string.IsNullOrWhiteSpace(s.Apresentacao)) ini.Append($"<section class=\"apresentacao folha\">{Marcacao(s.Apresentacao)}</section>\n");
            if (ordem.Count == 0) ini.Append("<section class=\"folha\"><p class=\"vazio\">Os primeiros registros estão sendo preparados.</p></section>\n");
            else
            {
                var recentes = pub.OrderByDescending(e => e.Publicada).Take(6).ToList();
                ini.Append("<section><h2 class=\"faixa\">Registros recentes</h2><div class=\"cartoes\">");
                foreach (var e in recentes) ini.Append(Cartao(s, e, ""));
                ini.Append("</div><p class=\"mais\"><a href=\"linha-do-tempo.html\">Ver toda a linha do tempo →</a></p></section>\n");
            }
            ini.Append("<section><h2 class=\"faixa\">Seções</h2><div class=\"secoes\">");
            foreach (var sc in Secoes.Do(s))
            {
                var n = ordem.Count(e => e.Secao == sc.id);
                ini.Append($"<a class=\"secao-card\" href=\"secao/{sc.id}.html\"><span class=\"nome\">{H(sc.nome)}</span><span class=\"desc\">{H(sc.desc)}</span><span class=\"conta\">{(n == 0 ? "em preparo" : n == 1 ? "1 registro" : n + " registros")}</span></a>");
            }
            ini.Append("</div></section>\n");
            if (!string.IsNullOrWhiteSpace(s.Endereco) || !string.IsNullOrWhiteSpace(s.Horarios))
            {
                ini.Append("<section><h2 class=\"faixa\">Venha nos visitar</h2><div class=\"visita folha\">");
                if (!string.IsNullOrWhiteSpace(s.Horarios)) ini.Append("<div><h3>Horários</h3><p>" + string.Join("<br>", s.Horarios.Replace("\r", "").Split('\n').Where(l => l.Trim() != "").Select(l => H(l.Trim()))) + "</p></div>");
                if (!string.IsNullOrWhiteSpace(s.Endereco)) ini.Append("<div><h3>Endereço</h3><p>" + string.Join("<br>", s.Endereco.Replace("\r", "").Split('\n').Where(l => l.Trim() != "").Select(l => H(l.Trim()))) + "</p>"
                    + $"<p><a href=\"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString(s.Endereco.Replace("\n", " ") + " " + s.Paroquia)}\" rel=\"noopener\">Ver no mapa →</a></p></div>");
                ini.Append("</div></section>\n");
            }
            Txt("index.html", Pagina(s, null, "", "inicio", ini.ToString()));

            // linha do tempo: por década e ano
            var lt = new StringBuilder("<section class=\"folha\"><h1>Linha do tempo</h1><p class=\"intro\">Os registros da paróquia em ordem, do mais antigo ao mais recente.</p></section>\n<section class=\"tempo\">");
            foreach (var dec in ordem.GroupBy(e => Ano(e).Length == 4 ? Ano(e).Substring(0, 3) + "0" : "?"))
            {
                lt.Append($"<h2 class=\"decada\">{(dec.Key == "?" ? "Sem data" : "Década de " + dec.Key)}</h2><ol class=\"marcos\">");
                foreach (var e in dec)
                    lt.Append($"<li{(e.Id == realce ? " class=\"realce\"" : "")}><span class=\"ano\">{H(Ano(e))}</span>{Cartao(s, e, "")}</li>");
                lt.Append("</ol>");
            }
            if (ordem.Count == 0) lt.Append("<p class=\"vazio\">Ainda não há registros publicados.</p>");
            lt.Append("</section>\n");
            Txt("linha-do-tempo.html", Pagina(s, "Linha do tempo", "", "tempo", lt.ToString()));

            // seções
            var sec = new StringBuilder("<section class=\"folha\"><h1>Seções</h1></section><section><div class=\"secoes\">");
            foreach (var sc in Secoes.Do(s))
            {
                var n = ordem.Count(e => e.Secao == sc.id);
                sec.Append($"<a class=\"secao-card\" href=\"secao/{sc.id}.html\"><span class=\"nome\">{H(sc.nome)}</span><span class=\"desc\">{H(sc.desc)}</span><span class=\"conta\">{(n == 0 ? "em preparo" : n == 1 ? "1 registro" : n + " registros")}</span></a>");
                var l = ordem.Where(e => e.Secao == sc.id).ToList();
                var c = new StringBuilder($"<section class=\"folha\"><p class=\"sobretitulo\">Seção</p><h1>{H(sc.nome)}</h1><p class=\"intro\">{H(sc.desc)}</p></section><section><div class=\"cartoes\">");
                foreach (var e in l) c.Append(Cartao(s, e, "../"));
                c.Append("</div>");
                if (l.Count == 0) c.Append("<p class=\"vazio\">Esta seção ainda está em preparo.</p>");
                c.Append("</section>");
                Txt($"secao/{sc.id}.html", Pagina(s, sc.nome, "../", "secoes", c.ToString(), sc.desc));
            }
            sec.Append("</div></section>");
            Txt("secoes.html", Pagina(s, "Seções", "", "secoes", sec.ToString()));

            // cada registro
            for (int i = 0; i < ordem.Count; i++)
            {
                var e = ordem[i];
                var c = new StringBuilder("<article class=\"registro folha\">");
                c.Append($"<p class=\"data rubrica\">{H(DataExtenso(e))}</p><h1>{H(e.Titulo)}</h1>");
                c.Append($"<p class=\"secao\"><a href=\"../secao/{e.Secao}.html\">{H(Secoes.Nome(s, e.Secao))}</a></p>");
                if (e.AConfirmar) c.Append("<p class=\"aviso\">Registro <strong>a confirmar</strong>: as informações abaixo vêm de relatos e ainda aguardam documento.</p>");
                var midias = e.Fotos.ToList();
                if (midias.Count > 0) c.Append(Midia(e, midias[0], "../", false));
                c.Append($"<div class=\"texto\">{Marcacao(e.Texto)}</div>");
                if (midias.Count > 1) { c.Append("<div class=\"galeria\">"); foreach (var f in midias.Skip(1)) c.Append(Midia(e, f, "../", true)); c.Append("</div>"); }
                if (!string.IsNullOrWhiteSpace(e.Fontes)) c.Append($"<aside class=\"fontes\"><h2>Fontes</h2>{Marcacao(e.Fontes)}</aside>");
                c.Append("<nav class=\"vizinhos\">");
                c.Append(i > 0 ? $"<a class=\"ant\" href=\"{ordem[i - 1].Id}.html\"><span>← anterior</span>{H(ordem[i - 1].Titulo)}</a>" : "<span></span>");
                c.Append(i < ordem.Count - 1 ? $"<a class=\"prox\" href=\"{ordem[i + 1].Id}.html\"><span>próximo →</span>{H(ordem[i + 1].Titulo)}</a>" : "<span></span>");
                c.Append("</nav></article>");
                Txt($"registro/{e.Id}.html", Pagina(s, e.Titulo, "../", "tempo", c.ToString(), TextoPuro(e.Texto, 160)));

                foreach (var f in e.Fotos.Where(x => x.Tipo != "youtube" && x.Arquivo != ""))
                {
                    var b = await midiaDe(e, f.Arquivo);
                    if (b == null) continue;
                    arq[$"fotos/{e.Id}/{f.Arquivo}"] = b;
                    if (f.Tipo == "foto") arq[$"fotos/{e.Id}/p-{f.Arquivo}"] = Miniatura(e.Id, f.Arquivo, b);
                }
            }

            // sobre
            var sobre = new StringBuilder($@"<section class=""folha""><h1>Sobre o Livro Tombo digital</h1>
<p>O <em>livro tombo</em> é o livro onde cada paróquia registra a sua história: a fundação, os padres que passaram, as obras, as visitas, as festas e os acontecimentos que marcaram a comunidade.</p>
<p>Esta é a versão digital, aberta a todos, da história da <strong>{H(s.Paroquia)}</strong>{(string.IsNullOrWhiteSpace(s.Congregacao) ? "" : ", confiada aos " + H(s.Congregacao.Trim()))}. Os registros são escritos por voluntários da paróquia e revisados antes de serem publicados.</p>
<p>Registros marcados como <em>a confirmar</em> vêm de relatos e lembranças, e aguardam documento. Se você tem fotos, documentos ou lembranças que ajudem a contar esta história, procure a secretaria paroquial.</p>
<p class=""miudo"">O Livro Tombo oficial, com os registros canônicos, é guardado na secretaria paroquial. Este site não publica registros de sacramentos nem dados pessoais.</p>
</section>");
            Txt("sobre.html", Pagina(s, "Sobre", "", "sobre", sobre.ToString()));
            Txt("404.html", Pagina(s, "Página não encontrada", "/", "", "<section class=\"folha\"><h1>Página não encontrada</h1><p>Esta página não existe (ou mudou de lugar). <a href=\"/index.html\">Voltar ao início</a>.</p></section>"));
            return arq;
        }

        // miniatura (lado maior 640) com cache pelo conteúdo
        static byte[] Miniatura(string id, string arquivo, byte[] original)
        {
            var dir = Path.Combine(PastaMiniaturas, id); Directory.CreateDirectory(dir);
            var cache = Path.Combine(dir, Repos.ShaGit(original).Substring(0, 16) + ".jpg");
            if (File.Exists(cache)) return File.ReadAllBytes(cache);
            using (var ms = new MemoryStream(original)) using (var img = Image.FromStream(ms)) Fotos.Reduzir(img, 640, cache, 80);
            return File.ReadAllBytes(cache);
        }

        // mídias: do cache deste computador; se não tiver, do repositório "redação"
        public static async Task<byte[]> MidiaPadrao(Entrada e, string arquivo)
        {
            var local = Path.Combine(Entradas.PastaFotos, e.Id, arquivo);
            if (File.Exists(local)) return File.ReadAllBytes(local);
            var nova = Path.Combine(Entradas.PastaFotos, "_nova", arquivo);
            if (File.Exists(nova)) return File.ReadAllBytes(nova);
            var b = await Repos.Redacao.Ler($"fotos/{e.Id}/{arquivo}");
            if (b != null) { Directory.CreateDirectory(Path.GetDirectoryName(local)); File.WriteAllBytes(local, b); }
            return b;
        }

        // ---------------------------------------------------------------- prévia (pasta local) e publicação (repositório do site)
        // a prévia mostra o site como ficaria com esta entrada (rascunho) publicada
        public static async Task<string> Previa(Entrada rascunho)
        {
            var s = await Entradas.LerSite();
            var (pub, _) = await Entradas.Todas();
            if (rascunho != null)
            {
                if (string.IsNullOrEmpty(rascunho.Id)) rascunho.Id = "previa-" + (Entradas.Slug(rascunho.Titulo) is string sl && sl != "" ? sl : "registro");
                pub = pub.Where(e => e.Id != rascunho.Id).Append(rascunho).ToList();
            }
            var arq = await Gerar(s, pub, MidiaPadrao, rascunho?.Id);
            if (Directory.Exists(PastaPrevia)) Directory.Delete(PastaPrevia, true);
            foreach (var a in arq)
            {
                var c = Path.Combine(PastaPrevia, a.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(c)); File.WriteAllBytes(c, a.Value);
            }
            return rascunho == null ? "index.html" : $"registro/{rascunho.Id}.html";
        }

        public static async Task PublicarSite(Action<string> andamento, string mensagem)
        {
            andamento?.Invoke("montando as páginas…");
            var s = await Entradas.LerSite();
            var (pub, _) = await Entradas.Todas();
            var arq = await Gerar(s, pub, MidiaPadrao);
            andamento?.Invoke("enviando para o site…");
            var mud = new Dictionary<string, byte[]>(arq);
            foreach (var k in (await Repos.Site.Listar()).Keys)
                if (!arq.ContainsKey(k) && k != "LEIA-ME.md" && k != "README.md") mud[k] = null;   // o que saiu do site
            var mudou = await Repos.Site.Gravar(mud, mensagem, Equipe.Logado?.Nome ?? "Clara Press");
            andamento?.Invoke(mudou ? "site atualizado — em cerca de 1 minuto aparece no endereço" : "o site já estava igual");
        }
    }
}
