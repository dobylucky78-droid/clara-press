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
    static partial class Gerador
    {
        static readonly CultureInfo pt = new CultureInfo("pt-BR");
        static string H(string s) => WebUtility.HtmlEncode(s ?? "");
        static string PastaMiniaturas => Path.Combine(Program.PastaSite, "cache", "miniaturas");
        public static string PastaPrevia => Path.Combine(Program.PastaSite, "previa");
        static string logo1, logo2;   // caminhos no site (img/...) ou null
        static List<PastoraisSite.Pagina> pastoraisAtual = new List<PastoraisSite.Pagina>();   // (23/12/2026) páginas das pastorais
        static List<TirinhaSite> tirinhasAtual = new List<TirinhaSite>();      // (23/12/2026) tirinhas aprovadas, de hoje para trás
        static List<VideoInfantil> infantilAtual = new List<VideoInfantil>();   // (23/12/2026) vídeos dos personagens (Studio → Mídias)
        static List<LiveSite> aoVivoAtual = new List<LiveSite>();   // (23/12/2026) live no ar e agendadas (Cast)
        static List<EventoSite> agendaAtual = new List<EventoSite>();   // (23/12/2026) eventos por vir (Secretaria)
        static List<PostRede> redesAtual = new List<PostRede>();   // (23/12/2026) postagens das redes (Clara Mídias), lidas da redação a cada geração

        // ---------------------------------------------------------------- áreas e blocos (wizard "Montar o site", 23/12/2026)
        // pronta = já dá para ligar; as outras chegam nas próximas etapas (puxando dos outros programas da série).
        public static readonly (string id, string nome, string desc, bool pronta, string fonte)[] AreasCatalogo =
        {
            ("jubileu", "Jubileu de 70 anos", "Página especial dos preparativos: selo, contagem regressiva, texto da Pascom, a programação (eventos da Secretaria) e as postagens sobre o jubileu", true, "Secretaria · Clara Mídias"),
            ("comunidades", "Comunidades e horários", "A Matriz e as capelas com endereço, mapa e as celebrações da semana, puxadas da agenda do MiguelAngelus", true, "MiguelAngelus"),
            ("horarios", "Horários", "Missas, confissões e atendimento da secretaria", true, ""),
            ("livro", "Livro Tombo", "A história da paróquia: linha do tempo, seções e registros", true, ""),
            ("sacramentos", "Sacramentos", "Batismo, crisma, casamento… o que é preciso e como agendar", true, ""),
            ("dizimo", "Dízimo e ofertas", "Chave PIX e QR da paróquia (o site não recebe pagamento)", true, ""),
            ("contato", "Contato e endereço", "Endereço com mapa, telefone e e-mail da paróquia", true, ""),
            ("agenda", "Agenda", "Eventos da paróquia puxados da Secretaria; o que passou some sozinho", true, "Secretaria"),
            ("redes", "Nas redes", "Todas as postagens do YouTube, Instagram, Facebook e TikTok, puxadas sozinhas do Clara Mídias", true, "Clara Mídias"),
            ("aovivo", "Ao vivo", "Aviso de missa no ar e as transmissões gravadas, do Cast", true, "Cast"),
            ("pastorais", "Pastorais", "Uma página por pastoral: o texto escrito pela Pascom e os encontros do calendário da Secretaria (sem lista de membros)", true, "Secretaria"),
            ("infantil", "Infantil", "Tirinhas do santo do dia e vídeos dos personagens, do Clara Studio", true, "Clara Studio"),
            ("calendario", "Calendário", "Mês a mês: os eventos da paróquia e os encontros das pastorais juntos, com filtro por pastoral e para assinar no celular", true, "Secretaria"),
            // (24/12/2026) pedidos do pároco (entram pelo perfil "Portal do pároco"; não vêm ligadas num site novo)
            ("paroquia", "A Paróquia", "A história da paróquia, a congregação que a atende e os padres (textos da Pascom)", true, ""),
            ("missas", "Horário de missas", "A Matriz e as missas nas comunidades, montado sozinho da agenda do MiguelAngelus (com as mudanças dos próximos dias)", true, "MiguelAngelus"),
            ("social", "Serviço Social", "O serviço social da paróquia: o atendimento e as pastorais sociais", true, ""),
        };
        public static readonly (string id, string nome, string desc, bool pronto)[] BlocosCatalogo =
        {
            ("jubileu", "Jubileu", "Faixa do jubileu com o selo, a contagem regressiva e o próximo evento", true),
            ("padroeiro", "Padroeiro", "A imagem e o nome do padroeiro, com a data da festa", true),
            ("apresentacao", "Apresentação", "O texto de boas-vindas", true),
            ("horarios", "Horários", "Missas e secretaria", true),
            ("livro", "Do Livro Tombo", "Os registros mais novos da história da paróquia", true),
            ("dizimo", "Dízimo", "Chamada curta com a chave PIX", true),
            ("visita", "Venha nos visitar", "Endereço com mapa", true),
            ("agenda", "Agenda", "Próximos eventos (Secretaria)", true),
            ("redes", "Nas redes", "As últimas postagens (Clara Mídias)", true),
            ("aovivo", "Ao vivo", "Missa no ar agora e a próxima transmissão (Cast)", true),
            ("infantil", "Infantil", "A tirinha do santo do dia e o vídeo mais novo (Clara Studio)", true),
            ("pastorais", "Pastorais", "Os próximos encontros das pastorais (Secretaria)", true),
            ("semana", "Próximos dias", "Eventos e encontros das pastorais das próximas duas semanas, tudo junto (Secretaria)", true),
        };
        public static string NomeArea(string id) => AreasCatalogo.FirstOrDefault(a => a.id == id).nome ?? id;
        // o nome no menu: o que o designer escreveu no 🧭 Menu do site, senão o de fábrica
        public static string NomeMenuPadrao(string id) => id == "inicio" ? "Início" : id == "jubileu" ? "🎉 Jubileu" : NomeArea(id);
        static string NomeMenu(SiteCfg s, string id) => s.MenuNomes != null && s.MenuNomes.TryGetValue(id, out var n) && Tem(n) ? n.Trim() : PaginaDoMenu(s, id)?.Titulo ?? NomeMenuPadrao(id);
        static readonly Dictionary<string, string> PaginaArea = new Dictionary<string, string>
        {
            ["jubileu"] = "jubileu.html", ["comunidades"] = "comunidades.html", ["horarios"] = "horarios.html", ["livro"] = "livro-tombo.html", ["sacramentos"] = "sacramentos.html",
            ["dizimo"] = "dizimo.html", ["contato"] = "contato.html", ["redes"] = "redes.html", ["agenda"] = "agenda.html", ["aovivo"] = "ao-vivo.html", ["infantil"] = "infantil.html", ["pastorais"] = "pastorais.html", ["calendario"] = "calendario.html",
            ["paroquia"] = "paroquia.html", ["missas"] = "horario-de-missas.html", ["social"] = "servico-social.html",
        };
        static bool Tem(string s) => !string.IsNullOrWhiteSpace(s);
        // área com conteúdo (área ligada mas vazia não aparece: página vazia é sinal de site abandonado)
        static bool AreaViva(SiteCfg s, string id) => id switch
        {
            "jubileu" => jubileuImg != null || Tem(s.JubileuTexto),
            "comunidades" => comunidadesAtual.Locais.Count > 0,
            "horarios" => Tem(s.Horarios) || Tem(s.Secretaria),
            "livro" => true,
            "sacramentos" => Tem(s.Sacramentos),
            "dizimo" => Tem(s.Pix) || Tem(s.DizimoTexto) || Tem(s.PixQr),
            "contato" => Tem(s.Endereco) || Tem(s.Contato) || Tem(s.Secretaria),
            "redes" => redesAtual.Count > 0,
            "agenda" => agendaAtual.Count > 0,
            "aovivo" => aoVivoAtual.Count > 0 || Gravadas().Any(),
            "infantil" => infantilAtual.Count > 0 || tirinhasAtual.Count > 0,
            "pastorais" => pastoraisAtual.Count > 0,
            "calendario" => agendaAtual.Count > 0 || pastoraisAtual.Any(pg => pg.Eventos.Count > 0),
            "paroquia" => TemParoquia(s) || EmPrevia,
            "missas" => TemMissas(s),
            "social" => TemSocial(s) || EmPrevia,
            _ => false,
        };
        static List<string> AreasDo(SiteCfg s) => (s.Areas ?? new List<string>()).Where(a => PaginaArea.ContainsKey(a) ? AreaViva(s, a) : PaginaDoMenu(s, a) != null).ToList();
        // (F4) 📄 as páginas montadas no Estúdio entram no menu como "pg-<id>"
        static PaginaLivre PaginaDoMenu(SiteCfg s, string a) => a.StartsWith("pg-") ? (s.Paginas ?? new List<PaginaLivre>()).FirstOrDefault(p => "pg-" + p.Id == a) : null;
        static string ArquivoArea(SiteCfg s, string a) => PaginaArea.TryGetValue(a, out var f) ? f : "pagina-" + a.Substring(3) + ".html";
        static string Linhas(string t) => string.Join("<br>", (t ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim() != "").Select(l => H(l.Trim())));
        static string Mapa(SiteCfg s) => $"https://www.google.com/maps/search/?api=1&query={Uri.EscapeDataString((s.Endereco ?? "").Replace("\n", " ") + " " + s.Paroquia)}";

        // ---------------------------------------------------------------- (1.1.10) 📲 app do site (PWA)
        // Pedido de 26/12/2026: quem abre o site no celular pode "instalar" — ícone na tela inicial, abre em tela cheia,
        // e sem internet mostra a última versão vista. Android: botão Instalar (beforeinstallprompt); iPhone: instruções
        // (Compartilhar → Adicionar à Tela de Início). Nada de dados de quem instala: não há cadastro nem notificação.
        static string CorTema(SiteCfg s, string nome, string padrao)
        {
            var m = Regex.Matches(TemaCss(s), "--" + nome + @":\s*(#[0-9a-fA-F]{3,8})");
            return m.Count > 0 ? m[m.Count - 1].Groups[1].Value : padrao;
        }
        static string NomeCurtoApp(SiteCfg s)
        {
            var n = Regex.Replace((s.Paroquia ?? "").Trim(), @"^(par[óo]quia|santu[áa]rio)\s+", "", RegexOptions.IgnoreCase);
            return n == "" ? "Paróquia" : n.Length <= 24 ? n : n.Substring(0, 24).TrimEnd();
        }
        static string CabecaApp(SiteCfg s, string raiz) =>
            $"<link rel=\"manifest\" href=\"{raiz}manifest.webmanifest\">\n<meta name=\"theme-color\" content=\"{CorTema(s, "rubrica", "#8b1e1e")}\">\n" +
            $"<link rel=\"apple-touch-icon\" href=\"{raiz}app/icone-180{iconeVersao}.png\">\n<meta name=\"apple-mobile-web-app-capable\" content=\"yes\">\n<meta name=\"mobile-web-app-capable\" content=\"yes\">\n" +
            $"<meta name=\"apple-mobile-web-app-title\" content=\"{H(NomeCurtoApp(s))}\">\n<script src=\"{raiz}instalar.js\" data-raiz=\"{raiz}\" data-nome=\"{H(NomeCurtoApp(s))}\" defer></script>";

        static string iconeVersao = "";   // "-<hash>" da imagem do ícone: trocando a imagem, muda o nome e o celular busca de novo
        static void AppDoSite(SiteCfg s, Dictionary<string, byte[]> arq)
        {
            var fundo = CorTema(s, "folha", "#fffaf0"); var cor = CorTema(s, "rubrica", "#8b1e1e");
            // (26/12/2026) ícone escolhido nos Dados do site (jubileu/padroeiro) até a data marcada; depois, o brasão
            var escolhido = s.AppIcone switch { "jubileu" => jubileuImg, "padroeiro" => padroeiroImg, _ => null };
            if (escolhido != null && Tem(s.AppIconeAte) && string.CompareOrdinal(AgendaSite.Hoje, s.AppIconeAte) > 0) escolhido = null;
            var caminho = escolhido ?? logo1;
            byte[] logo = caminho != null && arq.TryGetValue(caminho, out var b) ? b : null;
            iconeVersao = "-" + Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(logo ?? Encoding.UTF8.GetBytes(cor + fundo))).Substring(0, 8).ToLowerInvariant();
            foreach (var (tam, margem, nome) in new[] { (192, 0.10, "icone-192"), (512, 0.10, "icone-512"), (512, 0.20, "icone-mascara-512"), (180, 0.08, "icone-180") })
                arq["app/" + nome + iconeVersao + ".png"] = IconeApp(logo, tam, margem, fundo, cor);
            var man = new System.Text.Json.Nodes.JsonObject
            {
                ["name"] = s.Paroquia ?? "Paróquia",
                ["short_name"] = NomeCurtoApp(s),
                ["description"] = string.IsNullOrWhiteSpace(s.Subtitulo) ? s.Paroquia : s.Subtitulo,
                ["lang"] = "pt-BR",
                ["start_url"] = "./index.html",
                ["scope"] = "./",
                ["display"] = "standalone",
                ["background_color"] = fundo,
                ["theme_color"] = cor,
                ["icons"] = new System.Text.Json.Nodes.JsonArray(
                    new System.Text.Json.Nodes.JsonObject { ["src"] = "app/icone-192" + iconeVersao + ".png", ["sizes"] = "192x192", ["type"] = "image/png" },
                    new System.Text.Json.Nodes.JsonObject { ["src"] = "app/icone-512" + iconeVersao + ".png", ["sizes"] = "512x512", ["type"] = "image/png" },
                    new System.Text.Json.Nodes.JsonObject { ["src"] = "app/icone-mascara-512" + iconeVersao + ".png", ["sizes"] = "512x512", ["type"] = "image/png", ["purpose"] = "maskable" }),
            };
            arq["manifest.webmanifest"] = Encoding.UTF8.GetBytes(man.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
        // quadrado na cor do papel com o brasão no meio (sem brasão: a cruz na cor do tema)
        static byte[] IconeApp(byte[] logo, int tam, double margem, string fundo, string cor)
        {
            using var bmp = new Bitmap(tam, tam);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.Clear(ColorTranslator.FromHtml(fundo));
                var area = tam * (1 - 2 * margem);
                Image img = null;
                try { if (logo != null) img = Image.FromStream(new MemoryStream(logo)); } catch { img = null; }
                if (img != null)
                    using (img)
                    {
                        // imagem com fundo próprio (ex.: o logo do Jubileu, bege): o ícone todo fica dessa cor, sem "caixa"
                        if (img is Bitmap bm && bm.GetPixel(0, 0) is var c0 && c0.A == 255 && bm.GetPixel(bm.Width - 1, bm.Height - 1) == c0) g.Clear(c0);
                        var k = Math.Min(area / img.Width, area / img.Height);
                        float w = (float)(img.Width * k), h = (float)(img.Height * k);
                        g.DrawImage(img, (tam - w) / 2, (tam - h) / 2, w, h);
                    }
                else
                    using (var f = new Font("Segoe UI Symbol", (float)(area * 0.85), GraphicsUnit.Pixel))
                    using (var br = new SolidBrush(ColorTranslator.FromHtml(cor)))
                    {
                        var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                        g.DrawString("✠", f, br, new RectangleF(0, 0, tam, tam), sf);
                    }
            }
            using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); return ms.ToArray();
        }

        // ---------------------------------------------------------------- temas (editor de layout simplificado)
        public static readonly (string id, string nome)[] Temas = { ("livro", "Livro antigo (sépia)"), ("azul", "Azul"), ("verde", "Verde"), ("vinho", "Vinho"), ("moderno", "Claro e moderno"), ("jubileu", "Jubileu (vinho e ouro)") };
        static string TemaCss(SiteCfg s)
        {
            var v = s.Tema switch
            {
                "azul" => "--papel:#f2f5f9;--papel-escuro:#e1e8f1;--folha:#ffffff;--tinta:#1c2836;--tinta-suave:#4a5a6e;--rubrica:#1f4e8c;--ouro:#b8973e;--linha:#c9d6e6;",
                "verde" => "--papel:#f3f6ef;--papel-escuro:#e2eada;--folha:#ffffff;--tinta:#1e2a1b;--tinta-suave:#4c5b47;--rubrica:#2f6b3a;--ouro:#b0903c;--linha:#cfdcc4;",
                "vinho" => "--papel:#f8f1f1;--papel-escuro:#eedfe0;--folha:#fffafa;--tinta:#2b1a1d;--tinta-suave:#5e4448;--rubrica:#7a1f3d;--ouro:#b08a3e;--linha:#e0c8cc;",
                "moderno" => "--papel:#f5f5f3;--papel-escuro:#e9e9e5;--folha:#ffffff;--tinta:#222222;--tinta-suave:#555555;--rubrica:#b3261e;--ouro:#9a9a9a;--linha:#dddddd;--serifa:\"Segoe UI\",system-ui,-apple-system,Roboto,Arial,sans-serif;",
                "jubileu" => "--papel:#f6efe3;--papel-escuro:#ecdcc0;--folha:#fffaf1;--tinta:#2a1a17;--tinta-suave:#5e4741;--rubrica:#7a1f2b;--ouro:#b8862b;--linha:#e3cfa9;",
                _ => "",
            };
            if (!string.IsNullOrEmpty(s.CorDestaque)) v += "--rubrica:" + s.CorDestaque + ";";
            const string sans = "\"Segoe UI\",system-ui,-apple-system,Roboto,Arial,sans-serif";
            if (s.FonteTitulos == "moderna" || s.Tema == "moderno") v += "--titulo:" + sans + ";";
            // (24/12/2026, F3) 🎨 os tokens do Estúdio, por cima do tema
            var ap = s.Aparencia ?? new AparenciaCfg();
            if (Tem(ap.CorApoio)) v += "--ouro:" + ap.CorApoio + ";";
            if (Tem(ap.CorFundo)) v += "--papel:" + ap.CorFundo + ";";
            if (Tem(ap.CorTexto)) v += "--tinta:" + ap.CorTexto + ";";
            if (ap.FonteTexto == "moderna") v += "--serifa:" + sans + ";";
            else if (ap.FonteTexto == "classica") v += "--serifa:\"Iowan Old Style\",\"Palatino Linotype\",Palatino,\"Book Antiqua\",Georgia,\"Times New Roman\",serif;";
            if (ap.Sombra == "nenhuma") v += "--sombra:none;";
            else if (ap.Sombra == "leve") v += "--sombra:0 1px 3px rgba(0,0,0,.08);";
            else if (ap.Sombra == "forte") v += "--sombra:0 2px 6px rgba(0,0,0,.14),0 12px 28px rgba(0,0,0,.14);";
            var css = new StringBuilder("/* tema escolhido no Clara Press (Dados do site → Aparência) */\n" + (v == "" ? "" : ":root{" + v + "}\n"));
            if (ap.Sombra != "") css.Append(".pt-card,.pt-caixa,.pt-cartaz,.pt-campanha,.pt-comunidade{box-shadow:var(--sombra)}\n");
            if (ap.Cantos >= 0) css.Append($".pt-card,.pt-caixa,.pt-cartaz,.pt-campanha,.pt-comunidade,.pt-destaque,.pt-livro,.pt-banner img,.cartao,.video-inf,.pastoral-cartao,.folha{{border-radius:{ap.Cantos}px}}\n");
            if (ap.Largura > 0) css.Append($".topo,main,.portal-site main,.portal-site .topo{{max-width:{ap.Largura}px}}\n");
            if (Tem(ap.Css)) css.Append("\n/* ---- CSS avançado do Estúdio (vem por último: pode desfazer o que está acima) ---- */\n").Append(ap.Css.Trim()).Append('\n');
            return css.ToString();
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
                if (b.StartsWith("## "))
                {
                    // subtítulo na 1ª linha; se o texto continuar logo embaixo (sem linha em branco), vira parágrafo
                    sb.Append("<h2>").Append(Inline(linhas[0].Substring(3).Trim())).Append("</h2>\n");
                    var resto = linhas.Skip(1).Where(l => l.Trim() != "").ToList();
                    if (resto.Count > 0) sb.Append("<p>").Append(string.Join("<br>", resto.Select(l => Inline(l.Trim())))).Append("</p>\n");
                    continue;
                }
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
            s = Regex.Replace(s, @"\[([^\]]+)\]\((https?://[^\s\)]+)\)", "<a href=\"$2\" target=\"_blank\" rel=\"noopener\">$1</a>");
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
            void Item(string href, string nome, string id, string atual) => nav.Append($"<a href=\"{raiz}{href}\"{(atual == id ? " aria-current=\"page\"" : "")}>{H(nome)}</a>");
            var doLivro = ativo == "tempo" || ativo == "secoes" || ativo == "sobre" || ativo == "livro";
            if (s.ModeloParoquia)
            {
                // site da paróquia: Início + as áreas, na ordem do wizard; as páginas do Livro Tombo ganham um submenu
                // (24/12/2026) 🧭 Menu do site no Estúdio: nome trocado, "Mais ▾" e fora do menu (a página continua existindo)
                var atual = doLivro ? "livro" : ativo;
                Item("index.html", NomeMenu(s, "inicio"), "inicio", ativo);
                var noMenu = AreasDo(s).Where(a => !(s.MenuFora?.Contains(a) ?? false)).ToList();
                var mais = noMenu.Where(a => s.MenuMais?.Contains(a) ?? false).ToList();
                foreach (var a in noMenu.Except(mais)) Item(ArquivoArea(s, a), NomeMenu(s, a), a, atual);
                if (mais.Count > 0)
                {
                    nav.Append($"<details class=\"menu-mais\"><summary{(mais.Contains(atual) ? " aria-current=\"page\"" : "")}>Mais ▾</summary><div class=\"menu-mais-lista\">");
                    foreach (var a in mais) Item(ArquivoArea(s, a), NomeMenu(s, a), a, atual);
                    nav.Append("</div></details><script>document.addEventListener('click',e=>document.querySelectorAll('.menu-mais[open]').forEach(d=>{if(!d.contains(e.target))d.open=false}))</script>");
                }
                if (doLivro)
                {
                    var sub = new StringBuilder("<nav class=\"subnav\" aria-label=\"Livro Tombo\">");
                    void Sub(string href, string nome, string id) => sub.Append($"<a href=\"{raiz}{href}\"{(ativo == id ? " aria-current=\"page\"" : "")}>{nome}</a>");
                    Sub("livro-tombo.html", "Livro Tombo", "livro"); Sub("linha-do-tempo.html", "Linha do tempo", "tempo"); Sub("secoes.html", "Seções", "secoes"); Sub("sobre.html", "Sobre o Livro Tombo", "sobre");
                    corpo = sub.Append("</nav>\n").ToString() + corpo;
                }
            }
            else if (!TiposSite.Paroquia(s))
            {
                // (30/12/2026) 🧭 tipos novos: Início (blocos) · Diário/Histórico · Categorias · as páginas montadas · Sobre
                var atual = ativo == "tempo" ? "livro" : ativo;
                Item("index.html", "Início", "inicio", atual); Item(TiposSite.ArquivoLivro(s), TiposSite.Livro(s), "livro", atual); Item("secoes.html", TiposSite.Secoes(s), "secoes", atual);
                foreach (var p in (s.Paginas ?? new List<PaginaLivre>()).Where(p => !(s.MenuFora?.Contains("pg-" + p.Id) ?? false)))
                    Item("pagina-" + p.Id + ".html", p.Titulo, "pg-" + p.Id, atual);
                Item("sobre.html", TiposSite.NomeSobre(s), "sobre", atual);
            }
            else { Item("index.html", "Início", "inicio", ativo); Item("linha-do-tempo.html", "Linha do tempo", "tempo", ativo); Item("secoes.html", TiposSite.Secoes(s), "secoes", ativo); Item("sobre.html", TiposSite.NomeSobre(s), "sobre", ativo); }
            var par0 = TiposSite.Paroquia(s);   // (30/12/2026) 🧭 tipos novos: sem cruz, sem "Livro Tombo oficial"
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
{(s.ModeloParoquia && s.FundoLiturgico ? $"<script src=\"{raiz}liturgia.js\"></script><script src=\"{raiz}tempo-liturgico.js\"></script>" : "")}
{(logo1 != null ? $"<link rel=\"icon\" href=\"{raiz}{logo1}\" type=\"image/png\">" : $"<link rel=\"icon\" href=\"{raiz}icone.svg\" type=\"image/svg+xml\">")}
{(s.ModeloParoquia ? CabecaApp(s, raiz) : "")}
</head>
<body{(s.Portal ? " class=\"portal-site\"" : !par0 ? $" class=\"portal-site tipo-{TiposSite.De(s)}\"" : "")}>
{FaixaAoVivo(s, raiz)}<header class=""topo"">
  <a class=""marca"" href=""{raiz}index.html"">
    {(logo1 != null ? $"<img class=\"brasao\" src=\"{raiz}{logo1}\" alt=\"\">" : par0 ? "<span class=\"cruz\" aria-hidden=\"true\">✠</span>" : "")}
    <span class=""marca-txt""><span class=""livro"">{H(s.Paroquia)}</span><span class=""paroquia"">{H(s.Titulo)}</span></span>
  </a>
  <nav class=""menu"">{nav}</nav>
</header>
<main>
{corpo}
</main>
{(aoVivoAtual.Count > 0 && s.ModeloParoquia ? "<script>document.querySelectorAll('[data-ate]').forEach(e=>{if(new Date(e.dataset.ate)<new Date())e.remove()})</script>" : "")}
<footer class=""rodape"">
  {(logo1 == null && logo2 == null ? (par0 ? "<p class=\"ornamento\" aria-hidden=\"true\">❦</p>" : "") : "<p class=\"logos\">" + (logo1 != null ? $"<img src=\"{raiz}{logo1}\" alt=\"{H(s.Paroquia)}\">" : "") + (logo2 != null ? $"<img src=\"{raiz}{logo2}\" alt=\"{H(s.Logo2Texto)}\">" : "") + "</p>")}
  <p>{H(s.Paroquia)}{(string.IsNullOrWhiteSpace(s.Subtitulo) ? "" : " · " + H(s.Subtitulo))}</p>
  <p class=""miudo"">{(par0 && (!s.ModeloParoquia || doLivro) ? "Versão digital de divulgação histórica. O Livro Tombo oficial é guardado na secretaria paroquial." : "")}{(string.IsNullOrWhiteSpace(s.Contato) ? "" : " Contato: " + H(s.Contato))}</p>
  {(s.ModeloParoquia && s.FundoLiturgico ? "<p class=\"miudo tempo-lit\" hidden></p>" : "")}
  <p class=""miudo"">{(string.IsNullOrWhiteSpace(s.Rodape) ? "" : H(s.Rodape.Trim()) + " · ")}feito com o Clara Press, da série MiguelAngelus.</p>
  {(s.RodapeAtualizado ? $"<p class=\"miudo atualizado\" data-atualizado hidden></p><script src=\"{raiz}{ArqRodape}\" defer></script>" : "")}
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
    <span class=""secao"">{H(Secoes.Nome(s, e.Secao))}{(e.AConfirmar && TiposSite.Paroquia(s) ? " · <em>a confirmar</em>" : "")}</span>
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
            redesAtual = TiposSite.TemRedes(s) ? await Redes.Ler() : new List<PostRede>();   // (fase 3) tipos novos: só com a vitrine de uma conta do Mídias
            foreach (var p in redesAtual.Where(p => p.Capa != "")) { var b = await Redes.Capa(p.Capa); if (b != null) arq["redes/" + p.Capa] = b; else p.Capa = ""; }
            aoVivoAtual = s.ModeloParoquia ? await AoVivo.Ler() : new List<LiveSite>();
            infantilAtual = s.ModeloParoquia ? await InfantilSite.Ler() : new List<VideoInfantil>();
            foreach (var v in infantilAtual.Where(v => v.Capa != "")) { var b = await InfantilSite.Capa(v.Capa); if (b != null) arq["infantil/" + v.Capa] = b; else v.Capa = ""; }
            tirinhasAtual = new List<TirinhaSite>();
            if (s.ModeloParoquia)
                foreach (var t in await TirinhasSite.Ler()) { var b = await TirinhasSite.Imagem(t.Arquivo); if (b != null) { arq["tirinhas/" + t.Arquivo] = b; tirinhasAtual.Add(t); } }
            // agenda: só o que ainda não passou (no dia da geração); a varredura republica quando um evento passa
            agendaAtual = s.ModeloParoquia ? (await AgendaSite.Ler()).Where(e => string.CompareOrdinal(e.Fim, AgendaSite.Hoje) >= 0).OrderBy(e => e.Data).ThenBy(e => e.Hora).ToList() : new List<EventoSite>();
            foreach (var e in agendaAtual)
            {
                if (e.Cartaz != "") { var b = await AgendaSite.Cartaz(e.Cartaz); if (b != null) arq["agenda/" + e.Cartaz] = b; else e.Cartaz = ""; }
                Txt("agenda/" + e.Id + ".ics", Ics(s, e));
            }
            pastoraisAtual = s.ModeloParoquia ? await PastoraisSite.DoSite() : new List<PastoraisSite.Pagina>();
            // (23/12/2026, noite) portal: comunidades (MiguelAngelus), notícias da Igreja, campanhas (Secretaria) e quantos dias antes os cartazes entram
            comunidadesAtual = s.ModeloParoquia ? await Comunidades.Ler() : new ComunidadesSite();
            noticiasAtual = s.Portal ? await Noticias.Ler() : new List<NoticiaSite>();
            campanhasAtual = new List<CampanhaSite>();
            if (s.Portal)
                foreach (var k in await CampanhasSite.Ler())
                {
                    foreach (var img in new[] { k.Arte, k.Qr }.Where(x => x != "")) { var b = await CampanhasSite.Imagem(img); if (b != null) arq["campanhas/" + img] = b; else { if (img == k.Arte) k.Arte = ""; else k.Qr = ""; } }
                    campanhasAtual.Add(k);
                }
            jubileuImg = s.ModeloParoquia && Tem(s.JubileuLogo) ? await PorLogo(s.JubileuLogo) : null;
            padroeiroImg = s.ModeloParoquia && Tem(s.ImagemPadroeiro) ? await PorLogo(s.ImagemPadroeiro) : null;
            diasCartaz = s.ModeloParoquia ? (await PastoraisSite.Agenda()).DiasAvisos : 21;
            foreach (var pg in pastoraisAtual)
            {
                if (Tem(pg.P.Logo)) { var lc = await PorLogo(pg.P.Logo); pg.P.Logo = lc ?? ""; }
                foreach (var e in pg.Eventos) Txt("agenda/" + IdEventoPastoral(e) + ".ics", Ics(s, ComoEvento(e)));
            }
            // (23/12/2026) 📅 calendário para assinar: sempre que a área está ligada (mesmo vazio — quem já assinou não pode
            // ficar com o endereço quebrado), um com tudo e um por pastoral
            if (s.ModeloParoquia && (s.Areas?.Contains("calendario") ?? false))
            {
                Txt("calendario.ics", Feed(s, s.Paroquia, ItensCalendario().Select(i => i.E)));
                foreach (var pg in pastoraisAtual) Txt(FeedPastoral(pg.P), Feed(s, pg.P.Nome + " · " + s.Paroquia, pg.Eventos.Select(ComoEvento)));
            }
            Txt("tema.css", TemaCss(s));
            if (s.ModeloParoquia) AppDoSite(s, arq);
            arq[".nojekyll"] = Array.Empty<byte>();
            if (!string.IsNullOrWhiteSpace(s.Dominio)) Txt("CNAME", s.Dominio.Trim() + "\n");

            // site da paróquia (wizard): início com blocos + páginas das áreas; o início antigo vira a página do Livro Tombo
            var par = s.ModeloParoquia;
            if (par)
            {
                var qr = Tem(s.PixQr) ? await PorLogo(s.PixQr) : null;
                imagensBloco = new Dictionary<string, string>();
                foreach (var n in ImagensDosBlocos(s)) imagensBloco[n] = await PorLogo(n);
                Txt("index.html", Pagina(s, null, "", "inicio", s.Portal ? InicioPortal(s, pub, qr) : InicioParoquia(s, pub, qr)));
                // (F4) 📄 páginas montadas no Estúdio (existem mesmo fora do menu, para link)
                foreach (var p in s.Paginas ?? new List<PaginaLivre>())
                    Txt("pagina-" + p.Id + ".html", Pagina(s, p.Titulo, "", "pg-" + p.Id, PaginaLivreHtml(s, pub, qr, p), Tem(p.Resumo) ? p.Resumo : null));
                // (24/12/2026) 📰 cada matéria da paróquia tem a sua página (o cartão das Manchetes abre nela)
                foreach (var m in Materias(s))
                    Txt(ArquivoMateria(m), Pagina(s, m.Titulo, "", "inicio", PaginaMateria(m), Tem(m.Texto) ? TextoPuro(m.Texto, 160) : null));
                foreach (var a in AreasDo(s).Where(a => a != "livro" && PaginaArea.ContainsKey(a)))
                    Txt(PaginaArea[a], Pagina(s, a == "jubileu" && Tem(s.JubileuTitulo) ? s.JubileuTitulo : AreasNovasParoco.Contains(a) || a == "comunidades" || a == "pastorais" ? NomeMenu(s, a) : NomeArea(a), "", a, a == "jubileu" ? PaginaJubileu(s, pub) : PaginaDaArea(s, a, qr)));
                if (AreasDo(s).Contains("pastorais"))
                    foreach (var pg in pastoraisAtual)
                        Txt(PaginaPastoral(pg.P), Pagina(s, pg.P.Nome, "", "pastorais", PaginaDaPastoral(s, pg, pub), TextoPuro(pg.P.Sobre, 160)));
            }
            // (30/12/2026) 🧭 tipos novos (fase 2): a página inicial e as páginas montadas com blocos, no Estúdio
            var novo = !TiposSite.Paroquia(s);
            if (novo)
            {
                imagensBloco = new Dictionary<string, string>();
                foreach (var n in ImagensDosBlocos(s)) imagensBloco[n] = await PorLogo(n);
                Txt("index.html", Pagina(s, null, "", "inicio", InicioPortal(s, pub, null)));
                foreach (var p in s.Paginas ?? new List<PaginaLivre>())
                    Txt("pagina-" + p.Id + ".html", Pagina(s, p.Titulo, "", "pg-" + p.Id, PaginaLivreHtml(s, pub, null, p), Tem(p.Resumo) ? p.Resumo : null));
            }

            // início do Livro Tombo (no modelo antigo é a página inicial do site)
            var ini = new StringBuilder();
            ini.Append(par || novo
                ? $@"<section class=""capa"">
  <p class=""sobretitulo"">{H(s.Paroquia)}</p>
  <h1>{(novo ? H(TiposSite.Livro(s)) : "Livro Tombo")}</h1>
  <p class=""subtitulo"">{(novo ? H(TiposSite.IntroLinhaDoTempo(s)) : "A história da paróquia: a fundação, os padres, as obras, as festas e os acontecimentos que marcaram a comunidade.")}</p>
</section>
"
                : $@"<section class=""capa"">
  {(logo1 != null ? $"<img class=\"brasao-capa\" src=\"{logo1}\" alt=\"{H(s.Paroquia)}\">" : "")}
  <p class=""sobretitulo"">{H(s.Titulo)}</p>
  <h1>{H(s.Paroquia)}</h1>
  {(string.IsNullOrWhiteSpace(s.Subtitulo) ? "" : $"<p class=\"subtitulo\">{H(s.Subtitulo)}</p>")}
  {(logo1 != null || !TiposSite.Paroquia(s) ? "" : "<p class=\"ornamento\" aria-hidden=\"true\">✠</p>")}
</section>
");
            if (!par && !novo && !string.IsNullOrWhiteSpace(s.Apresentacao)) ini.Append($"<section class=\"apresentacao folha\">{Marcacao(s.Apresentacao)}</section>\n");
            if (ordem.Count == 0) ini.Append($"<section class=\"folha\"><p class=\"vazio\">{H(TiposSite.Vazio(s))}</p></section>\n");
            else
            {
                var recentes = pub.OrderByDescending(e => e.Publicada).Take(6).ToList();
                ini.Append($"<section><h2 class=\"faixa\">{H(TiposSite.Recentes(s))}</h2><div class=\"cartoes\">");
                foreach (var e in recentes) ini.Append(Cartao(s, e, ""));
                ini.Append("</div><p class=\"mais\"><a href=\"linha-do-tempo.html\">Ver toda a linha do tempo →</a></p></section>\n");
            }
            ini.Append($"<section><h2 class=\"faixa\">{H(TiposSite.Secoes(s))}</h2><div class=\"secoes\">");
            foreach (var sc in Secoes.Do(s))
            {
                var n = ordem.Count(e => e.Secao == sc.id);
                ini.Append($"<a class=\"secao-card\" href=\"secao/{sc.id}.html\"><span class=\"nome\">{H(sc.nome)}</span><span class=\"desc\">{H(sc.desc)}</span><span class=\"conta\">{TiposSite.Conta(s, n)}</span></a>");
            }
            ini.Append("</div></section>\n");
            if (!par && TiposSite.Paroquia(s) && (!string.IsNullOrWhiteSpace(s.Endereco) || !string.IsNullOrWhiteSpace(s.Horarios)))
            {
                ini.Append("<section><h2 class=\"faixa\">Venha nos visitar</h2><div class=\"visita folha\">");
                if (!string.IsNullOrWhiteSpace(s.Horarios)) ini.Append("<div><h3>Horários</h3><p>" + Linhas(s.Horarios) + "</p></div>");
                if (!string.IsNullOrWhiteSpace(s.Endereco)) ini.Append("<div><h3>Endereço</h3><p>" + Linhas(s.Endereco) + "</p>"
                    + $"<p><a href=\"{Mapa(s)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p></div>");
                ini.Append("</div></section>\n");
            }
            if (par) Txt("livro-tombo.html", Pagina(s, "Livro Tombo", "", "livro", ini.ToString(), "A história da paróquia"));
            else if (novo) Txt(TiposSite.ArquivoLivro(s), Pagina(s, TiposSite.Livro(s), "", "livro", ini.ToString()));
            else Txt("index.html", Pagina(s, null, "", "inicio", ini.ToString()));

            // linha do tempo: por década e ano
            var lt = new StringBuilder($"<section class=\"folha\"><h1>Linha do tempo</h1><p class=\"intro\">{H(TiposSite.IntroLinhaDoTempo(s))}</p></section>\n<section class=\"tempo\">");
            foreach (var dec in ordem.GroupBy(e => Ano(e).Length == 4 ? Ano(e).Substring(0, 3) + "0" : "?"))
            {
                lt.Append($"<h2 class=\"decada\">{(dec.Key == "?" ? "Sem data" : "Década de " + dec.Key)}</h2><ol class=\"marcos\">");
                foreach (var e in dec)
                    lt.Append($"<li{(e.Id == realce ? " class=\"realce\"" : "")}><span class=\"ano\">{H(Ano(e))}</span>{Cartao(s, e, "")}</li>");
                lt.Append("</ol>");
            }
            if (ordem.Count == 0) lt.Append($"<p class=\"vazio\">Ainda não há {TiposSite.Registro(s, 2)} publicados.</p>");
            lt.Append("</section>\n");
            Txt("linha-do-tempo.html", Pagina(s, "Linha do tempo", "", "tempo", lt.ToString()));

            // seções
            var sec = new StringBuilder($"<section class=\"folha\"><h1>{H(TiposSite.Secoes(s))}</h1></section><section><div class=\"secoes\">");
            foreach (var sc in Secoes.Do(s))
            {
                var n = ordem.Count(e => e.Secao == sc.id);
                sec.Append($"<a class=\"secao-card\" href=\"secao/{sc.id}.html\"><span class=\"nome\">{H(sc.nome)}</span><span class=\"desc\">{H(sc.desc)}</span><span class=\"conta\">{TiposSite.Conta(s, n)}</span></a>");
                var l = ordem.Where(e => e.Secao == sc.id).ToList();
                var c = new StringBuilder($"<section class=\"folha\"><p class=\"sobretitulo\">{TiposSite.Secao(s)}</p><h1>{H(sc.nome)}</h1><p class=\"intro\">{H(sc.desc)}</p></section><section><div class=\"cartoes\">");
                foreach (var e in l) c.Append(Cartao(s, e, "../"));
                c.Append("</div>");
                if (l.Count == 0) c.Append($"<p class=\"vazio\">Esta {TiposSite.Secao(s).ToLowerInvariant()} ainda está em preparo.</p>");
                c.Append("</section>");
                Txt($"secao/{sc.id}.html", Pagina(s, sc.nome, "../", "secoes", c.ToString(), sc.desc));
            }
            sec.Append("</div></section>");
            Txt("secoes.html", Pagina(s, TiposSite.Secoes(s), "", "secoes", sec.ToString()));

            // cada registro
            for (int i = 0; i < ordem.Count; i++)
            {
                var e = ordem[i];
                var c = new StringBuilder("<article class=\"registro folha\">");
                c.Append($"<p class=\"data rubrica\">{H(DataExtenso(e))}</p><h1>{H(e.Titulo)}</h1>");
                c.Append(Secoes.Visivel(s, e.Secao) ? $"<p class=\"secao\"><a href=\"../secao/{H(e.Secao)}.html\">{H(Secoes.Nome(s, e.Secao))}</a></p>"
                    : $"<p class=\"secao\">{H(Secoes.Nome(s, e.Secao))}</p>");   // seção escondida: sem link para página que não existe
                if (e.AConfirmar && TiposSite.Paroquia(s)) c.Append("<p class=\"aviso\">Registro <strong>a confirmar</strong>: as informações abaixo vêm de relatos e ainda aguardam documento.</p>");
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

            // sobre (30/12/2026: nos tipos novos, "Sobre mim" / "Sobre o projeto", com o texto de ⚙ Dados do site)
            if (!TiposSite.Paroquia(s))
            {
                var sn = new StringBuilder($"<section class=\"folha sobre-tipo\"><h1>{H(TiposSite.NomeSobre(s))}</h1>");
                if (logo1 != null) sn.Append($"<p class=\"sobre-foto\"><img src=\"{logo1}\" alt=\"{H(s.Paroquia)}\"></p>");
                sn.Append(string.IsNullOrWhiteSpace(s.Sobre) ? (string.IsNullOrWhiteSpace(s.Apresentacao) ? $"<p>{H(s.Paroquia)}</p>" : Marcacao(s.Apresentacao)) : Marcacao(s.Sobre));
                if (!string.IsNullOrWhiteSpace(s.Contato)) sn.Append($"<p class=\"miudo\">Contato: {H(s.Contato)}</p>");
                sn.Append("</section>");
                Txt("sobre.html", Pagina(s, TiposSite.NomeSobre(s), "", "sobre", sn.ToString()));
                Txt("404.html", Pagina(s, "Página não encontrada", "/", "", "<section class=\"folha\"><h1>Página não encontrada</h1><p>Esta página não existe (ou mudou de lugar). <a href=\"/index.html\">Voltar ao início</a>.</p></section>"));
                return arq;
            }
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

        // ---------------------------------------------------------------- site da paróquia: início em blocos e páginas das áreas
        public static List<string> BlocosPadrao => BlocosCatalogo.Where(b => b.pronto).Select(b => b.id).ToList();
        public static List<string> AreasPadrao => AreasCatalogo.Where(a => a.pronta && !AreasNovasParoco.Contains(a.id)).Select(a => a.id).ToList();

        static string CaixaPix(SiteCfg s)
        {
            if (!Tem(s.Pix)) return "";
            return $@"<div class=""pix""><span class=""pix-rotulo"">Chave PIX</span><code id=""chavePix"">{H(s.Pix)}</code>"
                + @"<button type=""button"" class=""copiar"" onclick=""navigator.clipboard.writeText(document.getElementById('chavePix').textContent).then(()=>{this.textContent='Copiada ✓'})"">Copiar</button>"
                + (Tem(s.PixNome) ? $"<span class=\"pix-nome\">Favorecido: <b>{H(s.PixNome)}</b></span>" : "") + "</div>";
        }

        // ---------------------------------------------------------------- Nas redes (postagens que o Clara Mídias manda)
        static readonly Dictionary<string, (string nome, string icone)> NomesRede = new Dictionary<string, (string, string)>
        { ["youtube"] = ("YouTube", "▶"), ["facebook"] = ("Facebook", "f"), ["instagram"] = ("Instagram", "◎"), ["tiktok"] = ("TikTok", "♪") };
        static string DataRede(string d)
        {
            if (!DateTime.TryParseExact(d ?? "", "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return "";
            return t.ToString("d 'de' MMMM 'de' yyyy", pt);   // data inteira: o site é estático, "ontem" ficaria errado no dia seguinte
        }
        static string CartaoRede(PostRede p)
        {
            var (nome, icone) = NomesRede.TryGetValue(p.Rede, out var n) ? n : (p.Rede, "•");
            var tipo = p.Tipo switch { "short" => " · Short", "live" => " · transmissão", "reel" => " · Reels", _ => "" };
            var tambem = string.Join(" ", OutrasRedes(p).Select(o => o.Rede));
            return $@"<a class=""post-rede rede-{H(p.Rede)}"" data-rede=""{H(p.Rede)}""{(tambem != "" ? $" data-tambem=\"{H(tambem)}\"" : "")} href=""{H(p.Link)}"" target=""_blank"" rel=""noopener"">"
                + (p.Capa != "" ? $"<span class=\"post-capa\"><img src=\"redes/{H(p.Capa)}\" alt=\"\" loading=\"lazy\"></span>" : $"<span class=\"post-capa sem\" aria-hidden=\"true\">{icone}</span>")
                + $"<span class=\"post-txt\"><span class=\"post-onde\"><b class=\"icone\">{icone}</b> {nome}{tipo} · {DataRede(p.Data)}</span>"
                + $"<span class=\"post-titulo\">{(Tem(p.Titulo) ? H(p.Titulo) : "Ver a postagem")}</span>{Tambem(p, "post-tambem")}</span></a>";
        }
        // (24/12/2026) a mesma postagem em outra rede: um link pequeno dentro do cartão (que já é um link: por isso um span
        // que abre a outra rede no clique ou no Enter, sem abrir o cartão)
        static IEnumerable<OutraRede> OutrasRedes(PostRede p) =>
            (p.Tambem ?? new List<OutraRede>()).Where(o => NomesRede.ContainsKey(o.Rede) && (o.Link ?? "").StartsWith("https://"));
        static string Tambem(PostRede p, string classe) => string.Concat(OutrasRedes(p).Select(o =>
            $"<span class=\"{classe} tambem-{o.Rede}\" role=\"link\" tabindex=\"0\" data-href=\"{H(o.Link)}\" title=\"Abrir no {NomesRede[o.Rede].nome}\""
            + " onclick=\"event.preventDefault();event.stopPropagation();window.open(this.dataset.href,'_blank','noopener')\""
            + " onkeydown=\"if(event.key==='Enter'){event.preventDefault();event.stopPropagation();window.open(this.dataset.href,'_blank','noopener')}\">"
            + $"também no <b class=\"icone\">{NomesRede[o.Rede].icone}</b> {NomesRede[o.Rede].nome} →</span>"));

        // ---------------------------------------------------------------- Infantil (vídeos do Studio, publicados pelo Mídias)
        // o site não chama o YouTube até a pessoa clicar: mostra a miniatura guardada e, no clique, troca pelo vídeo
        // (youtube-nocookie, o modo de privacidade reforçada; o vídeo é "feito para crianças", sem comentários)
        // tirinha: a imagem já vem pronta do Studio; o texto alternativo descreve os quadros (leitores de tela)
        static string CartaoTirinha(TirinhaSite t, bool grande, bool noInicio)
        {
            var dia = DateTime.TryParse(t.Data, out var d) ? d.ToString("d 'de' MMMM", new System.Globalization.CultureInfo("pt-BR")) : t.Data;
            var hoje = t.Data == DateTime.Today.ToString("yyyy-MM-dd");
            return $"<figure class=\"tirinha{(grande ? " grande" : "")}\"><a href=\"tirinhas/{H(t.Arquivo)}\" target=\"_blank\" rel=\"noopener\"><img src=\"tirinhas/{H(t.Arquivo)}\" alt=\"{H(t.Alt)}\" loading=\"lazy\"></a>"
                + $"<figcaption><b>{H(t.Santo)}</b>{(Tem(t.Titulo) ? "<i class=\"tirinha-titulo\">" + H(t.Titulo) + "</i>" : "")}<span>{(hoje ? "Hoje, " : "")}{H(dia)}</span></figcaption></figure>";
        }

        static string CartaoInfantil(VideoInfantil v) =>
            $"<article class=\"video-inf\"><button type=\"button\" class=\"video-inf-capa\" data-yt=\"{H(v.Id)}\" title=\"Assistir: {H(v.Titulo)}\" onclick=\"const f=document.createElement('iframe');f.src='https://www.youtube-nocookie.com/embed/'+this.dataset.yt+'?autoplay=1';f.allow='autoplay; encrypted-media; picture-in-picture';f.allowFullscreen=true;f.title=this.title;this.replaceWith(f)\">"
            + (v.Capa != "" ? $"<img src=\"infantil/{H(v.Capa)}\" alt=\"\" loading=\"lazy\">" : "") + "<span class=\"video-inf-play\" aria-hidden=\"true\">▶</span></button>"
            + $"<div class=\"video-inf-txt\"><h3>{H(v.Titulo)}</h3>" + (Tem(v.Descricao) ? $"<p>{H(v.Descricao)}</p>" : "") + "</div></article>";

        // ---------------------------------------------------------------- Ao vivo (lives do Cast; as já feitas vêm do Clara Mídias)
        static IEnumerable<PostRede> Gravadas() => redesAtual.Where(p => p.Rede == "youtube" && p.Tipo == "live");
        // até quando o aviso vale no navegador de quem visita (o site é estático): início + horas
        static string Ate(LiveSite l, int horas) =>
            (DateTime.TryParseExact(l.Inicio, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t : DateTime.Now).AddHours(horas).ToString("yyyy-MM-ddTHH:mm");
        static string QuandoLive(LiveSite l)
        {
            if (!DateTime.TryParseExact(l.Inicio, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t)) return "";
            var d = t.ToString("dddd, d 'de' MMMM", pt); return char.ToUpper(d[0]) + d.Substring(1) + " · " + HoraTxt(t.ToString("HH:mm"));
        }
        static string FaixaAoVivo(SiteCfg s, string raiz)
        {
            if (!s.ModeloParoquia || !((s.Areas?.Contains("aovivo") ?? false) || (s.Inicio?.Contains("aovivo") ?? false))) return "";
            var l = aoVivoAtual.FirstOrDefault(x => x.Estado == "aovivo"); if (l == null) return "";
            return $"<a class=\"faixa-aovivo\" href=\"{H(l.Link)}\" target=\"_blank\" rel=\"noopener\" data-ate=\"{Ate(l, 4)}\"><b>● Ao vivo agora</b> {H(l.Titulo)} <span>Assistir →</span></a>\n";
        }

        // ---------------------------------------------------------------- Agenda (eventos da Secretaria)
        static DateTime Dia(string iso) => DateTime.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);
        static string HoraTxt(string h)   // (25/12/2026) "7h" e "8h30", não "07h" e "08h30"
        {
            if (string.IsNullOrEmpty(h)) return "";
            var x = h.Replace(":", "h").Replace("h00", "h");
            return x.Length > 1 && x[0] == '0' && char.IsDigit(x[1]) ? x.Substring(1) : x;
        }
        public static string QuandoEvento(EventoSite e)
        {
            var d = Dia(e.Data); string Curta(DateTime x) => x.ToString("d 'de' MMMM", pt);
            var horario = e.Hora != "" ? " · " + HoraTxt(e.Hora) + (e.HoraFim != "" && string.CompareOrdinal(e.HoraFim, e.Hora) > 0 ? " às " + HoraTxt(e.HoraFim) : "") : "";
            if (e.Fim != e.Data)
            {
                var f = Dia(e.Fim);
                // (25/12/2026) dois dias seguidos: "24 e 25 de dezembro"; mais dias com o mesmo horário: "de 24 a 28 de dezembro, todos os dias"
                // (antes "Todos os dias, de 24 a 25 de dezembro", estranho para dois dias)
                var doisDias = (f - d).TotalDays == 1;
                var periodo = doisDias
                    ? (d.Month == f.Month ? $"{d.Day} e {Curta(f)}" : $"{Curta(d)} e {Curta(f)}")
                    : (d.Month == f.Month ? $"de {d.Day} a {Curta(f)}" : $"de {Curta(d)} a {Curta(f)}");
                var txt = periodo + (e.Diario && !doisDias ? ", todos os dias" : "") + horario;
                return char.ToUpper(txt[0]) + txt.Substring(1);
            }
            var dia = d.ToString("dddd, d 'de' MMMM", pt);
            return char.ToUpper(dia[0]) + dia.Substring(1) + horario;
        }
        // ---------------------------------------------------------------- Pastorais (texto da Pascom + calendário da Secretaria)
        static string PaginaPastoral(PastoralSite p) => "pastoral-" + p.Id + ".html";
        static string IdEventoPastoral(EventoPastoral e) => "p-" + Repos.ShaGit(Encoding.UTF8.GetBytes(e.Pastoral + "|" + e.Ini + "|" + e.Hora + "|" + e.Titulo)).Substring(0, 12);
        static EventoSite ComoEvento(EventoPastoral e) => new EventoSite { Id = IdEventoPastoral(e), Titulo = e.Titulo, Data = e.Ini, DataFim = e.Fim, Hora = e.Hora, Local = e.Local };
        static string NomeComIcone(PastoralSite p) => (Tem(p.Icone) ? H(p.Icone) + " " : "") + H(p.Nome);
        static string CartaoPastoral(PastoraisSite.Pagina pg)
        {
            var p = pg.P; var prox = pg.Eventos.FirstOrDefault();
            return $"<a class=\"pastoral-cartao\" href=\"{PaginaPastoral(p)}\">"
                + (Tem(p.Logo) ? $"<img src=\"{H(p.Logo)}\" alt=\"\" loading=\"lazy\">" : $"<span class=\"pastoral-icone\" aria-hidden=\"true\">{(Tem(p.Icone) ? H(p.Icone) : "⛪")}</span>")
                + $"<span class=\"pastoral-txt\"><b>{H(p.Nome)}</b>"
                + (Tem(p.Sobre) ? $"<span>{H(TextoPuro(p.Sobre, 120))}</span>" : "")
                + (prox != null ? $"<span class=\"pastoral-prox\">Próximo: {H(prox.Titulo)} · {H(QuandoEvento(ComoEvento(prox)))}</span>" : "")
                + "</span></a>";
        }
        static string PaginaDaPastoral(SiteCfg s, PastoraisSite.Pagina pg, List<Entrada> pub)
        {
            var p = pg.P; var c = new StringBuilder();
            c.Append("<section class=\"folha pastoral-topo\">");
            if (Tem(p.Logo)) c.Append($"<img class=\"pastoral-logo\" src=\"{H(p.Logo)}\" alt=\"Logo: {H(p.Nome)}\">");
            c.Append($"<div><p class=\"sobretitulo\"><a href=\"pastorais.html\">Pastorais</a></p><h1>{NomeComIcone(p)}</h1></div></section>");
            c.Append("<section><div class=\"folha pastoral-corpo\">");
            if (Tem(p.Sobre)) c.Append($"<div><h2>Quem somos</h2>{Paragrafos(p.Sobre)}</div>");
            if (Tem(p.Encontros)) c.Append($"<div><h2>Encontros</h2><p>{Linhas(p.Encontros)}</p></div>");
            if (Tem(p.Participar)) c.Append($"<div><h2>Como participar</h2>{Paragrafos(p.Participar)}</div>");
            c.Append($"<div><h2>Contato</h2><p>{(Tem(p.Contato) ? Linhas(p.Contato) : "Procure a secretaria da paróquia" + (Tem(s.Secretaria) ? ":<br>" + Linhas(s.Secretaria) : "."))}</p></div>");
            c.Append("</div></section>");
            if (pg.Eventos.Count > 0)
            {
                c.Append("<section><h2 class=\"faixa\">Próximos encontros e eventos</h2><div class=\"eventos\">");
                foreach (var e in pg.Eventos) c.Append(CartaoEvento(ComoEvento(e)));
                c.Append("</div>");
                if (s.Areas?.Contains("calendario") ?? false) c.Append(BotoesAssinar(FeedPastoral(p), "Assinar os encontros desta pastoral"));
                c.Append("</section>");
            }
            // registros do Livro Tombo sobre ela (seção "Pastorais e movimentos" que citam o nome)
            var hist = pub.Where(e => e.Secao == "pastorais" && Cita(e, p.Nome)).OrderByDescending(e => e.Publicada).Take(6).ToList();
            if (hist.Count > 0)
            {
                c.Append("<section><h2 class=\"faixa\">Na história da paróquia</h2><div class=\"cartoes\">");
                foreach (var e in hist) c.Append(Cartao(s, e, ""));
                c.Append("</div></section>");
            }
            return c.ToString();
        }
        static string Paragrafos(string t) => string.Concat((t ?? "").Replace("\r", "").Split("\n\n").Where(x => x.Trim() != "").Select(x => $"<p>{Linhas(x)}</p>"));
        static bool Cita(Entrada e, string nome)
        {
            string N(string x) => new string((x ?? "").Normalize(NormalizationForm.FormD).Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
            var n = N(nome).Replace("pastoral da ", "").Replace("pastoral do ", "").Replace("pastoral ", "").Trim();
            return n.Length >= 3 && (N(e.Titulo).Contains(n) || N(e.Texto).Contains(n));
        }

        // ---------------------------------------------------------------- 📅 Calendário (23/12/2026, pedido do Marcio de 12/12)
        // Nada é digitado duas vezes: junta a Agenda (🎉 eventos da Secretaria) e os encontros aprovados das pastorais
        // (calendário do portal). Site estático: o que passou some no navegador de quem visita (data-fim / data-dia).
        sealed class ItemCal { public EventoSite E; public string Grupo = "paroquia", NomeGrupo = "Paróquia", Icone = "", Pagina = ""; }
        static string FeedPastoral(PastoralSite p) => "agenda/pastoral-" + p.Id + ".ics";
        static List<ItemCal> ItensCalendario()
        {
            var l = agendaAtual.Select(e => new ItemCal { E = e }).ToList();
            foreach (var pg in pastoraisAtual)
                foreach (var e in pg.Eventos)
                    l.Add(new ItemCal { E = ComoEvento(e), Grupo = pg.P.Id, NomeGrupo = pg.P.Nome, Icone = pg.P.Icone ?? "", Pagina = PaginaPastoral(pg.P) });
            return l.Where(i => string.CompareOrdinal(i.E.Fim, AgendaSite.Hoje) >= 0).OrderBy(i => i.E.Data).ThenBy(i => i.E.Hora).ThenBy(i => i.E.Titulo, StringComparer.Ordinal).ToList();
        }
        // uma cor por grupo (a paróquia primeiro, depois as pastorais em ordem alfabética), 8 cores que se repetem
        static List<ItemCal> GruposCal(List<ItemCal> itens) => itens.GroupBy(i => i.Grupo).Select(g => g.First())
            .OrderBy(i => i.Grupo == "paroquia" ? 0 : 1).ThenBy(i => i.NomeGrupo, StringComparer.Create(pt, true)).ToList();
        static Dictionary<string, int> CoresCal(List<ItemCal> itens) => GruposCal(itens).Select((g, n) => (g.Grupo, n)).ToDictionary(x => x.Grupo, x => x.n % 8);
        static IEnumerable<DateTime> DiasDo(EventoSite e)
        {
            var d = Dia(e.Data); var f = Dia(e.Fim);
            if (f < d || (f - d).Days > 62) f = d;
            for (; d <= f; d = d.AddDays(1)) yield return d;
        }
        static string HoraCurta(string h) => TimeSpan.TryParse(h, out var t) ? t.Hours + "h" + (t.Minutes > 0 ? t.Minutes.ToString("00") : "") : "";
        static string ItemCalendario(ItemCal i, int cor, bool comPaginas, DateTime primeiro)
        {
            var e = i.E;
            var tag = i.Grupo == "paroquia" ? "<span class=\"cal-tag\">Paróquia</span>"
                : comPaginas ? $"<a class=\"cal-tag\" href=\"{H(i.Pagina)}\">{(Tem(i.Icone) ? H(i.Icone) : "⛪")} {H(i.NomeGrupo)}</a>"
                : $"<span class=\"cal-tag\">{(Tem(i.Icone) ? H(i.Icone) : "⛪")} {H(i.NomeGrupo)}</span>";
            return $"<li class=\"cal-item cor-{cor}\" id=\"c-{H(e.Id)}\" data-grupo=\"{H(i.Grupo)}\" data-fim=\"{H(e.Fim)}\">"
                + $"<span class=\"evento-dia\" aria-hidden=\"true\"><b>{primeiro.Day}</b>{H(primeiro.ToString("MMM", pt).TrimEnd('.'))}</span>"
                + $"<div><h3>{H(e.Titulo)}</h3><p class=\"evento-quando\">{H(QuandoEvento(e))}</p>"
                + (e.Local != "" ? $"<p class=\"evento-local\">📍 {H(e.Local)}</p>" : "")
                + (DescExtra(e) ? $"<p class=\"evento-desc\">{H(e.Descricao)}</p>" : "")
                + $"<p class=\"cal-acoes\">{tag}"
                + (e.Cartaz != "" ? $"<a href=\"agenda/{H(e.Cartaz)}\" target=\"_blank\" rel=\"noopener\">Ver o cartaz</a>" : "")
                + $"<a href=\"agenda/{H(e.Id)}.ics\" download>＋ Salvar na minha agenda</a></p></div></li>";
        }
        // tira do navegador o que já passou (a página só é refeita quando a agenda muda)
        const string ScriptPassou = "<script>(()=>{const h=new Date(),p=n=>String(n).padStart(2,'0'),hoje=h.getFullYear()+'-'+p(h.getMonth()+1)+'-'+p(h.getDate());"
            + "document.querySelectorAll('.cal-item').forEach(e=>{if(e.dataset.fim<hoje)e.remove()});"
            + "document.querySelectorAll('td[data-dia]').forEach(t=>{if(t.dataset.dia<hoje){t.classList.add('passou');t.querySelectorAll('.cal-ev').forEach(e=>e.remove())}else if(t.dataset.dia===hoje)t.classList.add('hoje')});"
            + "document.querySelectorAll('.cal-mes').forEach(m=>{if(m.dataset.mes<hoje.slice(0,7))m.remove()})})()</script>";
        // assinar = o celular volta a ler o arquivo sozinho (webcal:// no iPhone/Outlook; "Do URL" no Google Agenda)
        static string BotoesAssinar(string ics, string rotulo) =>
            $"<div class=\"cal-assinar\"><a class=\"botao assinar-cal\" href=\"{H(ics)}\">📅 {H(rotulo)}</a>"
            + $"<a class=\"assinar-google\" href=\"{H(ics)}\" target=\"_blank\" rel=\"noopener\">No Google Agenda</a><a href=\"{H(ics)}\" download>Baixar (.ics)</a>"
            + "<details><summary>Como funciona?</summary><p>Assinando, os eventos aparecem na agenda do seu celular e <b>se atualizam sozinhos</b> quando a paróquia muda alguma coisa. "
            + "No iPhone, toque no botão e confirme <b>Assinar</b>. No Android, toque em <b>No Google Agenda</b> (com a conta Google do celular) e confirme. "
            + "Para parar, apague a agenda nas configurações do aplicativo de agenda.</p></details>"
            + "<script>(()=>{if(!/^https?:$/.test(location.protocol))return;document.querySelectorAll('.cal-assinar a.assinar-cal,.cal-assinar a.assinar-google').forEach(a=>{"
            + "const w='webcal://'+location.host+new URL(a.getAttribute('href'),location.href).pathname;"
            + "a.href=a.classList.contains('assinar-google')?'https://calendar.google.com/calendar/render?cid='+encodeURIComponent(w):w})})()</script></div>";
        static string PaginaCalendario(SiteCfg s, List<string> areas)
        {
            var itens = ItensCalendario(); var cor = CoresCal(itens); var grupos = GruposCal(itens);
            var comPaginas = areas.Contains("pastorais"); var hoje = Dia(AgendaSite.Hoje);
            var c = new StringBuilder("<section class=\"folha\"><h1>Calendário</h1><p class=\"intro\">Os eventos da paróquia e os encontros das pastorais, mês a mês. "
                + "Toque num dia para ver os detalhes e salvar no celular — ou assine o calendário inteiro.</p>");
            c.Append(BotoesAssinar("calendario.ics", "Assinar o calendário da paróquia")).Append("</section>");
            if (grupos.Count > 1)
            {
                c.Append("<nav class=\"subnav filtro-cal\" aria-label=\"Mostrar no calendário\"><a href=\"#\" data-filtro=\"\" aria-current=\"true\">Tudo</a>");
                foreach (var g in grupos)
                    c.Append($"<a href=\"#\" data-filtro=\"{H(g.Grupo)}\" class=\"cor-{cor[g.Grupo]}\">{(g.Grupo != "paroquia" && Tem(g.Icone) ? H(g.Icone) + " " : "")}{H(g.NomeGrupo)}</a>");
                c.Append("</nav>");
            }
            var porDia = new SortedDictionary<DateTime, List<ItemCal>>();
            foreach (var i in itens)
                foreach (var d in DiasDo(i.E).Where(d => d >= hoje))
                { if (!porDia.TryGetValue(d, out var l)) porDia[d] = l = new List<ItemCal>(); l.Add(i); }
            var meses = porDia.Keys.Select(d => new DateTime(d.Year, d.Month, 1)).Distinct().Take(6).ToList();
            if (meses.Count == 0) c.Append("<section class=\"folha\"><p>Nenhum evento marcado por enquanto.</p></section>");
            var dias = new[] { ("D", "domingo"), ("S", "segunda"), ("T", "terça"), ("Q", "quarta"), ("Q", "quinta"), ("S", "sexta"), ("S", "sábado") };
            foreach (var m in meses)
            {
                var nome = m.ToString("MMMM 'de' yyyy", pt); nome = char.ToUpper(nome[0]) + nome.Substring(1);
                c.Append($"<section class=\"cal-mes\" data-mes=\"{m:yyyy-MM}\"><h2 class=\"faixa\">{H(nome)}</h2><div class=\"folha cal-folha\"><table class=\"cal-grade\"><caption class=\"so-leitor\">{H(nome)}</caption><thead><tr>");
                foreach (var (a, n) in dias) c.Append($"<th scope=\"col\"><abbr title=\"{n}\">{a}</abbr></th>");
                c.Append("</tr></thead><tbody><tr>");
                for (int k = 0; k < (int)m.DayOfWeek; k++) c.Append("<td class=\"fora\"></td>");
                for (var d = m; d.Month == m.Month; d = d.AddDays(1))
                {
                    if (d.DayOfWeek == DayOfWeek.Sunday && d.Day > 1) c.Append("</tr><tr>");
                    porDia.TryGetValue(d, out var l);
                    c.Append($"<td data-dia=\"{d:yyyy-MM-dd}\"{(l != null ? " class=\"tem\"" : "")}><span class=\"cal-num\">{d.Day}</span>");
                    if (l != null)
                        foreach (var i in l)
                            c.Append($"<a class=\"cal-ev cor-{cor[i.Grupo]}\" data-grupo=\"{H(i.Grupo)}\" href=\"#c-{H(i.E.Id)}\" title=\"{H(i.E.Titulo)}\">{(i.E.Hora != "" ? "<b>" + HoraCurta(i.E.Hora) + "</b> " : "")}{H(i.E.Titulo)}</a>");
                    c.Append("</td>");
                }
                var resto = (7 - ((int)m.DayOfWeek + DateTime.DaysInMonth(m.Year, m.Month)) % 7) % 7;
                for (int k = 0; k < resto; k++) c.Append("<td class=\"fora\"></td>");
                c.Append("</tr></tbody></table></div><ol class=\"cal-lista\">");
                // cada evento aparece uma vez, no mês do primeiro dia que ainda vem
                foreach (var i in itens)
                {
                    var pri = DiasDo(i.E).FirstOrDefault(d => d >= hoje);
                    if (pri != default && pri.Year == m.Year && pri.Month == m.Month) c.Append(ItemCalendario(i, cor[i.Grupo], comPaginas, pri));
                }
                c.Append("</ol></section>");
            }
            c.Append(ScriptPassou);
            if (grupos.Count > 1)
                c.Append("<script>(()=>{const f=document.querySelectorAll('.filtro-cal a');f.forEach(a=>a.addEventListener('click',ev=>{ev.preventDefault();const g=a.dataset.filtro;"
                    + "f.forEach(b=>b.toggleAttribute('aria-current',b===a));document.querySelectorAll('.cal-ev,.cal-item').forEach(e=>e.hidden=!!g&&e.dataset.grupo!==g);"
                    + "document.querySelectorAll('.cal-mes').forEach(m=>m.hidden=!m.querySelector('.cal-item:not([hidden])'))}))})()</script>");
            return c.ToString();
        }
        // bloco do início: as duas próximas semanas, agenda e pastorais juntas
        static string BlocoProximosDias(List<string> areas)
        {
            var itens = ItensCalendario(); var cor = CoresCal(itens); var hoje = Dia(AgendaSite.Hoje);
            var prox = itens.Where(i => Dia(i.E.Data) <= hoje.AddDays(14)).Take(6).ToList();
            if (prox.Count == 0) return "";
            var c = new StringBuilder("<section><h2 class=\"faixa\">Próximos dias</h2><ol class=\"cal-lista curta\">");
            foreach (var i in prox) c.Append(ItemCalendario(i, cor[i.Grupo], areas.Contains("pastorais"), DiasDo(i.E).FirstOrDefault(d => d >= hoje) is var p && p != default ? p : Dia(i.E.Data)));
            c.Append("</ol>");
            if (areas.Contains("calendario")) c.Append("<p class=\"mais\"><a href=\"calendario.html\">Ver o calendário completo →</a></p>");
            return c.Append(ScriptPassou).Append("</section>\n").ToString();
        }

        // a descrição só aparece se disser algo além do título (na Secretaria muita gente repete o título)
        static bool DescExtra(EventoSite e) => e.Descricao.Trim() != "" && !string.Equals(e.Descricao.Trim().TrimEnd('.'), e.Titulo.Trim().TrimEnd('.'), StringComparison.CurrentCultureIgnoreCase);
        static string CartaoEvento(EventoSite e)
        {
            var d = Dia(e.Data);
            return "<article class=\"evento\">"
                + (e.Cartaz != "" ? $"<img class=\"evento-cartaz\" src=\"agenda/{H(e.Cartaz)}\" alt=\"Cartaz: {H(e.Titulo)}\" loading=\"lazy\">"
                    : $"<span class=\"evento-dia\" aria-hidden=\"true\"><b>{d.Day}</b>{H(d.ToString("MMM", pt).TrimEnd('.'))}</span>")
                + $"<div class=\"evento-txt\"><h3>{H(e.Titulo)}</h3><p class=\"evento-quando\">{H(QuandoEvento(e))}</p>"
                + (e.Local != "" ? $"<p class=\"evento-local\">📍 {H(e.Local)}</p>" : "")
                + (DescExtra(e) ? $"<p class=\"evento-desc\">{H(e.Descricao)}</p>" : "")
                + $"<a class=\"evento-salvar\" href=\"agenda/{H(e.Id)}.ics\" download>＋ Salvar na minha agenda</a></div></article>";
        }
        // arquivo .ics (o mesmo evento que vai no QR do telão): horário local, sem fuso — o celular usa o dele
        static string IcsEsc(string t) => (t ?? "").Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\r", "").Replace("\n", "\\n");
        static string Ics(SiteCfg s, EventoSite e) => string.Join("\r\n", new[] { "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Clara Press//Agenda da paroquia//PT" }.Concat(VEvento(s, e)).Append("END:VCALENDAR")) + "\r\n";
        // (23/12/2026) calendário para ASSINAR (webcal / Google Agenda "Do URL"): o celular volta a ler sozinho e pega o que mudou
        static string Feed(SiteCfg s, string nome, IEnumerable<EventoSite> eventos) => string.Join("\r\n",
            new[] { "BEGIN:VCALENDAR", "VERSION:2.0", "PRODID:-//Clara Press//Calendario da paroquia//PT", "CALSCALE:GREGORIAN", "METHOD:PUBLISH",
                "X-WR-CALNAME:" + IcsEsc(nome), "X-WR-TIMEZONE:America/Sao_Paulo", "REFRESH-INTERVAL;VALUE=DURATION:PT6H", "X-PUBLISHED-TTL:PT6H" }
            .Concat(eventos.SelectMany(e => VEvento(s, e))).Append("END:VCALENDAR")) + "\r\n";
        static List<string> VEvento(SiteCfg s, EventoSite e)
        {
            string Esc(string t) => IcsEsc(t);
            string Dt(string iso, string h) => iso.Replace("-", "") + (h != "" ? "T" + h.Replace(":", "") + "00" : "");
            var l = new List<string> { "BEGIN:VEVENT",
                "UID:" + e.Id + "@clara-press", "DTSTAMP:" + e.Data.Replace("-", "") + "T000000Z"   /* fixo: o arquivo só muda se o evento mudar */, "SUMMARY:" + Esc(e.Titulo) };
            if (e.Hora != "")
            {
                var ini = Dia(e.Data).Add(TimeSpan.Parse(e.Hora));
                DateTime fim = e.Diario ? (e.HoraFim != "" && string.CompareOrdinal(e.HoraFim, e.Hora) > 0 ? Dia(e.Data).Add(TimeSpan.Parse(e.HoraFim)) : ini.AddHours(1))
                    : e.DataFim != "" && e.HoraFim != "" ? Dia(e.Fim).Add(TimeSpan.Parse(e.HoraFim)) : e.HoraFim != "" && string.CompareOrdinal(e.HoraFim, e.Hora) > 0 ? Dia(e.Data).Add(TimeSpan.Parse(e.HoraFim)) : ini.AddHours(2);
                l.Add("DTSTART:" + ini.ToString("yyyyMMdd'T'HHmm'00'")); l.Add("DTEND:" + fim.ToString("yyyyMMdd'T'HHmm'00'"));
            }
            else { l.Add("DTSTART;VALUE=DATE:" + Dt(e.Data, "")); l.Add("DTEND;VALUE=DATE:" + Dia(e.Diario ? e.Data : e.Fim).AddDays(1).ToString("yyyyMMdd")); }
            if (e.Diario) l.Add("RRULE:FREQ=DAILY;COUNT=" + ((Dia(e.Fim) - Dia(e.Data)).Days + 1));
            if (e.Local != "") l.Add("LOCATION:" + Esc(e.Local));
            var desc = string.Join(" ", new[] { e.Diario ? QuandoEvento(e) + "." : "", e.Descricao != "" ? e.Descricao : s.Paroquia }.Where(x => !string.IsNullOrWhiteSpace(x)));
            if (desc != "") l.Add("DESCRIPTION:" + Esc(desc));
            l.Add("END:VEVENT");
            return l;
        }

        static string InicioParoquia(SiteCfg s, List<Entrada> pub, string qr)
        {
            var areas = AreasDo(s);
            var c = new StringBuilder($@"<section class=""capa"">
  {(logo1 != null ? $"<img class=\"brasao-capa\" src=\"{logo1}\" alt=\"{H(s.Paroquia)}\">" : "")}
  {(Tem(s.Titulo) ? $"<p class=\"sobretitulo\">{H(s.Titulo)}</p>" : "")}
  <h1>{H(s.Paroquia)}</h1>
  {(Tem(s.Subtitulo) ? $"<p class=\"subtitulo\">{H(s.Subtitulo)}</p>" : "")}
  {(logo1 != null ? "" : "<p class=\"ornamento\" aria-hidden=\"true\">✠</p>")}
</section>
");
            var blocos = s.Inicio != null && s.Inicio.Count > 0 ? s.Inicio : BlocosPadrao;
            foreach (var b in blocos)
                switch (b)
                {
                    case "jubileu":
                        c.Append(FaixaJubileu(s, AreasDo(s)));
                        break;
                    case "padroeiro":
                        c.Append(CaixaPadroeiro(s, false));
                        break;
                    case "apresentacao":
                        if (Tem(s.Apresentacao)) c.Append($"<section class=\"apresentacao folha\">{Marcacao(s.Apresentacao)}</section>\n");
                        break;
                    case "horarios":
                        if (!Tem(s.Horarios) && !Tem(s.Secretaria)) break;
                        c.Append("<section><h2 class=\"faixa\">Horários</h2><div class=\"visita folha\">");
                        if (Tem(s.Horarios)) c.Append($"<div><h3>Missas e celebrações</h3><p>{Linhas(s.Horarios)}</p></div>");
                        if (Tem(s.Secretaria)) c.Append($"<div><h3>Secretaria</h3><p>{Linhas(s.Secretaria)}</p></div>");
                        c.Append("</div>");
                        if (areas.Contains("horarios")) c.Append("<p class=\"mais\"><a href=\"horarios.html\">Todos os horários →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "livro":
                        var rec = pub.OrderByDescending(e => e.Publicada).Take(3).ToList();
                        if (rec.Count == 0) break;
                        c.Append("<section><h2 class=\"faixa\">Do Livro Tombo</h2><div class=\"cartoes\">");
                        foreach (var e in rec) c.Append(Cartao(s, e, ""));
                        c.Append("</div><p class=\"mais\"><a href=\"livro-tombo.html\">Conheça a história da paróquia →</a></p></section>\n");
                        break;
                    case "dizimo":
                        if (!Tem(s.Pix) && !Tem(s.DizimoTexto)) break;
                        c.Append("<section><h2 class=\"faixa\">Dízimo e ofertas</h2><div class=\"folha dizimo\">");
                        if (Tem(s.DizimoTexto)) c.Append($"<p>{H(TextoPuro(s.DizimoTexto, 220))}</p>");
                        c.Append(CaixaPix(s));
                        if (areas.Contains("dizimo")) c.Append("<p class=\"mais\"><a href=\"dizimo.html\">Saiba mais →</a></p>");
                        c.Append("</div></section>\n");
                        break;
                    case "pastorais":
                        {
                            var prox = pastoraisAtual.SelectMany(pg => pg.Eventos.Select(e => (pg, e))).OrderBy(x => x.e.Ini).ThenBy(x => x.e.Hora).Take(4).ToList();
                            if (prox.Count == 0 && pastoraisAtual.Count == 0) break;
                            c.Append("<section><h2 class=\"faixa\">Pastorais</h2>");
                            if (prox.Count > 0)
                            {
                                c.Append("<div class=\"eventos\">");
                                foreach (var (pg, e) in prox) { var ev = ComoEvento(e); if (!Cita(new Entrada { Titulo = e.Titulo }, pg.P.Nome)) ev.Titulo = e.Titulo + " · " + pg.P.Nome; c.Append(CartaoEvento(ev)); }
                                c.Append("</div>");
                            }
                            else
                            {
                                c.Append("<div class=\"pastorais\">");
                                foreach (var pg in pastoraisAtual.Take(6)) c.Append(CartaoPastoral(pg));
                                c.Append("</div>");
                            }
                            if (areas.Contains("pastorais")) c.Append("<p class=\"mais\"><a href=\"pastorais.html\">Conheça as pastorais e participe →</a></p>");
                            c.Append("</section>\n");
                            break;
                        }
                    case "semana":
                        c.Append(BlocoProximosDias(areas));
                        break;
                    case "agenda":
                        if (agendaAtual.Count == 0) break;
                        c.Append("<section><h2 class=\"faixa\">Agenda</h2><div class=\"eventos\">");
                        foreach (var e in agendaAtual.Take(4)) c.Append(CartaoEvento(e));
                        c.Append("</div>");
                        if (areas.Contains("agenda")) c.Append("<p class=\"mais\"><a href=\"agenda.html\">Ver a agenda completa →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "infantil":
                        if (infantilAtual.Count == 0 && tirinhasAtual.Count == 0) break;
                        c.Append("<section><h2 class=\"faixa\">Infantil</h2><div class=\"inf-inicio\">");
                        if (tirinhasAtual.Count > 0) c.Append(CartaoTirinha(tirinhasAtual[0], true, true));
                        if (infantilAtual.Count > 0) c.Append("<div class=\"videos-inf um\">" + CartaoInfantil(infantilAtual[0]) + "</div>");
                        c.Append("</div>");
                        if (areas.Contains("infantil")) c.Append("<p class=\"mais\"><a href=\"infantil.html\">Mais tirinhas e vídeos para as crianças →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "aovivo":
                        {
                            var noAr = aoVivoAtual.FirstOrDefault(l => l.Estado == "aovivo");
                            var prox = aoVivoAtual.Where(l => l.Estado == "agendada").OrderBy(l => l.Inicio).FirstOrDefault();
                            var ult = Gravadas().FirstOrDefault();
                            if (noAr == null && prox == null && ult == null) break;
                            c.Append("<section><h2 class=\"faixa\">Ao vivo</h2><div class=\"aovivo folha\">");
                            if (noAr != null) c.Append($"<div class=\"aovivo-agora\" data-ate=\"{Ate(noAr, 4)}\"><span class=\"aovivo-selo\">● Ao vivo agora</span><h3>{H(noAr.Titulo)}</h3><a class=\"botao\" href=\"{H(noAr.Link)}\" target=\"_blank\" rel=\"noopener\">Assistir agora</a></div>");
                            if (prox != null) c.Append($"<div class=\"aovivo-prox\" data-ate=\"{Ate(prox, 3)}\">{CapaLive(prox)}<span class=\"aovivo-rotulo\">Próxima transmissão</span><h3>{H(prox.Titulo)}</h3><p>{H(QuandoLive(prox))}</p><a href=\"{H(prox.Link)}\" target=\"_blank\" rel=\"noopener\">Lembrar no YouTube →</a></div>");
                            if (noAr == null && prox == null && ult != null) c.Append("<div class=\"aovivo-ult\"><span class=\"aovivo-rotulo\">Última transmissão</span><div class=\"posts-rede\">" + CartaoRede(ult) + "</div></div>");
                            c.Append("</div>");
                            if (areas.Contains("aovivo")) c.Append("<p class=\"mais\"><a href=\"ao-vivo.html\">Todas as transmissões →</a></p>");
                            c.Append("</section>\n");
                            break;
                        }
                    case "redes":
                        if (redesAtual.Count == 0) break;
                        c.Append("<section><h2 class=\"faixa\">Nas redes</h2><div class=\"posts-rede\">");
                        foreach (var p in redesAtual.Take(6)) c.Append(CartaoRede(p));
                        c.Append("</div>");
                        if (areas.Contains("redes")) c.Append("<p class=\"mais\"><a href=\"redes.html\">Ver todas as postagens →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "visita":
                        if (!Tem(s.Endereco)) break;
                        c.Append("<section><h2 class=\"faixa\">Venha nos visitar</h2><div class=\"visita folha\">");
                        c.Append($"<div><h3>Endereço</h3><p>{Linhas(s.Endereco)}</p><p><a href=\"{Mapa(s)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p></div>");
                        if (Tem(s.Contato)) c.Append($"<div><h3>Contato</h3><p>{Linhas(s.Contato)}</p></div>");
                        c.Append("</div></section>\n");
                        break;
                }
            return c.ToString();
        }

        static string PaginaDaArea(SiteCfg s, string area, string qr)
        {
            var c = new StringBuilder();
            switch (area)
            {
                case "comunidades":
                    return PaginaComunidades(s);
                case "missas": return PaginaMissas(s);
                case "paroquia": return PaginaParoquia(s);
                case "social": return PaginaSocial(s);
                case "horarios":
                    c.Append("<section class=\"folha\"><h1>Horários</h1></section><section><div class=\"visita folha\">");
                    if (Tem(s.Horarios)) c.Append($"<div><h3>Missas e celebrações</h3><p>{Linhas(s.Horarios)}</p></div>");
                    if (Tem(s.Secretaria)) c.Append($"<div><h3>Secretaria</h3><p>{Linhas(s.Secretaria)}</p></div>");
                    c.Append("</div></section>");
                    break;
                case "sacramentos":
                    c.Append($"<article class=\"folha area-texto\"><h1>Sacramentos</h1><div class=\"texto\">{Marcacao(s.Sacramentos)}</div></article>");
                    break;
                case "dizimo":
                    c.Append("<article class=\"folha area-texto dizimo\"><h1>Dízimo e ofertas</h1>");
                    if (Tem(s.DizimoTexto)) c.Append($"<div class=\"texto\">{Marcacao(s.DizimoTexto)}</div>");
                    c.Append(CaixaPix(s));
                    if (qr != null) c.Append($"<figure class=\"pix-qr\"><img src=\"{qr}\" alt=\"QR Code PIX da paróquia\"><figcaption>Aponte a câmera do app do banco</figcaption></figure>");
                    c.Append("<p class=\"miudo\">O site não recebe pagamentos: a oferta vai direto para a conta da paróquia, pelo app do seu banco. Confira o nome do favorecido antes de confirmar.</p></article>");
                    break;
                case "redes":
                    {
                        var redes = redesAtual.Select(p => p.Rede).Concat(redesAtual.SelectMany(p => OutrasRedes(p).Select(o => o.Rede))).Distinct().ToList();
                        c.Append("<section class=\"folha\"><h1>Nas redes</h1><p class=\"intro\">O que a paróquia tem publicado no YouTube, no Instagram e no Facebook" + (redes.Contains("tiktok") ? " (e no TikTok)" : "") + ". Clique para abrir a postagem.</p></section>");
                        c.Append("<section>");
                        if (redes.Count > 1)
                        {
                            c.Append("<nav class=\"subnav filtro-redes\" aria-label=\"Filtrar por rede\"><a href=\"#\" data-filtro=\"\" aria-current=\"page\">Todas</a>");
                            foreach (var r in NomesRede.Keys.Where(redes.Contains)) c.Append($"<a href=\"#\" data-filtro=\"{r}\">{NomesRede[r].nome}</a>");
                            c.Append("</nav>");
                        }
                        c.Append("<div class=\"posts-rede\">");
                        foreach (var p in redesAtual) c.Append(CartaoRede(p));
                        c.Append("</div></section>");
                        if (redes.Count > 1)
                            c.Append(@"<script>document.querySelectorAll('.filtro-redes a').forEach(a=>a.addEventListener('click',e=>{e.preventDefault();const f=a.dataset.filtro;document.querySelectorAll('.filtro-redes a').forEach(b=>b.toggleAttribute('aria-current',b===a));document.querySelectorAll('.post-rede').forEach(p=>p.hidden=!!f&&p.dataset.rede!==f&&!(p.dataset.tambem||'').split(' ').includes(f));}));</script>");
                        break;
                    }
                case "infantil":
                    c.Append("<section class=\"folha\"><h1>Infantil</h1><p class=\"intro\">Histórias da fé com os personagens da paróquia, para assistir com as crianças.</p></section>");
                    if (tirinhasAtual.Count > 0)
                    {
                        c.Append("<section><h2 class=\"faixa\">Tirinha do santo do dia</h2>" + CartaoTirinha(tirinhasAtual[0], true, false) + "</section>");
                        if (tirinhasAtual.Count > 1)
                        {
                            c.Append("<section><h2 class=\"faixa\">Tirinhas anteriores</h2><div class=\"tirinhas\">");
                            foreach (var t in tirinhasAtual.Skip(1)) c.Append(CartaoTirinha(t, false, false));
                            c.Append("</div></section>");
                        }
                    }
                    if (infantilAtual.Count > 0)
                    {
                        c.Append("<section>" + (tirinhasAtual.Count > 0 ? "<h2 class=\"faixa\">Vídeos</h2>" : "") + "<div class=\"videos-inf\">");
                        foreach (var v in infantilAtual) c.Append(CartaoInfantil(v));
                        c.Append("</div></section>");
                    }
                    break;
                case "aovivo":
                    {
                        c.Append("<section class=\"folha\"><h1>Ao vivo</h1><p class=\"intro\">As Missas e celebrações transmitidas pelo canal da paróquia no YouTube.</p></section>");
                        var noAr = aoVivoAtual.FirstOrDefault(l => l.Estado == "aovivo");
                        if (noAr != null)
                            c.Append($"<section class=\"aovivo-video\" data-ate=\"{Ate(noAr, 4)}\"><h2 class=\"faixa\">● Ao vivo agora</h2><div class=\"video-16x9\"><iframe src=\"https://www.youtube-nocookie.com/embed/{H(noAr.Id)}\" title=\"{H(noAr.Titulo)}\" allow=\"autoplay; encrypted-media; picture-in-picture\" allowfullscreen loading=\"lazy\"></iframe></div><p class=\"mais\"><a href=\"{H(noAr.Link)}\" target=\"_blank\" rel=\"noopener\">{H(noAr.Titulo)} — abrir no YouTube →</a></p></section>");
                        var ag = aoVivoAtual.Where(l => l.Estado == "agendada").OrderBy(l => l.Inicio).ToList();
                        if (ag.Count > 0)
                        {
                            c.Append("<section><h2 class=\"faixa\">Próximas transmissões</h2><div class=\"aovivo folha\">");
                            foreach (var l in ag) c.Append($"<div class=\"aovivo-prox\" data-ate=\"{Ate(l, 3)}\">{CapaLive(l)}<h3>{H(l.Titulo)}</h3><p>{H(QuandoLive(l))}</p><a href=\"{H(l.Link)}\" target=\"_blank\" rel=\"noopener\">Lembrar no YouTube →</a></div>");
                            c.Append("</div></section>");
                        }
                        var grav = Gravadas().Take(12).ToList();
                        if (grav.Count > 0)
                        {
                            c.Append("<section><h2 class=\"faixa\">Transmissões anteriores</h2><div class=\"posts-rede\">");
                            foreach (var p in grav) c.Append(CartaoRede(p));
                            c.Append("</div></section>");
                        }
                        break;
                    }
                case "pastorais":
                    c.Append($"<section class=\"folha\"><h1>{H(NomeMenu(s, "pastorais"))}</h1><p class=\"intro\">Os grupos que servem a comunidade. Toque numa pastoral para saber quando se reúne e como participar.</p></section>");
                    c.Append("<section><div class=\"pastorais\">");
                    foreach (var pg in pastoraisAtual) c.Append(CartaoPastoral(pg));
                    c.Append("</div>");
                    if (AreasDo(s).Contains("calendario")) c.Append("<p class=\"mais\"><a href=\"calendario.html\">📅 Todos os encontros no calendário →</a></p>");
                    c.Append("</section>");
                    break;
                case "calendario":
                    c.Append(PaginaCalendario(s, AreasDo(s)));
                    break;
                case "agenda":
                    c.Append("<section class=\"folha\"><h1>Agenda</h1><p class=\"intro\">Os próximos eventos da paróquia. Toque em <b>Salvar na minha agenda</b> para guardar no celular.</p>"
                        + (AreasDo(s).Contains("calendario") ? "<p><a href=\"calendario.html\">📅 Ver no calendário, junto com os encontros das pastorais →</a></p>" : "") + "</section>");
                    foreach (var g in agendaAtual.GroupBy(e => e.Data.Substring(0, 7)))
                    {
                        var mes = DateTime.ParseExact(g.Key + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture).ToString("MMMM 'de' yyyy", pt);
                        c.Append($"<section><h2 class=\"faixa\">{H(char.ToUpper(mes[0]) + mes.Substring(1))}</h2><div class=\"eventos\">");
                        foreach (var e in g) c.Append(CartaoEvento(e));
                        c.Append("</div></section>");
                    }
                    break;
                case "contato":
                    c.Append("<section class=\"folha\"><h1>Contato e endereço</h1></section><section><div class=\"visita folha\">");
                    if (Tem(s.Endereco)) c.Append($"<div><h3>Endereço</h3><p>{Linhas(s.Endereco)}</p><p><a href=\"{Mapa(s)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p></div>");
                    if (Tem(s.Secretaria)) c.Append($"<div><h3>Secretaria</h3><p>{Linhas(s.Secretaria)}</p></div>");
                    if (Tem(s.Contato)) c.Append($"<div><h3>Contato</h3><p>{Linhas(s.Contato)}</p></div>");
                    c.Append("</div></section>");
                    break;
            }
            return c.ToString();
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
        // site != null: prévia do wizard, com os dados ainda não salvos
        public static async Task<string> Previa(Entrada rascunho, SiteCfg site = null, string pagina = null, string epoca = null)
        {
            // (F4) a prévia de um layout de época ("" = o normal, mesmo que alguma época esteja valendo hoje)
            if (epoca != null) epocaForcada.Value = epoca;
            var s = site ?? await Entradas.LerSite();
            var (pub, _) = await Entradas.Todas();
            if (rascunho != null)
            {
                if (string.IsNullOrEmpty(rascunho.Id)) rascunho.Id = "previa-" + (Entradas.Slug(rascunho.Titulo) is string sl && sl != "" ? sl : "registro");
                pub = pub.Where(e => e.Id != rascunho.Id).Append(rascunho).ToList();
            }
            // (24/12/2026) prévia do 🏠 Estúdio: blocos marcados para clicar (só nesta chamada: AsyncLocal não vaza para o site publicado)
            if (site != null && rascunho == null) marcarBlocos.Value = true;
            var arq = await Gerar(s, pub, MidiaPadrao, rascunho?.Id);
            if (Directory.Exists(PastaPrevia)) Directory.Delete(PastaPrevia, true);
            foreach (var a in arq)
            {
                var c = Path.Combine(PastaPrevia, a.Key.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(c)); File.WriteAllBytes(c, a.Value);
            }
            if (rascunho == null && !string.IsNullOrEmpty(pagina) && arq.ContainsKey("pagina-" + pagina + ".html")) return "pagina-" + pagina + ".html";
            return rascunho == null ? "index.html" : $"registro/{rascunho.Id}.html";
        }

        // (24/12/2026) a capa da transmissão agendada (a miniatura que o YouTube já mostra na página da live), clicável, com o ▶;
        // se a imagem não carregar, ela some sozinha e fica só o texto
        static string CapaLive(LiveSite l) => System.Text.RegularExpressions.Regex.IsMatch(l.Id ?? "", "^[A-Za-z0-9_-]{11}$")
            ? $"<a class=\"live-capa\" href=\"{H(l.Link)}\" target=\"_blank\" rel=\"noopener\" aria-hidden=\"true\" tabindex=\"-1\"><img src=\"https://i.ytimg.com/vi/{l.Id}/hqdefault.jpg\" alt=\"\" loading=\"lazy\" onerror=\"this.parentNode.remove()\"><span class=\"pt-play\">▶</span></a>"
            : "";
        public static string ArqManchetes => Path.Combine(Program.PastaSite, "manchetes-no-ar.txt");
        // (31/12/2026) automatico = a varredura publicou sozinha (o registro diz "automático" em vez do nome de quem está logado)
        public static async Task PublicarSite(Action<string> andamento, string mensagem, bool automatico = false)
        {
            try
            {
                andamento?.Invoke("montando as páginas…");
                var s = await Entradas.LerSite();
                var (pub, _) = await Entradas.Todas();
                var arq = await Gerar(s, pub, MidiaPadrao);
                andamento?.Invoke("enviando para o site…");
                var mud = new Dictionary<string, byte[]>(arq);
                var noAr = await Repos.Site.Listar();
                foreach (var k in noAr.Keys)
                    if (!arq.ContainsKey(k) && k != "LEIA-ME.md" && k != "README.md" && k != ArqRodape) mud[k] = null;   // o que saiu do site
                // (31/12/2026) 🕘 "Site atualizado em…" no rodapé: o atualizado.js só muda quando alguma página mudou de verdade
                // (senão toda varredura viraria uma publicação só por causa da hora)
                bool algoMudou = mud.Any(m => m.Value == null || !(noAr.TryGetValue(m.Key, out var sha) && sha == Repos.ShaGit(m.Value)));
                if (s.RodapeAtualizado) { if (algoMudou || !noAr.ContainsKey(ArqRodape)) mud[ArqRodape] = Atualizacoes.ArquivoRodape(DateTime.Now); }
                else if (noAr.ContainsKey(ArqRodape)) mud[ArqRodape] = null;
                var mudou = await Repos.Site.Gravar(mud, mensagem, Equipe.Logado?.Nome ?? "Clara Press");
                // (24/12/2026) as matérias que estão nas Manchetes neste site no ar: quando o dia muda e uma entra ou sai, a varredura atualiza
                try { File.WriteAllText(ArqManchetes, ChaveManchetes(s)); } catch { }
                if (mudou) await Atualizacoes.Registrar(mensagem, automatico);
                andamento?.Invoke(mudou ? "site atualizado — em cerca de 1 minuto aparece no endereço" : "o site já estava igual");
            }
            catch (Exception e)
            {
                await Atualizacoes.Registrar(mensagem, automatico, e);
                throw;
            }
        }
        public const string ArqRodape = "atualizado.js";
    }
}
