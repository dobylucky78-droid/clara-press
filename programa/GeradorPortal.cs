// (23/12/2026, noite) 📰 Página inicial em PORTAL, como os sites de notícias (g1, Metrópoles, Vatican News), a pedido do Marcio:
//  - manchete: a postagem mais nova das redes sociais (o carro-chefe) — ou a Missa, enquanto estiver no ar — com mais duas ao lado
//    e um cartão de destaque (próxima transmissão ou a campanha aberta);
//  - coluna principal: mais postagens (com o nome da rede em cima, como "editoria"), campanhas com a arte, eventos com o cartaz
//    (entram N dias antes, os mesmos dos 📢 avisos automáticos da Secretaria, e saem quando o evento passa), pastorais, infantil,
//    o Livro Tombo em destaque (quando estiver pronto) e as Notícias da Igreja (só manchete e link para o site de origem);
//  - coluna lateral: próximas celebrações nas comunidades (agenda do MiguelAngelus), agenda, comunidades com endereço, dízimo.
// No celular vira uma coluna só (manchete, redes, lateral…). O que não tem conteúdo não aparece.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MiguelAngelusPress
{
    static partial class Gerador
    {
        static ComunidadesSite comunidadesAtual = new ComunidadesSite();
        static List<NoticiaSite> noticiasAtual = new List<NoticiaSite>();
        static List<CampanhaSite> campanhasAtual = new List<CampanhaSite>();
        static int diasCartaz = 21;

        // eventos com cartaz que já estão "na época": de N dias antes até o fim
        static List<EventoSite> CartazesDaVez() => agendaAtual
            .Where(e => e.Cartaz != "" && (Dia(e.Data) - Dia(AgendaSite.Hoje)).TotalDays <= diasCartaz).ToList();

        static LocalSite LocalDe(string id) => comunidadesAtual.Locais.FirstOrDefault(l => l.Id == id);
        static string NomeLocal(LocalSite l) => l == null ? "" : (l.Tipo == "Outro" || l.Tipo == "" ? "" : l.Tipo + " ") + l.Nome;
        static string MapaDe(LocalSite l) => "https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(l.Endereco != "" ? l.Endereco : l.Nome);

        static string DiaMes(string mmdd) { var d = DateTime.ParseExact("2000-" + mmdd, "yyyy-MM-dd", CultureInfo.InvariantCulture); return (d.Day == 1 ? "1º" : d.Day.ToString()) + " de " + d.ToString("MMMM", pt); }
        static string Chapeu(string texto, string classe = "") => $"<span class=\"pt-chapeu {classe}\">{H(texto)}</span>";

        // ---------------------------------------------------------------- peças
        static string MancheteRede(PostRede p, bool grande)
        {
            var (nome, icone) = NomesRede.TryGetValue(p.Rede, out var n) ? n : (p.Rede, "•");
            var tipo = p.Tipo switch { "short" => " · Short", "live" => " · transmissão", "reel" => " · Reels", _ => "" };
            return $"<a class=\"pt-card {(grande ? "pt-grande" : "pt-medio")} rede-{H(p.Rede)}\" href=\"{H(p.Link)}\" target=\"_blank\" rel=\"noopener\">"
                + (p.Destaque ? "<span class=\"pt-selo-destaque\">⭐ Mais curtidas</span>" : "")   // (23/12, noite) marcada pelo Clara Mídias, sem números
                + (p.Capa != "" ? ImgManchete("redes/" + p.Capa, grande, true) : $"<span class=\"pt-img sem\" aria-hidden=\"true\">{icone}</span>")
                + $"<span class=\"pt-txt\">{Chapeu(icone + " " + nome + tipo, "rede-" + p.Rede)}<span class=\"pt-titulo\">{(Tem(p.Titulo) ? H(p.Titulo) : "Ver a postagem")}</span><span class=\"pt-data\">{DataRede(p.Data)}</span>{Tambem(p, "pt-tambem")}</span></a>";
        }

        // (24/12/2026) na manchete grande a imagem aparece inteira (posts do Instagram/Facebook são em pé ou quadrados e eram
        // cortados em cima e embaixo): a própria imagem, desfocada, preenche as sobras. (25/12) YouTube também: a manchete estica até a altura das colunas do lado e a capa não pode cortar.
        static string ImgManchete(string src, bool grande, bool inteira) =>
            grande && inteira
                ? $"<span class=\"pt-img inteira\"><img class=\"pt-fundo\" src=\"{H(src)}\" alt=\"\" aria-hidden=\"true\" loading=\"eager\"><img src=\"{H(src)}\" alt=\"\" loading=\"eager\"></span>"
                : $"<span class=\"pt-img\"><img src=\"{H(src)}\" alt=\"\" loading=\"{(grande ? "eager" : "lazy")}\"></span>";
        // (24/12/2026) tirinha deitada, estilo gibi: recorta os quadros da imagem em pé que o Studio manda
        // (largura 1080; cabeçalho 176; quadros de 1044×810 com margem 18) e põe lado a lado, com cortes tortos
        const double TirW = 1080, TirCab = 176, TirQW = 1044, TirQH = 810, TirM = 18, TirRod = 60;
        static string TirinhaDeitada(TirinhaSite t, bool temPagina)
        {
            int n = Math.Max(1, System.Text.RegularExpressions.Regex.Matches(t.Alt ?? "", @"Quadro \d+:").Count);
            if (n > 4) n = 4;
            double altura = TirCab + n * TirQH + (n + 1) * TirM + TirRod;
            string P(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
            var src = "tirinhas/" + H(t.Arquivo);
            var sb = new StringBuilder("<section class=\"pt-secao gibi\" aria-label=\"Tirinha do santo do dia\">");
            sb.Append($"<div class=\"gibi-topo\"><span class=\"gibi-selo\">Tirinha do dia</span><span class=\"gibi-santo\">{H(t.Santo)}</span>{(Tem(t.Titulo) ? $"<span class=\"gibi-titulo\">{H(t.Titulo)}</span>" : "")}</div>");
            // a imagem inteira (celular, leitor de tela) e os quadros deitados (tela larga; decorativos — o texto está no alt)
            sb.Append($"<a class=\"gibi-empe\" href=\"{src}\" target=\"_blank\" rel=\"noopener\"><img src=\"{src}\" alt=\"{H(t.Alt)}\" loading=\"lazy\"></a>");
            sb.Append($"<div class=\"gibi-quadros q{n}\" aria-hidden=\"true\">");
            for (int i = 0; i < n; i++)
            {
                double y = TirCab + TirM + i * (TirQH + TirM);
                sb.Append($"<a class=\"gibi-q gibi-q{i + 1}\" href=\"{src}\" target=\"_blank\" rel=\"noopener\" tabindex=\"-1\">"
                    // (25/12/2026) recorte como fundo do quadro (antes <img> solta e deslocada: no Chrome/Edge do computador da Pascom,
                    // com o filtro de sombra e o clip-path, os quadros saíam em branco). Posição em %: y / (altura da imagem − altura do quadro)
                    + $"<span class=\"gibi-recorte\" style=\"background-image:url('{src}');background-size:{P(TirW / TirQW * 100)}% auto;background-position:50% {P(y / (altura - TirQH) * 100)}%\"></span></a>");
            }
            sb.Append("</div>");
            if (temPagina) sb.Append("<p class=\"mais\"><a href=\"infantil.html\">Mais tirinhas e vídeos para as crianças →</a></p>");
            // (25/12/2026) clicar num quadrinho amplia a tirinha inteira na própria página (sem JavaScript, o link abre a imagem)
            sb.Append($"<dialog class=\"gibi-zoom\" aria-label=\"Tirinha ampliada\"><button type=\"button\" class=\"gibi-fechar\" aria-label=\"Fechar\">✕</button><img src=\"{src}\" alt=\"{H(t.Alt)}\" loading=\"lazy\"></dialog>");
            sb.Append("<script>(()=>{const s=document.currentScript.parentNode,d=s.querySelector('.gibi-zoom');if(!d||!d.showModal)return;"
                + "s.querySelectorAll('.gibi-q').forEach(a=>a.addEventListener('click',e=>{e.preventDefault();d.showModal();d.scrollTop=0}));"
                + "d.addEventListener('click',e=>{if(e.target===d||e.target.closest('.gibi-fechar'))d.close()})})()</script>");
            return sb.Append("</section>\n").ToString();
        }
        static string CartaoCampanha(CampanhaSite c, bool grande)
        {
            var pct = Math.Max(0, Math.Min(100, c.Pct));
            var sb = new StringBuilder($"<article class=\"pt-campanha{(grande ? " grande" : "")}{(c.Agradecimento ? " obrigado" : "")}\">");
            if (c.Arte != "") sb.Append($"<a class=\"pt-campanha-arte\" href=\"campanhas/{H(c.Arte)}\" target=\"_blank\" rel=\"noopener\"><img src=\"campanhas/{H(c.Arte)}\" alt=\"Arte da campanha: {H(c.Titulo)}\" loading=\"lazy\"></a>");
            sb.Append($"<div class=\"pt-campanha-txt\">{Chapeu(c.Agradecimento ? "💝 Obrigado!" : "💝 Campanha")}<h3>{H(c.Titulo)}</h3>");
            if (Tem(c.Descricao)) sb.Append($"<p>{H(grande ? c.Descricao : TextoPuro(c.Descricao, 160))}</p>");
            if (c.Pct > 0 || c.Valores != "")
                sb.Append($"<div class=\"pt-barra\" role=\"progressbar\" aria-valuemin=\"0\" aria-valuemax=\"100\" aria-valuenow=\"{(int)pct}\"><span style=\"width:{pct.ToString("0.#", CultureInfo.InvariantCulture)}%\"></span></div>"
                    + $"<p class=\"pt-andamento\"><b>{(c.Pct > 0 && c.Pct < 1 ? "<1" : Math.Floor(c.Pct).ToString(CultureInfo.InvariantCulture))}%</b>{(c.Valores != "" ? " · " + H(c.Valores) : "")}</p>");
            if (!c.Agradecimento && (c.Chave != "" || c.Qr != ""))
            {
                var idc = "pix-" + c.Id;
                sb.Append("<div class=\"pt-campanha-pix\">");
                if (c.Qr != "") sb.Append($"<img class=\"pt-qr\" src=\"campanhas/{H(c.Qr)}\" alt=\"QR code do Pix da campanha\" loading=\"lazy\">");
                if (c.Chave != "") sb.Append($"<div><span class=\"pix-rotulo\">Pix da campanha</span><code id=\"{H(idc)}\">{H(c.Chave)}</code>"
                    + $"<button type=\"button\" class=\"copiar\" onclick=\"navigator.clipboard.writeText(document.getElementById('{H(idc)}').textContent).then(()=>{{this.textContent='Copiada ✓'}})\">Copiar</button></div>");
                sb.Append("</div>");
            }
            return sb.Append("</div></article>").ToString();
        }

        static string CartazEvento(EventoSite e) =>
            $"<article class=\"pt-cartaz\"><a href=\"agenda/{H(e.Cartaz)}\" target=\"_blank\" rel=\"noopener\"><img src=\"agenda/{H(e.Cartaz)}\" alt=\"Cartaz: {H(e.Titulo)}\" loading=\"lazy\"></a>"
            + $"<div class=\"pt-cartaz-txt\">{Chapeu("🎉 " + QuandoEvento(e))}<h3>{H(e.Titulo)}</h3>"
            + (e.Local != "" ? $"<p class=\"evento-local\">📍 {H(e.Local)}</p>" : "")
            + $"<a class=\"evento-salvar\" href=\"agenda/{H(e.Id)}.ics\" download>＋ Salvar na minha agenda</a></div></article>";

        static string ItemNoticia(NoticiaSite n)
        {
            var quando = DateTime.TryParseExact(n.Data, "yyyy-MM-ddTHH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToString("dd/MM/yyyy HH:mm") : "";
            return $"<li><a href=\"{H(n.Link)}\" target=\"_blank\" rel=\"noopener\">{Chapeu(Noticias.NomeFonte(n.Fonte), "fonte-" + n.Fonte)}<span class=\"pt-titulo\">{H(n.Titulo)}</span>"
                + (quando != "" ? $"<span class=\"pt-data\">{quando}</span>" : "") + "</a></li>";
        }

        // as próximas celebrações (2 dias com celebração, até 10), canceladas riscadas
        static string ProximasCelebracoes(int dias, int max, bool comLink)
        {
            var hoje = AgendaSite.Hoje;
            var prox = comunidadesAtual.Proximas.Where(o => string.CompareOrdinal(o.Data, hoje) >= 0).ToList();
            var diasCom = prox.Select(o => o.Data).Distinct().Take(dias).ToHashSet();
            var lista = prox.Where(o => diasCom.Contains(o.Data)).Take(max).ToList();
            if (lista.Count == 0) return "";
            var sb = new StringBuilder("<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">⛪ Próximas celebrações</h2>");
            foreach (var g in lista.GroupBy(o => o.Data))
            {
                var d = Dia(g.Key); var rot = g.Key == hoje ? "Hoje" : g.Key == Dia(hoje).AddDays(1).ToString("yyyy-MM-dd") ? "Amanhã" : d.ToString("dddd", pt);
                sb.Append($"<h3 class=\"pt-dia\" data-dia=\"{g.Key}\">{H(char.ToUpper(rot[0]) + rot.Substring(1))}, {d.ToString("d 'de' MMMM", pt)}</h3><ul class=\"pt-celeb\">");
                foreach (var o in g)
                {
                    var l = LocalDe(o.LocalId);
                    sb.Append($"<li{(o.Cancelada ? " class=\"cancelada\"" : "")}><b>{HoraTxt(o.Hora)}</b> <span>{H(Comunidades.NomeTipo(o.Tipo))}{(l != null ? " · " + H(l.Nome) : "")}"
                        + (o.Cancelada ? " <em>(não haverá)</em>" : o.Mudou ? " <em>(horário ou local diferente)</em>" : "") + "</span></li>");
                }
                sb.Append("</ul>");
            }
            if (comLink) sb.Append("<p class=\"mais\"><a href=\"comunidades.html\">Todos os horários →</a></p>");
            // o que já passou some no navegador de quem visita (o site é estático)
            sb.Append("<script>(()=>{const h=new Date(),p=n=>String(n).padStart(2,'0'),hoje=h.getFullYear()+'-'+p(h.getMonth()+1)+'-'+p(h.getDate());document.querySelectorAll('.pt-dia[data-dia]').forEach(e=>{if(e.dataset.dia<hoje){const u=e.nextElementSibling;if(u)u.remove();e.remove()}})})()</script>");
            return sb.Append("</section>").ToString();
        }

        static string CaixaComunidades(bool comLink)
        {
            if (comunidadesAtual.Locais.Count == 0) return "";
            var sb = new StringBuilder("<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">📍 Nossas comunidades</h2><ul class=\"pt-locais\">");
            foreach (var l in comunidadesAtual.Locais)
                sb.Append($"<li style=\"--cor-local:{(l.Cor != "" ? l.Cor : "var(--rubrica)")}\"><b>{H(NomeLocal(l))}</b>"
                    + (l.Endereco != "" ? $"<span>{H(l.Endereco)}</span><a href=\"{MapaDe(l)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a>" : "") + "</li>");
            sb.Append("</ul>");
            if (comLink) sb.Append("<p class=\"mais\"><a href=\"comunidades.html\">Horários de cada comunidade →</a></p>");
            return sb.Append("</section>").ToString();
        }

        // (24/12/2026) 🏠 Estúdio do site. Fase 1: cada bloco do portal com um lugar de fábrica numa das 4 partes da página.
        // Fase 2: a página é uma pilha de LINHAS; cada linha tem um molde de colunas e cada coluna, os seus blocos (com ajustes).
        public static readonly (string id, string nome)[] ZonasPortal =
        {
            ("topo", "Faixa de cima (largura toda)"), ("principal", "Coluna principal"), ("lado", "Coluna do lado"), ("baixo", "Faixa de baixo (largura toda)"),
        };
        public static readonly (string id, string nome, string zona, string desc)[] BlocosPortal =
        {
            ("manchetes", "📰 Manchetes", "topo", "As postagens mais novas das redes, a missa ao vivo e o destaque (próxima transmissão, campanha ou evento). Sem postagens, o texto de apresentação"),
            ("jubileu", "🎉 Faixa do Jubileu", "topo", "Selo, contagem regressiva e o próximo evento do jubileu"),
            ("tirinha", "📰 Tirinha do dia", "topo", "A tirinha do santo do dia, deitada como gibi (no celular, em pé)"),
            ("redes", "📱 Nas redes da paróquia", "principal", "Uma faixa por rede que desliza para o lado (Clara Mídias)"),
            ("campanhas", "💝 Campanhas", "principal", "As campanhas da Secretaria, com Pix e QR"),
            ("eventos", "🎉 Vem aí na paróquia", "principal", "Os cartazes dos próximos eventos (Secretaria)"),
            ("pastorais", "🤝 Pastorais e movimentos", "principal", "As pastorais com o próximo encontro"),
            ("infantil", "🧸 Para as crianças", "principal", "Os vídeos mais novos dos personagens (Clara Studio)"),
            ("livro", "📜 Livro Tombo em destaque", "principal", "Os registros mais novos (só com \"O Livro Tombo está pronto\" marcado no 🪄 Montar o site)"),
            ("noticias", "🌍 Notícias da Igreja", "principal", "Manchetes dos sites católicos escolhidos"),
            ("padroeiro", "✠ Padroeiro", "lado", "A imagem e o nome do padroeiro, com a festa"),
            ("celebracoes", "⛪ Próximas celebrações", "lado", "As missas e celebrações dos próximos dias (agenda do MiguelAngelus)"),
            ("agenda", "🗓 Agenda", "lado", "Os próximos eventos sem cartaz"),
            ("comunidades", "📍 Nossas comunidades", "lado", "A Matriz e as capelas, com o mapa"),
            ("visita", "📍 Venha nos visitar", "lado", "O endereço com mapa (quando não há comunidades na agenda do MA)"),
            ("horarios", "🕒 Horários", "lado", "O texto dos horários (quando não há horários na agenda do MA)"),
            ("dizimo", "🙏 Dízimo e ofertas", "lado", "Texto curto, QR e a chave Pix"),
            ("secretaria", "🏛 Secretaria paroquial", "lado", "Atendimento e contato"),
        };
        // os ajustes que cada bloco aceita: título trocável, quantidade (padrão, máximo, o que conta) e variantes ("" = a de fábrica)
        public static readonly Dictionary<string, (bool titulo, int qtd, int max, string conta, string[] variantes)> OpcoesBloco = new Dictionary<string, (bool, int, int, string, string[])>
        {
            ["manchetes"] = (false, 0, 0, "", new string[0]),
            ["jubileu"] = (false, 0, 0, "", new string[0]),
            ["tirinha"] = (false, 0, 0, "", new string[0]),
            ["redes"] = (true, Redes.PorRede, Redes.PorRede, "postagens de cada rede", new[] { "=Uma faixa por rede", "misturado=Uma faixa só, as redes misturadas" }),
            ["campanhas"] = (true, 0, 0, "", new string[0]),
            ["eventos"] = (true, 6, 12, "cartazes", new[] { "=Grade", "faixa=Faixa que desliza" }),
            ["pastorais"] = (true, 8, 20, "pastorais", new[] { "=Grade", "faixa=Faixa que desliza" }),
            ["infantil"] = (true, 1, 4, "vídeos", new string[0]),
            ["livro"] = (true, 3, 12, "registros", new[] { "=Grade", "faixa=Faixa que desliza" }),
            ["noticias"] = (true, 8, 20, "manchetes", new string[0]),
            ["padroeiro"] = (false, 0, 0, "", new string[0]),
            ["celebracoes"] = (true, 2, 7, "dias", new string[0]),
            ["agenda"] = (true, 5, 15, "eventos", new string[0]),
            ["comunidades"] = (true, 0, 0, "", new string[0]),
            ["visita"] = (true, 0, 0, "", new string[0]),
            ["horarios"] = (true, 0, 0, "", new string[0]),
            ["dizimo"] = (true, 0, 0, "", new string[0]),
            ["secretaria"] = (true, 0, 0, "", new string[0]),
            // (F3) blocos novos: podem entrar quantos quiser (o id é tipo-xxxx); o título é opcional
            ["texto"] = (true, 0, 0, "", new[] { "=Numa caixa", "solto=Solto, sem caixa" }),
            ["materia"] = (true, 0, 0, "", new string[0]),
            ["banner"] = (true, 0, 0, "", new string[0]),
            ["botao"] = (true, 0, 0, "", new[] { "=Centralizado", "largo=Largura toda" }),
            ["video"] = (true, 0, 0, "", new string[0]),
            ["contagem"] = (true, 0, 0, "", new string[0]),
            // (30/12/2026) 🧭 tipos de site, fase 2: os blocos do Pessoal e do Projeto
            ["sobre"] = (true, 0, 0, "", new[] { "=Capa grande no alto", "caixa=Numa caixa" }),
            ["blog"] = (true, 5, 20, "posts", new[] { "=Lista com imagem e o começo do texto", "grade=Cartões" }),
            ["videos"] = (true, 6, 24, "vídeos", new[] { "=Grade", "faixa=Faixa que desliza" }),
            ["galeria"] = (true, 9, 30, "fotos", new string[0]),
            ["contato"] = (true, 0, 0, "", new string[0]),
            ["produto"] = (true, 0, 0, "", new string[0]),
            ["parceiros"] = (true, 0, 0, "", new[] { "=Nomes lado a lado", "lista=Um embaixo do outro" }),
        };
        // (30/12/2026) 🧭 os blocos fixos de cada tipo novo (zona "" = começa fora da página, na paleta)
        public static readonly (string tipo, string id, string nome, string zona, string desc)[] BlocosTipo =
        {
            ("pessoal", "sobre", "👤 Sobre mim", "topo", "A sua foto (logo principal), o nome, a frase e a apresentação; o texto todo fica na página Sobre mim"),
            ("pessoal", "blog", "📝 Blog", "principal", "Os posts mais novos do Diário, com a imagem e o começo do texto"),
            ("pessoal", "videos", "🎬 Vlog", "principal", "Os posts que têm vídeo (do YouTube ou enviado), em miniaturas"),
            ("pessoal", "galeria", "🖼 Galeria", "lado", "As fotos dos posts em grade (clicar abre o post)"),
            ("pessoal", "contato", "✉ Contato", "lado", "O contato de ⚙ Dados do site, com botão de e-mail"),
            ("pessoal", "livro", "📔 Diário em destaque", "", "Os posts mais novos em cartões"),
            ("projeto", "sobre", "💡 Sobre o projeto", "topo", "O logo, o nome, o slogan e a apresentação; o texto todo fica na página Sobre o projeto"),
            ("projeto", "blog", "🆕 Novidades", "principal", "Os posts mais novos do Histórico, com a imagem e o começo do texto"),
            ("projeto", "videos", "🎬 Vídeos", "principal", "Os posts que têm vídeo (do YouTube ou enviado), em miniaturas"),
            ("projeto", "contato", "✉ Contato", "lado", "O contato de ⚙ Dados do site, com botão de e-mail"),
            ("projeto", "livro", "🕘 Histórico em destaque", "", "Os posts mais novos em cartões"),
            ("projeto", "galeria", "🖼 Galeria", "", "As fotos dos posts em grade (clicar abre o post)"),
            // (fase 3) as redes da conta do Clara Mídias ligada em ⚙ Dados do site (código da vitrine)
            ("pessoal", "redes", "📱 Nas redes", "", "As últimas postagens das suas redes, uma faixa por rede (precisa do código da vitrine do Clara Mídias em ⚙ Dados do site)"),
            ("projeto", "redes", "📱 Nas redes", "", "As últimas postagens das redes do projeto, uma faixa por rede (precisa do código da vitrine do Clara Mídias em ⚙ Dados do site)"),
        };
        static readonly string[] NovosSoParoquia = { "materia" }, NovosSoProjeto = { "produto", "parceiros" };
        // o catálogo do tipo do site: os blocos fixos e os blocos novos que ele aceita
        public static (string id, string nome, string zona, string desc)[] BlocosDe(SiteCfg s) => TiposSite.Paroquia(s) ? BlocosPortal
            : BlocosTipo.Where(b => b.tipo == TiposSite.De(s)).Select(b => (b.id, b.nome, b.zona, b.desc)).ToArray();
        public static (string id, string nome, string desc)[] NovosDe(SiteCfg s) => BlocosNovos.Where(n => TiposSite.Paroquia(s) ? !NovosSoProjeto.Contains(n.id)
            : !NovosSoParoquia.Contains(n.id) && (TiposSite.De(s) == "projeto" || !NovosSoProjeto.Contains(n.id))).ToArray();
        static bool Permitido(SiteCfg s, string id) => BlocosNovos.Any(n => n.id == TipoBloco(id)) ? NovosDe(s).Any(n => n.id == TipoBloco(id)) : BlocosDe(s).Any(b => b.id == id);
        // (24/12/2026, F3) os blocos novos, com o conteúdo no próprio bloco (o mesmo tipo pode entrar várias vezes)
        public static readonly (string id, string nome, string desc)[] BlocosNovos =
        {
            ("texto", "✍ Texto livre", "Um aviso ou um texto curto, com **negrito** e parágrafos"),
            ("materia", "📰 Matéria da paróquia", "Texto com imagem de destaque e página própria; pode ir para as Manchetes por alguns dias e ficar no Livro Tombo"),
            ("banner", "🖼 Imagem / banner", "Uma imagem larga, com link se quiser"),
            ("botao", "🔘 Botão de chamada", "Um botão grande para uma página ou um formulário"),
            ("video", "▶ Vídeo do YouTube", "Um vídeo do YouTube na página (cole o endereço)"),
            ("contagem", "⏳ Contagem regressiva", "Quantos dias faltam para uma data (some depois do dia)"),
            // (30/12/2026) só no tipo Projeto
            ("produto", "📦 Programa / produto", "Nome, descrição, ícone e link; com o endereço de um repositório do GitHub, o botão baixa a última versão"),
            ("parceiros", "🤝 Parceiros / clientes", "Os nomes, um por linha (Nome | https://endereço)"),
        };
        public static string TipoBloco(string id)
        {
            var i = (id ?? "").IndexOf('-');
            return i > 0 && BlocosNovos.Any(n => n.id == id.Substring(0, i)) ? id.Substring(0, i) : id ?? "";
        }
        static bool BlocoValido(string id) => BlocosNovos.Any(n => n.id == TipoBloco(id)) ? Regex.IsMatch(id ?? "", "^[a-z]+-[a-z0-9]{1,12}$") : BlocosPortal.Any(c => c.id == id) || BlocosTipo.Any(c => c.id == id);
        static readonly string[] Tempos = { "advento", "natal", "quaresma", "pascoa" };
        public static readonly (string id, string nome)[] TemposLiturgicos = { ("advento", "Advento"), ("natal", "Tempo do Natal"), ("quaresma", "Quaresma"), ("pascoa", "Tempo Pascal") };
        public static readonly (string id, string nome)[] MoldesPortal =
        {
            ("1", "Largura toda"), ("2-1", "2/3 + 1/3"), ("1-2", "1/3 + 2/3"), ("1-1", "Metade + metade"), ("1-1-1", "3 colunas"),
        };
        static int Colunas(string molde) => molde.Split('-').Length;

        // FASE 1: os lugares guardados, arrumados (desconhecido sai; o que faltou entra no lugar de fábrica)
        public static List<BlocoLugar> LugaresPortal(SiteCfg s)
        {
            var r = new List<BlocoLugar>(); var vistos = new HashSet<string>();
            var cat = BlocosDe(s);   // (30/12/2026) o catálogo do tipo do site
            foreach (var b in s.PortalBlocos ?? new List<BlocoLugar>())
                if (b != null && cat.Any(c => c.id == b.Id) && ZonasPortal.Any(z => z.id == b.Zona) && vistos.Add(b.Id))
                    r.Add(new BlocoLugar { Id = b.Id, Zona = b.Zona, Oculto = b.Oculto });
            for (int i = 0; i < cat.Length; i++)
            {
                var c = cat[i]; if (vistos.Contains(c.id) || c.zona == "") continue;   // zona "" = fica na paleta
                var antes = cat.Take(i).Select(x => x.id).LastOrDefault(id => r.Any(l => l.Id == id && l.Zona == c.zona));
                var pos = antes != null ? r.FindIndex(l => l.Id == antes) + 1 : r.FindIndex(l => l.Zona == c.zona);
                r.Insert(pos < 0 ? r.Count : pos, new BlocoLugar { Id = c.id, Zona = c.zona }); vistos.Add(c.id);
            }
            return r;
        }

        // FASE 2: as linhas da página, arrumadas. Sem linhas guardadas, vêm do layout da fase 1 (ou de fábrica):
        // faixa de cima → linha de largura toda; principal + lado → linha 2/3 + 1/3; faixa de baixo → largura toda.
        // Com linhas guardadas, um bloco que não está em nenhuma fica fora da página (na paleta do estúdio).
        public static List<LinhaPortal> LinhasPortal(SiteCfg s)
        {
            // (F4) layout da época (Natal, Quaresma, festa…) no lugar do normal enquanto ela durar
            var ep = EpocaDaVez(s);
            if (ep != null) return ArrumarLinhas(ep.Linhas);
            if (s.PortalLinhas == null || s.PortalLinhas.Count == 0)
            {
                var lug = LugaresPortal(s);
                List<BlocoCfg> Da(string z) => lug.Where(l => l.Zona == z && !l.Oculto).Select(l => new BlocoCfg { Id = l.Id }).ToList();
                var r = new List<LinhaPortal>
                {
                    new LinhaPortal { Molde = "1", Colunas = { Da("topo") } },
                    new LinhaPortal { Molde = "2-1", Colunas = { Da("principal"), Da("lado") } },
                };
                if (Da("baixo").Count > 0) r.Add(new LinhaPortal { Molde = "1", Colunas = { Da("baixo") } });
                return r;
            }
            return ArrumarLinhas(s.PortalLinhas);
        }
        public static List<LinhaPortal> ArrumarLinhas(IEnumerable<LinhaPortal> origem)
        {
            var vistos = new HashSet<string>(); var linhas = new List<LinhaPortal>();
            foreach (var l in (origem ?? new List<LinhaPortal>()).Where(x => x != null).Take(30))
            {
                var molde = MoldesPortal.Any(m => m.id == l.Molde) ? l.Molde : "1"; var n = Colunas(molde);
                var cols = (l.Colunas ?? new List<List<BlocoCfg>>()).Select(c => c ?? new List<BlocoCfg>()).ToList();
                while (cols.Count > n) { cols[n - 1].AddRange(cols[n]); cols.RemoveAt(n); }   // molde com menos colunas: o que sobra vai para a última
                while (cols.Count < n) cols.Add(new List<BlocoCfg>());
                linhas.Add(new LinhaPortal { Molde = molde, Colunas = cols.Select(c => c.Where(b => b != null && BlocoValido(b.Id) && vistos.Add(b.Id)).Take(40).Select(ArrumarBloco).ToList()).ToList() });
            }
            return linhas;
        }
        static BlocoCfg ArrumarBloco(BlocoCfg b)
        {
            var o = OpcoesBloco[TipoBloco(b.Id)];
            static string Data(string d) => DateTime.TryParseExact(d ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? d : "";
            var t = (b.Titulo ?? "").Trim();
            var mat = TipoBloco(b.Id) == "materia";
            return new BlocoCfg
            {
                Id = b.Id, Titulo = o.titulo ? Corte(t, mat ? 140 : 80) : "",
                Qtd = o.max > 0 ? Math.Clamp(b.Qtd, 0, o.max) : 0,
                Variante = o.variantes.Any(v => v.Split('=')[0] == (b.Variante ?? "")) ? b.Variante ?? "" : "",
                Aparelho = b.Aparelho == "pc" || b.Aparelho == "cel" ? b.Aparelho : "",
                De = Data(b.De), Ate = Data(b.Ate),
                Celular = b.Celular == "topo" ? "topo" : "",
                Texto = Corte(b.Texto, 4000), Link = LinkSeguro(b.Link),
                Imagem = Regex.IsMatch(b.Imagem ?? "", "^(embutido:)?[a-zA-Z0-9._-]{1,80}$") ? b.Imagem : "",
                Data = Data(b.Data),
                Manchete = mat && b.Manchete, Dias = mat ? Math.Clamp(b.Dias <= 0 ? 7 : b.Dias, 1, 60) : 0,
                Livro = mat && b.Livro, Registro = mat && Regex.IsMatch(b.Registro ?? "", "^[a-z0-9-]{1,80}$") ? b.Registro : "",
            };
        }
        static string Corte(string t, int max) { t = (t ?? "").Trim(); return t.Length > max ? t.Substring(0, max) : t; }
        // só endereços da web, e-mail, telefone, WhatsApp ou páginas do próprio site (nada de javascript:)
        public static string LinkSeguro(string l)
        {
            l = (l ?? "").Trim();
            if (l == "") return "";
            if (Regex.IsMatch(l, @"^(https?://|mailto:|tel:)[^\s""<>]+$", RegexOptions.IgnoreCase)) return l.Length > 500 ? "" : l;
            if (Regex.IsMatch(l, @"^[a-z0-9][a-z0-9/._-]*\.html(#[\w-]+)?$|^#[\w-]+$", RegexOptions.IgnoreCase)) return l;
            return "";
        }

        // ---------------------------------------------------------------- (F4) épocas e tempo litúrgico
        static readonly System.Threading.AsyncLocal<string> epocaForcada = new System.Threading.AsyncLocal<string>();   // a prévia de um layout de época
        public static EpocaPortal EpocaDaVez(SiteCfg s, DateTime? dia = null)
        {
            var l = s.Epocas ?? new List<EpocaPortal>();
            if (epocaForcada.Value is string f) return f == "" ? null : l.FirstOrDefault(e => e.Id == f);
            var d = dia ?? DateTime.Today; var md = d.ToString("MM-dd"); var tempo = TempoLiturgico(d);
            var par = TiposSite.Paroquia(s);   // (30/12/2026) os tipos novos não seguem o tempo litúrgico, só as datas
            return l.FirstOrDefault(e => e != null && e.Ligada && (e.Tempo != ""
                ? par && e.Tempo == tempo
                : e.De != "" && e.Ate != "" && (string.CompareOrdinal(e.De, e.Ate) <= 0 ? string.CompareOrdinal(md, e.De) >= 0 && string.CompareOrdinal(md, e.Ate) <= 0
                                                                                        : string.CompareOrdinal(md, e.De) >= 0 || string.CompareOrdinal(md, e.Ate) <= 0)));
        }
        // o tempo litúrgico do dia (calendário romano, como no Brasil: a Epifania no domingo entre 2 e 8 de janeiro)
        public static string TempoLiturgico(DateTime d)
        {
            d = d.Date; var y = d.Year;
            var pascoa = Pascoa(y);
            var natal = new DateTime(y, 12, 25);
            var advento = natal.AddDays(-(natal.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)natal.DayOfWeek) - 21);
            var jan2 = new DateTime(y, 1, 2); var epifania = jan2.AddDays((7 - (int)jan2.DayOfWeek) % 7);
            var batismo = epifania.Day >= 7 ? epifania.AddDays(1) : epifania.AddDays(7);
            if (d >= natal || d <= batismo) return "natal";
            if (d >= advento) return "advento";
            if (d >= pascoa.AddDays(-46) && d < pascoa) return "quaresma";
            if (d >= pascoa && d <= pascoa.AddDays(49)) return "pascoa";
            return "comum";
        }
        static DateTime Pascoa(int y)
        {
            int a = y % 19, b = y / 100, c = y % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
            return new DateTime(y, (h + l - 7 * m + 114) / 31, (h + l - 7 * m + 114) % 31 + 1);
        }

        // (F3/F4) arruma o que o Estúdio guarda: linhas, páginas, épocas e aparência (chamado ao salvar o site)
        public static void ArrumarEstudio(SiteCfg s)
        {
            s.PortalLinhas = s.PortalLinhas == null || s.PortalLinhas.Count == 0 ? new List<LinhaPortal>() : ArrumarLinhas(s.PortalLinhas);
            s.PortalBlocos ??= new List<BlocoLugar>();
            var ids = new HashSet<string>();
            s.Paginas = (s.Paginas ?? new List<PaginaLivre>()).Where(p => p != null && Regex.IsMatch(p.Id ?? "", "^[a-z0-9][a-z0-9-]{0,39}$") && Tem(p.Titulo) && ids.Add(p.Id)).Take(20)
                .Select(p => new PaginaLivre { Id = p.Id, Titulo = Corte(p.Titulo, 80), Resumo = Corte(p.Resumo, 200), Linhas = ArrumarLinhas(p.Linhas) }).ToList();
            ids.Clear();
            static string Md(string x) => Regex.IsMatch(x ?? "", "^(0[1-9]|1[0-2])-(0[1-9]|[12][0-9]|3[01])$") ? x : "";
            s.Epocas = (s.Epocas ?? new List<EpocaPortal>()).Where(e => e != null && Regex.IsMatch(e.Id ?? "", "^[a-z0-9-]{1,40}$") && ids.Add(e.Id)).Take(10)
                .Select(e => new EpocaPortal { Id = e.Id, Nome = Tem(e.Nome) ? Corte(e.Nome, 60) : "Época", Tempo = Tempos.Contains(e.Tempo) ? e.Tempo : "", De = Md(e.De), Ate = Md(e.Ate), Ligada = e.Ligada, Linhas = ArrumarLinhas(e.Linhas) }).ToList();
            var a = s.Aparencia ?? new AparenciaCfg();
            static string Cor(string c) => Regex.IsMatch(c ?? "", "^#[0-9a-fA-F]{6}$") ? c : "";
            s.Aparencia = new AparenciaCfg
            {
                CorApoio = Cor(a.CorApoio), CorFundo = Cor(a.CorFundo), CorTexto = Cor(a.CorTexto),
                FonteTexto = a.FonteTexto == "moderna" || a.FonteTexto == "classica" ? a.FonteTexto : "",
                Cantos = a.Cantos < 0 ? -1 : Math.Min(a.Cantos, 30), Sombra = new[] { "nenhuma", "leve", "forte" }.Contains(a.Sombra) ? a.Sombra : "",
                Largura = a.Largura <= 0 ? 0 : Math.Clamp(a.Largura, 900, 1800),
                Css = Corte((a.Css ?? "").Replace("</", "<\\/"), 20000),
            };
        }
        // (F4) página nova montada com blocos: título, uma frase e as linhas, com o mesmo montador da página inicial
        static string PaginaLivreHtml(SiteCfg s, List<Entrada> pub, string qr, PaginaLivre p)
            => $"<header class=\"pg-cabeca\"><h1>{H(p.Titulo)}</h1>{(Tem(p.Resumo) ? $"<p>{H(p.Resumo)}</p>" : "")}</header>\n" + InicioPortal(s, pub, qr, p.Linhas);
        static string IdYoutube(string l)
        {
            var m = Regex.Match(l ?? "", @"(?:youtube\.com/(?:watch\?(?:.*&)?v=|shorts/|live/|embed/)|youtu\.be/)([A-Za-z0-9_-]{11})");
            return m.Success ? m.Groups[1].Value : "";
        }
        // as imagens dos blocos 🖼 (carregadas no Gerar antes de montar as páginas): nome guardado → caminho no site
        static Dictionary<string, string> imagensBloco = new Dictionary<string, string>();
        static IEnumerable<string> ImagensDosBlocos(SiteCfg s) => TodosBlocos(s).Where(b => (TipoBloco(b.Id) == "banner" || TipoBloco(b.Id) == "materia" || TipoBloco(b.Id) == "produto") && b.Imagem != "").Select(b => b.Imagem).Distinct();
        // todos os blocos do site: o layout em uso, o normal, os das épocas e os das páginas (o layout em uso primeiro)
        static IEnumerable<BlocoCfg> TodosBlocos(SiteCfg s) => LinhasPortal(s).Concat(ArrumarLinhas(s.PortalLinhas))
            .Concat((s.Epocas ?? new List<EpocaPortal>()).SelectMany(e => ArrumarLinhas(e.Linhas))).Concat((s.Paginas ?? new List<PaginaLivre>()).SelectMany(p => ArrumarLinhas(p.Linhas)))
            .SelectMany(l => l.Colunas).SelectMany(c => c);

        // ---------------------------------------------------------------- (24/12/2026) 📰 matérias da paróquia
        // cada matéria tem a sua página (materia-xxxx.html); marcada como manchete, fica nas Manchetes do dia dela até "Dias" depois,
        // à frente das postagens das redes (a Missa no ar continua na frente de tudo)
        public static List<BlocoCfg> Materias(SiteCfg s) => TodosBlocos(s).Where(b => TipoBloco(b.Id) == "materia" && Tem(b.Titulo)).GroupBy(b => b.Id).Select(g => g.First()).ToList();
        static string ArquivoMateria(BlocoCfg b) => b.Id + ".html";
        public static string FimManchete(BlocoCfg b) => b.Data == "" ? "" : Dia(b.Data).AddDays(Math.Max(1, b.Dias) - 1).ToString("yyyy-MM-dd");
        static bool NaManchete(BlocoCfg b, string hoje, bool previa)
            => b.Manchete && b.Data != "" && string.CompareOrdinal(hoje, FimManchete(b)) <= 0 && (previa || string.CompareOrdinal(b.Data, hoje) <= 0);
        // as matérias que estão nas Manchetes hoje (no layout em uso): quando muda, o Press atualiza o site sozinho
        public static string ChaveManchetes(SiteCfg s) => string.Join(",", ArrumarLinhas(LinhasPortal(s)).SelectMany(l => l.Colunas).SelectMany(c => c)
            .Where(b => TipoBloco(b.Id) == "materia" && Tem(b.Titulo) && NaManchete(b, AgendaSite.Hoje, false)).Select(b => b.Id).OrderBy(x => x, StringComparer.Ordinal));
        static string DataMateria(BlocoCfg b) => b.Data == "" ? "" : Dia(b.Data).ToString("d 'de' MMMM 'de' yyyy", pt);
        static string MancheteMateria(BlocoCfg b, bool grande)
        {
            imagensBloco.TryGetValue(b.Imagem ?? "", out var src);
            return $"<a class=\"pt-card {(grande ? "pt-grande" : "pt-medio")} pt-materia\" href=\"{H(ArquivoMateria(b))}\">"
                + (src != null ? ImgManchete(src, grande, true) : "<span class=\"pt-img sem\" aria-hidden=\"true\">📰</span>")
                + $"<span class=\"pt-txt\">{Chapeu("📰 Da paróquia", "materia")}<span class=\"pt-titulo\">{H(b.Titulo)}</span><span class=\"pt-data\">{H(DataMateria(b))}</span></span></a>";
        }
        static string PaginaMateria(BlocoCfg b)
        {
            imagensBloco.TryGetValue(b.Imagem ?? "", out var src);
            return $"<article class=\"materia folha\">{Chapeu("📰 Da paróquia", "materia")}<h1>{H(b.Titulo)}</h1>{(b.Data != "" ? $"<p class=\"materia-data\">{H(DataMateria(b))}</p>" : "")}"
                + (src != null ? $"<img class=\"materia-img\" src=\"{H(src)}\" alt=\"\">" : "")
                + $"<div class=\"materia-texto\">{Marcacao(b.Texto)}</div>"
                + (b.Link != "" ? $"<p class=\"materia-link\"><a class=\"botao\" href=\"{H(b.Link)}\"{(b.Link.StartsWith("http") ? " target=\"_blank\" rel=\"noopener\"" : "")}>Saiba mais</a></p>" : "")
                + "<p class=\"materia-volta\"><a href=\"index.html\">← Voltar para o início</a></p></article>\n";
        }

        // na prévia do estúdio: cada bloco marcado (clicar escolhe no painel) e a rolagem guardada (AsyncLocal: não vaza para o site publicado)
        static readonly System.Threading.AsyncLocal<bool> marcarBlocos = new System.Threading.AsyncLocal<bool>();
        const string ScriptEstudio = "<style>.est-bloco{display:contents}.est-bloco>*{cursor:pointer}.est-bloco>*:hover{outline:2px dashed rgba(201,164,90,.9);outline-offset:3px}.est-sel{outline:3px solid #c9a45a!important;outline-offset:3px}</style>"
            + "<script>(function(){const P=window.parent;if(P===window)return;"
            + "document.addEventListener('click',e=>{const b=e.target.closest('[data-bloco]');if(!b)return;e.preventDefault();e.stopPropagation();P.postMessage({estudio:'bloco',id:b.dataset.bloco},'*')},true);"
            + "let t=0;addEventListener('scroll',()=>{clearTimeout(t);t=setTimeout(()=>P.postMessage({estudio:'rolou',y:scrollY},'*'),150)});"
            + "addEventListener('message',e=>{const m=e.data||{};if(m.estudio!=='marcar')return;document.querySelectorAll('.est-sel').forEach(x=>x.classList.remove('est-sel'));const b=m.id&&document.querySelector('[data-bloco=\"'+m.id+'\"]');if(!b)return;const el=b.firstElementChild||b;el.classList.add('est-sel');if(m.rolar)el.scrollIntoView({behavior:'smooth',block:'center'})});"
            + "const y=+(new URLSearchParams(location.search).get('y')||0);if(y)scrollTo(0,y);addEventListener('load',()=>{if(y)scrollTo(0,y);P.postMessage({estudio:'pronto'},'*')});})()</script>";

        // ---------------------------------------------------------------- a página inicial
        static string InicioPortal(SiteCfg s, List<Entrada> pub, string qr, List<LinhaPortal> daPagina = null)
        {
            var areas = AreasDo(s);
            var linhas = daPagina != null ? ArrumarLinhas(daPagina) : LinhasPortal(s);
            var naPagina = linhas.SelectMany(l => l.Colunas).SelectMany(c => c).ToDictionary(b => b.Id);
            bool Ver(string id) => naPagina.ContainsKey(id);
            int Qtd(BlocoCfg b) => b.Qtd > 0 ? b.Qtd : OpcoesBloco[TipoBloco(b.Id)].qtd;
            var hoje = AgendaSite.Hoje;
            var marcar = marcarBlocos.Value;
            var posts = redesAtual.OrderByDescending(p => p.Data).ToList();
            var noAr = aoVivoAtual.FirstOrDefault(l => l.Estado == "aovivo");
            var proxLive = aoVivoAtual.Where(l => l.Estado == "agendada").OrderBy(l => l.Inicio).FirstOrDefault();
            var abertas = campanhasAtual.Where(x => !x.Agradecimento).ToList();
            var cartazes = CartazesDaVez();

            // ---- manchete (montada antes de tudo: as postagens dela não se repetem nas faixas das redes)
            var usados = new HashSet<PostRede>();
            var manchetes = new StringBuilder();
            // (24/12/2026) 📰 as matérias marcadas como manchete passam à frente das redes (a mais nova primeiro) e saem do lugar delas
            var naManchete = new HashSet<string>();
            string Marca(BlocoCfg b, string h) => marcar ? $"<span class=\"est-bloco\" data-bloco=\"{b.Id}\">{h}</span>" : h;
            if (Ver("manchetes"))
            {
                var mats = naPagina.Values.Where(b => TipoBloco(b.Id) == "materia" && Tem(b.Titulo) && NaManchete(b, hoje, marcar)).OrderByDescending(b => b.Data, StringComparer.Ordinal).ToList();
                var vagas = noAr == null ? 2 : 3;
                var man = new StringBuilder();
                var matLado = new List<BlocoCfg>();
                if (noAr == null && mats.Count > 0) { man.Append(Marca(mats[0], MancheteMateria(mats[0], true))); naManchete.Add(mats[0].Id); }
                foreach (var m in mats.Where(m => !naManchete.Contains(m.Id)).Take(vagas)) { matLado.Add(m); naManchete.Add(m.Id); }
                if (noAr != null)
                    man.Append($"<a class=\"pt-card pt-grande pt-noar\" href=\"{H(noAr.Link)}\" target=\"_blank\" rel=\"noopener\" data-ate=\"{Ate(noAr, 4)}\"><span class=\"pt-img\"><img src=\"https://i.ytimg.com/vi/{H(noAr.Id)}/hqdefault.jpg\" alt=\"\" loading=\"eager\"><span class=\"pt-play\" aria-hidden=\"true\">▶</span></span>"
                        + $"<span class=\"pt-txt\">{Chapeu("● Ao vivo agora", "aovivo")}<span class=\"pt-titulo\">{H(noAr.Titulo)}</span><span class=\"pt-data\">Assistir agora no YouTube →</span></span></a>");
                var comCapa = posts.Where(p => p.Capa != "").ToList();
                var primeira = comCapa.FirstOrDefault() ?? posts.FirstOrDefault();
                if (noAr == null && primeira != null && man.Length == 0) { man.Append(MancheteRede(primeira, true)); usados.Add(primeira); }
                var lado = posts.Where(p => !usados.Contains(p)).OrderByDescending(p => p.Capa != "").ThenByDescending(p => p.Data).Take(vagas - matLado.Count).OrderByDescending(p => p.Data).ToList();
                foreach (var p in lado) usados.Add(p);
                string destaque = "";
                if (noAr == null && proxLive != null)
                    destaque = $"<div class=\"pt-destaque pt-live\" data-ate=\"{Ate(proxLive, 3)}\">{CapaLive(proxLive)}{Chapeu("📡 Próxima transmissão")}<h3>{H(proxLive.Titulo)}</h3><p>{H(QuandoLive(proxLive))}</p><a class=\"botao\" href=\"{H(proxLive.Link)}\" target=\"_blank\" rel=\"noopener\">Lembrar no YouTube</a></div>";
                else if (abertas.Count > 0)
                {
                    var k = abertas[0];
                    destaque = $"<a class=\"pt-destaque camp\" href=\"#campanhas\">{(k.Arte != "" ? $"<img src=\"campanhas/{H(k.Arte)}\" alt=\"\">" : "")}{Chapeu("💝 Campanha")}<h3>{H(k.Titulo)}</h3>{(k.Pct > 0 ? $"<div class=\"pt-barra\"><span style=\"width:{Math.Min(100, k.Pct).ToString("0.#", CultureInfo.InvariantCulture)}%\"></span></div>" : "")}<span class=\"botao\">Como ajudar</span></a>";
                }
                else if (cartazes.FirstOrDefault() is EventoSite ev)
                    destaque = $"<a class=\"pt-destaque camp\" href=\"#eventos\"><img src=\"agenda/{H(ev.Cartaz)}\" alt=\"\">{Chapeu("🎉 " + QuandoEvento(ev))}<h3>{H(ev.Titulo)}</h3></a>";
                if (man.Length > 0 || lado.Count > 0 || matLado.Count > 0)
                {
                    manchetes.Append("<section class=\"pt-manchetes\">");
                    manchetes.Append(man);
                    if (lado.Count > 0 || matLado.Count > 0)
                    {
                        manchetes.Append("<div class=\"pt-lado\">");
                        foreach (var m in matLado) manchetes.Append(Marca(m, MancheteMateria(m, false)));
                        foreach (var p in lado) manchetes.Append(MancheteRede(p, false));
                        manchetes.Append("</div>");
                    }
                    if (destaque != "") manchetes.Append(destaque);
                    manchetes.Append("</section>\n");
                }
                else if (Tem(s.Apresentacao)) manchetes.Append($"<section class=\"apresentacao folha\">{Marcacao(s.Apresentacao)}</section>\n");
            }

            string Conteudo(BlocoCfg b)
            {
                var c = new StringBuilder(); var faixa = b.Variante == "faixa" ? " pt-deslizar" : "";
                switch (TipoBloco(b.Id))
                {
                    // ---- (F3) os blocos novos
                    case "texto":
                        if (!Tem(b.Texto)) return "";
                        return $"<section class=\"{(b.Variante == "solto" ? "pt-secao" : "pt-caixa")} pt-texto\">{(Tem(b.Titulo) ? $"<h2 class=\"pt-faixa\">{H(b.Titulo)}</h2>" : "")}{Marcacao(b.Texto)}</section>\n";
                    case "materia":
                        {
                            // nas Manchetes ela sai do lugar dela (não aparece duas vezes); fora delas, um cartão com o começo do texto
                            if (!Tem(b.Titulo) || naManchete.Contains(b.Id)) return "";
                            imagensBloco.TryGetValue(b.Imagem ?? "", out var src);
                            var url = H(ArquivoMateria(b));
                            return $"<section class=\"pt-caixa pt-materia-caixa\">{(src != null ? $"<a class=\"pt-materia-img\" href=\"{url}\"><img src=\"{H(src)}\" alt=\"\" loading=\"lazy\"></a>" : "")}"
                                + $"<div class=\"pt-materia-txt\">{Chapeu("📰 Da paróquia", "materia")}<h2 class=\"pt-materia-tit\"><a href=\"{url}\">{H(b.Titulo)}</a></h2>{(b.Data != "" ? $"<p class=\"pt-data\">{H(DataMateria(b))}</p>" : "")}"
                                + $"{(Tem(b.Texto) ? $"<p>{H(TextoPuro(b.Texto, 240))}</p>" : "")}<a class=\"pt-mais\" href=\"{url}\">Ler a matéria →</a></div></section>\n";
                        }
                    case "banner":
                        {
                            if (!imagensBloco.TryGetValue(b.Imagem ?? "", out var src) || src == null) return "";
                            var img = $"<img src=\"{H(src)}\" alt=\"{H(Tem(b.Titulo) ? b.Titulo : Tem(b.Texto) ? b.Texto : "")}\" loading=\"lazy\">";
                            return $"<section class=\"pt-banner\">{(b.Link != "" ? $"<a href=\"{H(b.Link)}\"{(b.Link.StartsWith("http") ? " target=\"_blank\" rel=\"noopener\"" : "")}>{img}</a>" : img)}{(Tem(b.Texto) ? $"<p>{H(b.Texto)}</p>" : "")}</section>\n";
                        }
                    case "botao":
                        if (b.Link == "" || !Tem(b.Texto)) return "";
                        return $"<section class=\"pt-chamada{(b.Variante == "largo" ? " largo" : "")}\">{(Tem(b.Titulo) ? $"<h2 class=\"pt-faixa\">{H(b.Titulo)}</h2>" : "")}<a class=\"botao\" href=\"{H(b.Link)}\"{(b.Link.StartsWith("http") ? " target=\"_blank\" rel=\"noopener\"" : "")}>{H(b.Texto)}</a></section>\n";
                    case "video":
                        {
                            var v = IdYoutube(b.Link); if (v == "") return "";
                            return $"<section class=\"pt-secao pt-video\">{(Tem(b.Titulo) ? $"<h2 class=\"pt-faixa\">{H(b.Titulo)}</h2>" : "")}<div class=\"pt-video-moldura\"><iframe src=\"https://www.youtube-nocookie.com/embed/{v}\" title=\"{H(Tem(b.Titulo) ? b.Titulo : "Vídeo do YouTube")}\" loading=\"lazy\" allow=\"accelerometer; encrypted-media; gyroscope; picture-in-picture\" allowfullscreen></iframe></div>{(Tem(b.Texto) ? $"<p>{H(b.Texto)}</p>" : "")}</section>\n";
                        }
                    case "contagem":
                        {
                            if (b.Data == "" || string.CompareOrdinal(b.Data, hoje) < 0) return "";
                            var dias = (int)(DateTime.ParseExact(b.Data, "yyyy-MM-dd", CultureInfo.InvariantCulture) - DateTime.Today).TotalDays;
                            return $"<section class=\"pt-caixa pt-contagem\" data-alvo=\"{b.Data}\">{(Tem(b.Titulo) ? $"<h2 class=\"pt-faixa\">{H(b.Titulo)}</h2>" : "")}<p class=\"pt-conta\">{(dias == 0 ? "<b>É hoje!</b>" : $"Faltam <b>{dias}</b> {(dias == 1 ? "dia" : "dias")}")}</p><p class=\"pt-data\">{H(Dia(b.Data).ToString("d 'de' MMMM 'de' yyyy", pt))}</p>{(Tem(b.Texto) ? $"<p>{H(b.Texto)}</p>" : "")}</section>\n";
                        }
                    case "manchetes": return manchetes.ToString();
                    case "jubileu": return FaixaJubileu(s, areas);
                    // (24/12/2026) a tirinha do dia DEITADA como gibi (os quadros recortados da imagem em pé); no celular fica a imagem em pé
                    case "tirinha": return tirinhasAtual.Count > 0 ? TirinhaDeitada(tirinhasAtual[0], areas.Contains("infantil")) : "";
                    case "redes":
                        {
                            // as mais novas de cada rede que não estão na manchete, como as "editorias"
                            var resto = posts.Where(p => !usados.Contains(p)).ToList();
                            var porRede = new[] { "instagram", "facebook", "youtube", "tiktok" }.Select(r => (r, l: resto.Where(p => p.Rede == r).OrderBy(p => p.Destaque).ThenByDescending(p => p.Data).Take(Qtd(b)).ToList())).Where(x => x.l.Count > 0).ToList();
                            if (porRede.Count == 0) return "";
                            c.Append($"<section class=\"pt-secao\"><h2 class=\"pt-faixa\">{(TiposSite.Paroquia(s) ? "📱 Nas redes da paróquia" : "📱 " + H(s.Paroquia) + " nas redes")}</h2><div class=\"pt-redes\">");
                            if (b.Variante == "misturado")
                            {
                                // (F2) uma faixa só, as redes misturadas, da mais nova para a mais antiga
                                var todas = porRede.SelectMany(x => x.l).OrderByDescending(p => p.Data).ToList();
                                c.Append($"<div class=\"pt-rede rede-todas\"><h3>{todas.Count} postagens · deslize →</h3><div class=\"pt-tira\">");
                                foreach (var p in todas) c.Append(MancheteRede(p, false));
                                c.Append("</div></div>");
                            }
                            else foreach (var (r, l) in porRede)
                            {
                                var (nome, icone) = NomesRede.TryGetValue(r, out var n) ? n : (r, "•");
                                // (23/12, noite) uma faixa por rede, com até 10 postagens, que desliza para o lado
                                c.Append($"<div class=\"pt-rede rede-{r}\"><h3>{icone} {H(nome)} <small>{l.Count} {(l.Count == 1 ? "postagem" : "postagens")} · deslize →</small></h3><div class=\"pt-tira\">");
                                foreach (var p in l) c.Append(MancheteRede(p, false));
                                c.Append("</div></div>");
                            }
                            c.Append("</div>");
                            if (TiposSite.Paroquia(s) && areas.Contains("redes")) c.Append("<p class=\"mais\"><a href=\"redes.html\">Ver todas as postagens →</a></p>");   // (fase 3) os tipos novos não têm a página redes.html
                            c.Append("</section>\n");
                            break;
                        }
                    case "campanhas":
                        if (campanhasAtual.Count == 0) return "";
                        c.Append("<section class=\"pt-secao\" id=\"campanhas\"><h2 class=\"pt-faixa\">💝 Campanhas</h2><div class=\"pt-campanhas\">");
                        foreach (var k in campanhasAtual) c.Append(CartaoCampanha(k, campanhasAtual.Count == 1));
                        c.Append("</div></section>\n");
                        break;
                    case "eventos":
                        if (cartazes.Count == 0) return "";
                        c.Append($"<section class=\"pt-secao\" id=\"eventos\"><h2 class=\"pt-faixa\">🎉 Vem aí na paróquia</h2><div class=\"pt-cartazes{faixa}\">");
                        foreach (var e in cartazes.Take(Qtd(b))) c.Append(CartazEvento(e));
                        c.Append("</div>");
                        if (areas.Contains("agenda")) c.Append("<p class=\"mais\"><a href=\"agenda.html\">Ver a agenda completa →</a></p>");
                        c.Append(ScriptPassou).Append("</section>\n");
                        break;
                    case "pastorais":
                        // como a fila de "colunistas"
                        if (pastoraisAtual.Count == 0) return "";
                        c.Append($"<section class=\"pt-secao\"><h2 class=\"pt-faixa\">🤝 Pastorais e movimentos</h2><div class=\"pt-pastorais{faixa}\">");
                        foreach (var pg in pastoraisAtual.OrderBy(pg => pg.Eventos.Count == 0).ThenBy(pg => pg.Eventos.FirstOrDefault()?.Ini).Take(Qtd(b)))
                        {
                            var p = pg.P; var prox = pg.Eventos.FirstOrDefault();
                            c.Append($"<a class=\"pt-pastoral\" href=\"{(areas.Contains("pastorais") ? PaginaPastoral(p) : "#")}\">"
                                + (Tem(p.Logo) ? $"<img src=\"{H(p.Logo)}\" alt=\"\" loading=\"lazy\">" : $"<span class=\"pastoral-icone\" aria-hidden=\"true\">{(Tem(p.Icone) ? H(p.Icone) : "⛪")}</span>")
                                + $"<span>{Chapeu(p.Nome)}<span class=\"pt-titulo\">{(prox != null ? H(prox.Titulo) : Tem(p.Sobre) ? H(TextoPuro(p.Sobre, 70)) : "Conheça e participe")}</span>"
                                + (prox != null ? $"<span class=\"pt-data\">{H(QuandoEvento(ComoEvento(prox)))}</span>" : "") + "</span></a>");
                        }
                        c.Append("</div>");
                        if (areas.Contains("pastorais")) c.Append("<p class=\"mais\"><a href=\"pastorais.html\">Todas as pastorais →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "infantil":
                        {
                            // os vídeos (a tirinha tem bloco próprio)
                            if (infantilAtual.Count == 0) return "";
                            var vids = infantilAtual.Take(Qtd(b)).ToList();
                            c.Append("<section class=\"pt-secao pt-infantil\"><h2 class=\"pt-faixa\">🧸 Para as crianças</h2><div class=\"inf-inicio\">");
                            c.Append($"<div class=\"videos-inf{(vids.Count == 1 ? " um" : "")}\">" + string.Concat(vids.Select(CartaoInfantil)) + "</div></div>");
                            if (areas.Contains("infantil")) c.Append("<p class=\"mais\"><a href=\"infantil.html\">Mais tirinhas e vídeos →</a></p>");
                            c.Append("</section>\n");
                            break;
                        }
                    // ---- (30/12/2026) 🧭 os blocos do Pessoal e do Projeto
                    case "sobre":
                        {
                            var txt = Tem(s.Apresentacao) ? s.Apresentacao : s.Sobre;
                            var foto = logo1 != null ? $"<img class=\"pt-sobre-foto\" src=\"{logo1}\" alt=\"\">" : "";
                            var mais = Tem(s.Sobre) ? $"<p class=\"pt-sobre-mais\"><a href=\"sobre.html\">{H(TiposSite.NomeSobre(s))} →</a></p>" : "";
                            if (b.Variante == "caixa")
                                return $"<section class=\"pt-caixa pt-sobre\"><h2 class=\"pt-faixa\">{H(TiposSite.NomeSobre(s))}</h2>{foto}{(Tem(txt) ? $"<p>{H(TextoPuro(txt, 320))}</p>" : "")}{mais}</section>\n";
                            return $"<section class=\"pt-sobre pt-sobre-capa\">{foto}<div class=\"pt-sobre-txt\"><h1>{H(s.Paroquia)}</h1>{(Tem(s.Subtitulo) ? $"<p class=\"pt-sobre-frase\">{H(s.Subtitulo)}</p>" : "")}"
                                + $"{(Tem(txt) ? $"<div class=\"pt-sobre-apres\">{Marcacao(Tem(s.Apresentacao) ? s.Apresentacao : TextoPuro(s.Sobre, 400))}</div>" : "")}{mais}</div></section>\n";
                        }
                    case "blog":
                        {
                            var l = pub.OrderByDescending(e => e.Publicada).Take(Qtd(b)).ToList();
                            if (l.Count == 0) return "";
                            c.Append($"<section class=\"pt-secao pt-blog\"><h2 class=\"pt-faixa\">{H(BlocosDe(s).First(x => x.id == "blog").nome)}</h2>");
                            if (b.Variante == "grade") { c.Append("<div class=\"cartoes\">"); foreach (var e in l) c.Append(Cartao(s, e, "")); c.Append("</div>"); }
                            else foreach (var e in l)
                            {
                                var capa = Capa(e, ""); var url = $"registro/{e.Id}.html";
                                c.Append($"<article class=\"pt-post{(capa == "" ? " sem-foto" : "")}\">{(capa != "" ? $"<a class=\"pt-post-img\" href=\"{url}\">{capa}</a>" : "")}<div class=\"pt-post-txt\">"
                                    + $"<p class=\"pt-data\">{H(DataExtenso(e))} · {H(Secoes.Nome(s, e.Secao))}</p><h3><a href=\"{url}\">{H(e.Titulo)}</a></h3><p>{H(TextoPuro(e.Texto, 240))}</p><a class=\"pt-mais\" href=\"{url}\">Ler →</a></div></article>");
                            }
                            c.Append($"<p class=\"mais\"><a href=\"{TiposSite.ArquivoLivro(s)}\">{H(TiposSite.Livro(s))}: todos os posts →</a></p></section>\n");
                            break;
                        }
                    case "videos":
                        {
                            bool Video(Foto f) => (f.Tipo == "youtube" && Fotos.IdYoutube(f.Url) != null) || f.Tipo == "video";
                            var l = pub.Where(e => e.Fotos.Any(Video)).OrderByDescending(e => e.Publicada).Take(Qtd(b)).ToList();
                            // (fase 3) + os vídeos do YouTube da vitrine do Clara Mídias (os que já estão num post não se repetem)
                            var nosPosts = new HashSet<string>(l.SelectMany(e => e.Fotos).Where(f => f.Tipo == "youtube").Select(f => Fotos.IdYoutube(f.Url) ?? ""));
                            var doCanal = TiposSite.Paroquia(s) ? new List<PostRede>() : posts.Where(p => p.Rede == "youtube" && !nosPosts.Contains(p.Id)).ToList();
                            var cards = l.Select(e =>
                            {
                                var y = e.Fotos.FirstOrDefault(f => f.Tipo == "youtube" && Fotos.IdYoutube(f.Url) != null);
                                var img = y != null ? $"<img src=\"https://i.ytimg.com/vi/{Fotos.IdYoutube(y.Url)}/hqdefault.jpg\" alt=\"\" loading=\"lazy\">" : Capa(e, "");
                                return (data: (e.Publicada ?? "").Replace(' ', 'T'), html: $"<a class=\"pt-video-card\" href=\"registro/{e.Id}.html\"><span class=\"pt-img\">{(img != "" ? img : "<span class=\"sem\" aria-hidden=\"true\">🎬</span>")}<span class=\"pt-play\" aria-hidden=\"true\">▶</span></span>"
                                    + $"<span class=\"pt-titulo\">{H(e.Titulo)}</span><span class=\"pt-data\">{H(DataExtenso(e))}</span></a>");
                            }).Concat(doCanal.Select(p => (data: p.Data, html: $"<a class=\"pt-video-card\" href=\"{H(p.Link)}\" target=\"_blank\" rel=\"noopener\"><span class=\"pt-img\">{(p.Capa != "" ? $"<img src=\"redes/{H(p.Capa)}\" alt=\"\" loading=\"lazy\">" : $"<img src=\"https://i.ytimg.com/vi/{H(p.Id)}/hqdefault.jpg\" alt=\"\" loading=\"lazy\">")}<span class=\"pt-play\" aria-hidden=\"true\">▶</span></span>"
                                    + $"<span class=\"pt-titulo\">{H(p.Titulo)}</span><span class=\"pt-data\">▶ YouTube</span></a>")))
                                .OrderByDescending(x => x.data, StringComparer.Ordinal).Take(Qtd(b)).ToList();
                            if (cards.Count == 0) return "";
                            c.Append($"<section class=\"pt-secao pt-videos-sec\"><h2 class=\"pt-faixa\">{H(BlocosDe(s).First(x => x.id == "videos").nome)}</h2><div class=\"pt-videos{faixa}\">");
                            foreach (var x in cards) c.Append(x.html);
                            c.Append("</div></section>\n");
                            break;
                        }
                    case "galeria":
                        {
                            var fotos = pub.OrderByDescending(e => e.Publicada).SelectMany(e => e.Fotos.Where(f => f.Tipo == "foto").Select(f => (e, f))).Take(Qtd(b)).ToList();
                            if (fotos.Count == 0) return "";
                            c.Append("<section class=\"pt-caixa pt-galeria-sec\"><h2 class=\"pt-faixa\">🖼 Galeria</h2><div class=\"pt-galeria\">");
                            foreach (var (e, f) in fotos) c.Append($"<a href=\"registro/{e.Id}.html\" title=\"{H(Tem(f.Legenda) ? f.Legenda : e.Titulo)}\"><img src=\"fotos/{e.Id}/p-{f.Arquivo}\" alt=\"{H(f.Legenda)}\" loading=\"lazy\"></a>");
                            c.Append("</div></section>\n");
                            break;
                        }
                    case "contato":
                        {
                            if (!Tem(s.Contato)) return "";
                            var mail = Regex.Match(s.Contato, @"[\w.+-]+@[\w-]+(\.[\w-]+)+");
                            c.Append($"<section class=\"pt-caixa pt-contato\"><h2 class=\"pt-faixa\">✉ Contato</h2><p>{Linhas(s.Contato)}</p>");
                            if (mail.Success) c.Append($"<p><a class=\"botao\" href=\"mailto:{H(mail.Value)}\">✉ Escrever</a></p>");
                            c.Append("</section>\n");
                            break;
                        }
                    case "produto":
                        {
                            if (!Tem(b.Titulo)) return "";
                            imagensBloco.TryGetValue(b.Imagem ?? "", out var src);
                            var gh = Regex.Match(b.Link ?? "", @"^https://github\.com/([A-Za-z0-9_.-]+)/([A-Za-z0-9_.-]+?)(?:\.git)?/?(?:[#?].*)?$");
                            var repo = gh.Success ? gh.Groups[1].Value + "/" + gh.Groups[2].Value : "";
                            var botao = repo != "" ? $"<a class=\"botao pt-baixar\" href=\"https://github.com/{H(repo)}/releases/latest\" target=\"_blank\" rel=\"noopener\">⬇ Baixar a última versão</a><span class=\"pt-versao\"></span>"
                                : b.Link != "" ? $"<a class=\"botao\" href=\"{H(b.Link)}\"{(b.Link.StartsWith("http") ? " target=\"_blank\" rel=\"noopener\"" : "")}>Conhecer →</a>" : "";
                            return $"<section class=\"pt-caixa pt-produto\"{(repo != "" ? $" data-repo=\"{H(repo)}\"" : "")}>{(src != null ? $"<img class=\"pt-produto-icone\" src=\"{H(src)}\" alt=\"\">" : "<span class=\"pt-produto-icone sem\" aria-hidden=\"true\">📦</span>")}"
                                + $"<div class=\"pt-produto-txt\"><h2>{H(b.Titulo)}</h2>{(Tem(b.Texto) ? Marcacao(b.Texto) : "")}<p class=\"pt-produto-acoes\">{botao}</p></div></section>\n";
                        }
                    case "parceiros":
                        {
                            var itens = (b.Texto ?? "").Split('\n').Select(x => x.Trim()).Where(x => x != "").Take(60).Select(x =>
                            {
                                var p = x.Split('|', 2); var nome = p[0].Trim(); var link = p.Length > 1 ? LinkSeguro(p[1].Trim()) : "";
                                return link != "" ? $"<li><a href=\"{H(link)}\"{(link.StartsWith("http") ? " target=\"_blank\" rel=\"noopener\"" : "")}>{H(nome)}</a></li>" : $"<li>{H(nome)}</li>";
                            }).ToList();
                            if (itens.Count == 0) return "";
                            return $"<section class=\"pt-secao pt-parceiros-sec\"><h2 class=\"pt-faixa\">{H(Tem(b.Titulo) ? b.Titulo : "🤝 Parceiros")}</h2><ul class=\"pt-parceiros{(b.Variante == "lista" ? " lista" : "")}\">{string.Concat(itens)}</ul></section>\n";
                        }
                    case "livro" when !TiposSite.Paroquia(s):
                        if (pub.Count == 0) return "";
                        c.Append($"<section class=\"pt-secao pt-livro\"><h2 class=\"pt-faixa\">{H(BlocosDe(s).First(x => x.id == "livro").nome)}</h2><div class=\"cartoes{faixa}\">");
                        foreach (var e in pub.OrderByDescending(e => e.Publicada).Take(Qtd(b))) c.Append(Cartao(s, e, ""));
                        c.Append($"</div><p class=\"mais\"><a href=\"{TiposSite.ArquivoLivro(s)}\">{H(TiposSite.Livro(s))}: todos os posts →</a></p></section>\n");
                        break;
                    case "livro":
                        // quando o Livro Tombo estiver pronto
                        if (!s.LivroDestaque || pub.Count == 0) return "";
                        c.Append($"<section class=\"pt-secao pt-livro\"><h2 class=\"pt-faixa\">📜 Livro Tombo · a história da paróquia</h2><div class=\"cartoes{faixa}\">");
                        foreach (var e in pub.OrderByDescending(e => e.Publicada).Take(Qtd(b))) c.Append(Cartao(s, e, ""));
                        c.Append("</div><p class=\"mais\"><a href=\"livro-tombo.html\">Conheça a história da paróquia →</a></p></section>\n");
                        break;
                    case "noticias":
                        {
                            var fontes = s.FontesNoticias;
                            var nots = noticiasAtual.Where(n => fontes.Contains(n.Fonte)).OrderByDescending(n => n.Data).Take(Qtd(b)).ToList();
                            if (nots.Count == 0) return "";
                            c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">🌍 Notícias da Igreja</h2><ul class=\"pt-noticias\">");
                            foreach (var n in nots) c.Append(ItemNoticia(n));
                            c.Append("</ul><p class=\"pt-fonte\">Manchetes dos sites citados; a notícia abre no site de origem.</p></section>\n");
                            break;
                        }
                    case "padroeiro": return CaixaPadroeiro(s, true);
                    case "celebracoes": return ProximasCelebracoes(Qtd(b), 5 * Qtd(b), areas.Contains("comunidades"));
                    case "agenda":
                        {
                            // os eventos com cartaz já estão em "Vem aí" (se esse bloco estiver na página)
                            var semCartaz = agendaAtual.Where(e => !Ver("eventos") || !cartazes.Contains(e)).Take(Qtd(b)).ToList();
                            if (semCartaz.Count == 0) return "";
                            c.Append("<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🗓 Agenda</h2><ul class=\"pt-agenda\">");
                            foreach (var e in semCartaz)
                            {
                                var d = Dia(e.Data);
                                c.Append($"<li data-fim=\"{e.Fim}\"><span class=\"evento-dia\"><b>{d.Day}</b>{H(d.ToString("MMM", pt).TrimEnd('.'))}</span><span><b>{H(e.Titulo)}</b><small>{H(QuandoEvento(e))}{(e.Local != "" ? " · " + H(e.Local) : "")}</small></span></li>");
                            }
                            c.Append("</ul>");
                            if (areas.Contains("agenda")) c.Append("<p class=\"mais\"><a href=\"agenda.html\">Agenda completa →</a></p>");
                            if (areas.Contains("calendario")) c.Append("<p class=\"mais\"><a href=\"calendario.html\">📅 Calendário (e assinar no celular) →</a></p>");
                            c.Append("</section>\n");
                            break;
                        }
                    case "comunidades": return CaixaComunidades(areas.Contains("comunidades"));
                    case "visita":
                        if (comunidadesAtual.Locais.Count == 0 && Tem(s.Endereco))
                            c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">📍 Venha nos visitar</h2><p>{Linhas(s.Endereco)}</p><p><a href=\"{Mapa(s)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p></section>\n");
                        break;
                    case "horarios":
                        if (Tem(s.Horarios) && comunidadesAtual.Semana.Count == 0)
                            c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🕒 Horários</h2><p>{Linhas(s.Horarios)}</p></section>\n");
                        break;
                    case "dizimo":
                        if (!Tem(s.Pix) && !Tem(s.DizimoTexto)) return "";
                        c.Append("<section class=\"pt-caixa pt-dizimo\"><h2 class=\"pt-faixa\">🙏 Dízimo e ofertas</h2>");
                        if (Tem(s.DizimoTexto)) c.Append($"<p>{H(TextoPuro(s.DizimoTexto, 160))}</p>");
                        if (qr != null) c.Append($"<img class=\"pt-qr\" src=\"{qr}\" alt=\"QR code do Pix da paróquia\" loading=\"lazy\">");
                        c.Append(CaixaPix(s));
                        if (areas.Contains("dizimo")) c.Append("<p class=\"mais\"><a href=\"dizimo.html\">Saiba mais →</a></p>");
                        c.Append("</section>\n");
                        break;
                    case "secretaria":
                        if (Tem(s.Secretaria))
                            c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🏛 Secretaria paroquial</h2><p>{Linhas(s.Secretaria)}</p>{(Tem(s.Contato) ? $"<p>{Linhas(s.Contato)}</p>" : "")}</section>\n");
                        break;
                }
                return c.ToString();
            }
            // o bloco com os ajustes: título trocado, só num aparelho, só entre duas datas (o site é estático: o navegador confere o dia)
            string Bloco(BlocoCfg b)
            {
                if (b.Ate != "" && string.CompareOrdinal(b.Ate, hoje) < 0) return "";   // já passou
                if (!Permitido(s, b.Id)) return "";   // (30/12/2026) bloco de outro tipo de site (ex.: as redes da paróquia num site pessoal)
                var h = Conteudo(b); if (h == "") return "";
                if (b.Titulo != "" && !BlocosNovos.Any(n => n.id == TipoBloco(b.Id))) h = new Regex("<h2 class=\"pt-faixa\">.*?</h2>").Replace(h, $"<h2 class=\"pt-faixa\">{H(b.Titulo)}</h2>", 1);
                if (b.Aparelho != "") h = $"<div class=\"pt-so-{b.Aparelho}\">{h}</div>";
                if (b.Celular == "topo") h = $"<div class=\"pt-cel-topo\">{h}</div>";
                if (b.De != "" || b.Ate != "")
                    h = $"<div class=\"pt-quando\"{(b.De != "" ? $" data-mostrar-de=\"{b.De}\"" : "")}{(b.Ate != "" ? $" data-mostrar-ate=\"{b.Ate}\"" : "")}{(!marcar && b.De != "" && string.CompareOrdinal(b.De, hoje) > 0 ? " hidden" : "")}>{h}</div>";
                if (marcar) h = $"<div class=\"est-bloco\" data-bloco=\"{b.Id}\">{h}</div>";
                return h;
            }
            string Coluna(List<BlocoCfg> col) => string.Concat(col.Select(Bloco));

            // (F3) "subir no celular": no celular as colunas se desfazem e o bloco marcado vai para o alto
            var pagina = new StringBuilder(naPagina.Values.Any(b => b.Celular == "topo") ? "<div class=\"portal cel-ordem\">\n" : "<div class=\"portal\">\n");
            foreach (var l in linhas)
            {
                var cols = l.Colunas.Select(Coluna).ToList();
                if (l.Molde == "1") { pagina.Append(cols[0]); continue; }
                if (cols.All(x => x == "")) continue;
                // o tipo de cada coluna: a larga (principal), a estreita (lateral, como a do portal de fábrica) ou meio a meio
                var tipos = l.Molde == "2-1" ? new[] { "principal", "lado" } : l.Molde == "1-2" ? new[] { "lado", "principal" } : cols.Select(_ => "col").ToArray();
                string Elemento(int i) => tipos[i] == "lado" ? $"<aside class=\"pt-lateral\">\n{cols[i]}</aside>" : $"<div class=\"{(tipos[i] == "principal" ? "pt-principal" : "pt-col")}\">\n{cols[i]}</div>\n";
                var cheias = Enumerable.Range(0, cols.Count).Where(i => cols[i] != "").ToList();
                if (cheias.Count == 1)
                    // sem nada nas outras colunas, a que tem blocos fica com a largura toda
                    pagina.Append(tipos[cheias[0]] == "lado" ? "<div class=\"pt-colunas sem-principal\">" : "<div class=\"pt-colunas sem-lado\">").Append(Elemento(cheias[0])).Append("</div>\n");
                else
                {
                    pagina.Append(l.Molde == "2-1" ? "<div class=\"pt-colunas\">" : $"<div class=\"pt-colunas m-{l.Molde}\">");
                    for (int i = 0; i < cols.Count; i++) pagina.Append(Elemento(i));
                    pagina.Append("</div>\n");
                }
            }
            pagina.Append("</div>\n");
            pagina.Append("<script>document.querySelectorAll('.pt-agenda li[data-fim]').forEach(e=>{const h=new Date(),p=n=>String(n).padStart(2,'0');if(e.dataset.fim<h.getFullYear()+'-'+p(h.getMonth()+1)+'-'+p(h.getDate()))e.remove()})</script>");
            if (naPagina.Values.Any(b => b.De != "" || b.Ate != "") && !marcar)
                pagina.Append("<script>(()=>{const h=new Date(),p=n=>String(n).padStart(2,'0'),d=h.getFullYear()+'-'+p(h.getMonth()+1)+'-'+p(h.getDate());document.querySelectorAll('.pt-quando').forEach(e=>{const a=e.dataset.mostrarDe,b=e.dataset.mostrarAte;if(b&&d>b)e.remove();else if(!a||d>=a)e.hidden=false})})()</script>");
            if (naPagina.Values.Any(b => TipoBloco(b.Id) == "contagem"))
                pagina.Append("<script>document.querySelectorAll('.pt-contagem[data-alvo]').forEach(e=>{const h=new Date();h.setHours(0,0,0,0);const a=new Date(e.dataset.alvo+'T00:00:00'),n=Math.round((a-h)/864e5);if(n<0){e.remove();return}e.querySelector('.pt-conta').innerHTML=n===0?'<b>É hoje!</b>':'Faltam <b>'+n+'</b> '+(n===1?'dia':'dias')})</script>");
            // (30/12/2026) 📦 programa com repositório no GitHub: o navegador pergunta qual é a última versão e o botão baixa o instalador
            // direto (sem resposta, o botão continua levando à página da última versão)
            if (naPagina.Values.Any(b => TipoBloco(b.Id) == "produto") && !marcar)
                pagina.Append("<script>document.querySelectorAll('.pt-produto[data-repo]').forEach(s=>fetch('https://api.github.com/repos/'+s.dataset.repo+'/releases/latest').then(r=>r.ok?r.json():null).then(j=>{if(!j)return;const a=(j.assets||[]).find(x=>/\\.(exe|msi|zip|dmg|apk|appimage)$/i.test(x.name)),b=s.querySelector('.pt-baixar'),v=s.querySelector('.pt-versao');if(a&&b)b.href=a.browser_download_url;if(v&&j.tag_name)v.textContent='versão '+j.tag_name.replace(/^v/i,'')}).catch(()=>{}))</script>");
            if (marcar) pagina.Append(ScriptEstudio);
            return pagina.ToString();
        }

        // ---------------------------------------------------------------- área "Comunidades e horários"
        static string PaginaComunidades(SiteCfg s)
        {
            // (24/12/2026) com a área 🕒 Horário de missas ligada (perfil "Portal do pároco"), os horários ficam lá e aqui fica a
            // comunidade: onde fica e um pouco da história (texto da Pascom, por comunidade)
            var separado = AreasDo(s).Contains("missas");
            var c = new StringBuilder(separado
                ? $"<section class=\"folha\"><h1>{H(NomeMenu(s, "comunidades"))}</h1><p class=\"intro\">A Matriz e as comunidades da paróquia: onde ficam e um pouco da história de cada uma.</p></section>\n"
                : "<section class=\"folha\"><h1>Comunidades e horários</h1><p class=\"intro\">A Matriz e as capelas da paróquia, com o endereço e as celebrações de cada semana. Mudanças de horário aparecem em “Próximas celebrações”.</p></section>\n");
            c.Append("<div class=\"pt-colunas\"><div class=\"pt-principal\"><div class=\"pt-comunidades\">");
            foreach (var l in comunidadesAtual.Locais)
            {
                var cel = separado ? new List<CelebracaoSite>() : comunidadesAtual.Semana.Where(x => x.LocalId == l.Id).ToList();
                c.Append($"<article class=\"pt-comunidade\" id=\"c-{H(l.Id)}\" style=\"--cor-local:{(l.Cor != "" ? l.Cor : "var(--rubrica)")}\">");
                c.Append($"{Chapeu(l.Tipo == "Outro" ? "Comunidade" : l.Tipo)}<h2>{H(l.Nome)}</h2>");
                if (l.Padroeiro != "") c.Append($"<p class=\"pt-padroeiro\">{Comunidades.TituloPadroeiro(l.Padroeiro)}: {H(l.Padroeiro)}{(l.PadroeiroDia != "" ? " · festa em " + DiaMes(l.PadroeiroDia) : "")}</p>");
                if (l.Endereco != "") c.Append($"<p>📍 {H(l.Endereco)} · <a href=\"{MapaDe(l)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p>");
                if (s.HistoriaComunidades != null && s.HistoriaComunidades.TryGetValue(l.Id, out var hist) && Tem(hist)) c.Append($"<div class=\"texto pt-com-historia\">{Marcacao(hist)}</div>");
                else if (separado && EmPrevia) c.Append("<p class=\"dica-previa\">✍ Ainda sem a história desta comunidade (em 🪄 Montar o site → Conteúdo). Só aparece aqui na prévia.</p>");
                if (separado && comunidadesAtual.Semana.Any(x => x.LocalId == l.Id && x.Tipo == "Missa")) c.Append($"<p class=\"mais\"><a href=\"horario-de-missas.html#c-{H(l.Id)}\">🕒 Horário das missas →</a></p>");
                if (cel.Count > 0)
                {
                    c.Append("<table class=\"pt-horarios\"><tbody>");
                    foreach (var g in cel.GroupBy(x => x.Dia).OrderBy(g => g.Key))
                        c.Append($"<tr><th>{Comunidades.NomeDia(g.Key)}</th><td>{string.Join("<br>", g.Select(x => $"<b>{HoraTxt(x.Hora)}</b> {H(Comunidades.NomeTipo(x.Tipo))}{(Comunidades.Complemento(x) is var cx && cx != "" ? $" <small>({cx})</small>" : "")}"))}</td></tr>");
                    c.Append("</tbody></table>");
                }
                c.Append("</article>");
            }
            var semLocal = separado ? new List<CelebracaoSite>() : comunidadesAtual.Semana.Where(x => x.LocalId == "").ToList();
            if (semLocal.Count > 0)
            {
                c.Append("<article class=\"pt-comunidade\"><h2>Outras celebrações</h2><table class=\"pt-horarios\"><tbody>");
                foreach (var g in semLocal.GroupBy(x => x.Dia).OrderBy(g => g.Key))
                    c.Append($"<tr><th>{Comunidades.NomeDia(g.Key)}</th><td>{string.Join("<br>", g.Select(x => $"<b>{HoraTxt(x.Hora)}</b> {H(Comunidades.NomeTipo(x.Tipo))}{(Comunidades.Complemento(x) is var cx && cx != "" ? $" <small>({cx})</small>" : "")}"))}</td></tr>");
                c.Append("</tbody></table></article>");
            }
            c.Append("</div></div><aside class=\"pt-lateral\">");
            c.Append(ProximasCelebracoes(7, 40, false));
            if (Tem(s.Secretaria)) c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🏛 Secretaria paroquial</h2><p>{Linhas(s.Secretaria)}</p></section>");
            c.Append("</aside></div>");
            return c.ToString();
        }
    }
}
