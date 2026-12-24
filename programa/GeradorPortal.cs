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
                + (p.Capa != "" ? $"<span class=\"pt-img\"><img src=\"redes/{H(p.Capa)}\" alt=\"\" loading=\"{(grande ? "eager" : "lazy")}\"></span>" : $"<span class=\"pt-img sem\" aria-hidden=\"true\">{icone}</span>")
                + $"<span class=\"pt-txt\">{Chapeu(icone + " " + nome + tipo, "rede-" + p.Rede)}<span class=\"pt-titulo\">{(Tem(p.Titulo) ? H(p.Titulo) : "Ver a postagem")}</span><span class=\"pt-data\">{DataRede(p.Data)}</span></span></a>";
        }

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
                sb.Append($"<a class=\"gibi-q gibi-q{i + 1}\" href=\"{src}\" target=\"_blank\" rel=\"noopener\" tabindex=\"-1\"><span class=\"gibi-recorte\">"
                    + $"<img src=\"{src}\" alt=\"\" loading=\"lazy\" style=\"width:{P(TirW / TirQW * 100)}%;left:-{P(TirM / TirQW * 100)}%;top:-{P(y / TirQH * 100)}%\"></span></a>");
            }
            sb.Append("</div>");
            if (temPagina) sb.Append("<p class=\"mais\"><a href=\"infantil.html\">Mais tirinhas e vídeos para as crianças →</a></p>");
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

        // ---------------------------------------------------------------- a página inicial
        static string InicioPortal(SiteCfg s, List<Entrada> pub, string qr)
        {
            var areas = AreasDo(s);
            var c = new StringBuilder("<div class=\"portal\">\n");
            var posts = redesAtual.OrderByDescending(p => p.Data).ToList();
            var noAr = aoVivoAtual.FirstOrDefault(l => l.Estado == "aovivo");
            var proxLive = aoVivoAtual.Where(l => l.Estado == "agendada").OrderBy(l => l.Inicio).FirstOrDefault();
            var abertas = campanhasAtual.Where(x => !x.Agradecimento).ToList();

            // ---- manchete
            var usados = new HashSet<PostRede>();
            var man = new StringBuilder();
            if (noAr != null)
                man.Append($"<a class=\"pt-card pt-grande pt-noar\" href=\"{H(noAr.Link)}\" target=\"_blank\" rel=\"noopener\" data-ate=\"{Ate(noAr, 4)}\"><span class=\"pt-img\"><img src=\"https://i.ytimg.com/vi/{H(noAr.Id)}/hqdefault.jpg\" alt=\"\" loading=\"eager\"><span class=\"pt-play\" aria-hidden=\"true\">▶</span></span>"
                    + $"<span class=\"pt-txt\">{Chapeu("● Ao vivo agora", "aovivo")}<span class=\"pt-titulo\">{H(noAr.Titulo)}</span><span class=\"pt-data\">Assistir agora no YouTube →</span></span></a>");
            var comCapa = posts.Where(p => p.Capa != "").ToList();
            var primeira = comCapa.FirstOrDefault() ?? posts.FirstOrDefault();
            if (noAr == null && primeira != null) { man.Append(MancheteRede(primeira, true)); usados.Add(primeira); }
            var lado = posts.Where(p => !usados.Contains(p)).OrderByDescending(p => p.Capa != "").ThenByDescending(p => p.Data).Take(noAr == null ? 2 : 3).OrderByDescending(p => p.Data).ToList();
            foreach (var p in lado) usados.Add(p);
            string destaque = "";
            if (noAr == null && proxLive != null)
                destaque = $"<div class=\"pt-destaque\" data-ate=\"{Ate(proxLive, 3)}\">{Chapeu("📡 Próxima transmissão")}<h3>{H(proxLive.Titulo)}</h3><p>{H(QuandoLive(proxLive))}</p><a class=\"botao\" href=\"{H(proxLive.Link)}\" target=\"_blank\" rel=\"noopener\">Lembrar no YouTube</a></div>";
            else if (abertas.Count > 0)
            {
                var k = abertas[0];
                destaque = $"<a class=\"pt-destaque camp\" href=\"#campanhas\">{(k.Arte != "" ? $"<img src=\"campanhas/{H(k.Arte)}\" alt=\"\">" : "")}{Chapeu("💝 Campanha")}<h3>{H(k.Titulo)}</h3>{(k.Pct > 0 ? $"<div class=\"pt-barra\"><span style=\"width:{Math.Min(100, k.Pct).ToString("0.#", CultureInfo.InvariantCulture)}%\"></span></div>" : "")}<span class=\"botao\">Como ajudar</span></a>";
            }
            else if (CartazesDaVez().FirstOrDefault() is EventoSite ev)
                destaque = $"<a class=\"pt-destaque camp\" href=\"#eventos\"><img src=\"agenda/{H(ev.Cartaz)}\" alt=\"\">{Chapeu("🎉 " + QuandoEvento(ev))}<h3>{H(ev.Titulo)}</h3></a>";
            if (man.Length > 0 || lado.Count > 0)
            {
                c.Append("<section class=\"pt-manchetes\">");
                c.Append(man);
                if (lado.Count > 0) { c.Append("<div class=\"pt-lado\">"); foreach (var p in lado) c.Append(MancheteRede(p, false)); c.Append("</div>"); }
                if (destaque != "") c.Append(destaque);
                c.Append("</section>\n");
            }
            else if (Tem(s.Apresentacao)) c.Append($"<section class=\"apresentacao folha\">{Marcacao(s.Apresentacao)}</section>\n");
            c.Append(FaixaJubileu(s, areas));

            // (24/12/2026) a tirinha do dia logo abaixo do jubileu, DEITADA como gibi (os quadros recortados da imagem em pé);
            // no celular fica a imagem em pé
            if (tirinhasAtual.Count > 0) c.Append(TirinhaDeitada(tirinhasAtual[0], areas.Contains("infantil")));
            c.Append("<div class=\"pt-colunas\"><div class=\"pt-principal\">\n");
            // ---- redes: uma coluna por rede (as mais novas de cada), como as "editorias"
            var resto = posts.Where(p => !usados.Contains(p)).ToList();
            var porRede = new[] { "instagram", "facebook", "youtube" }.Select(r => (r, l: resto.Where(p => p.Rede == r).OrderBy(p => p.Destaque).ThenByDescending(p => p.Data).Take(Redes.PorRede).ToList())).Where(x => x.l.Count > 0).ToList();
            if (porRede.Count > 0)
            {
                c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">📱 Nas redes da paróquia</h2><div class=\"pt-redes\">");
                foreach (var (r, l) in porRede)
                {
                    var (nome, icone) = NomesRede.TryGetValue(r, out var n) ? n : (r, "•");
                    // (23/12, noite) uma faixa por rede, com até 10 postagens, que desliza para o lado
                    c.Append($"<div class=\"pt-rede rede-{r}\"><h3>{icone} {H(nome)} <small>{l.Count} {(l.Count == 1 ? "postagem" : "postagens")} · deslize →</small></h3><div class=\"pt-tira\">");
                    foreach (var p in l) c.Append(MancheteRede(p, false));
                    c.Append("</div></div>");
                }
                c.Append("</div>");
                if (areas.Contains("redes")) c.Append("<p class=\"mais\"><a href=\"redes.html\">Ver todas as postagens →</a></p>");
                c.Append("</section>\n");
            }
            // ---- campanhas
            if (campanhasAtual.Count > 0)
            {
                c.Append("<section class=\"pt-secao\" id=\"campanhas\"><h2 class=\"pt-faixa\">💝 Campanhas</h2><div class=\"pt-campanhas\">");
                foreach (var k in campanhasAtual) c.Append(CartaoCampanha(k, campanhasAtual.Count == 1));
                c.Append("</div></section>\n");
            }
            // ---- eventos com cartaz
            var cartazes = CartazesDaVez();
            if (cartazes.Count > 0)
            {
                c.Append("<section class=\"pt-secao\" id=\"eventos\"><h2 class=\"pt-faixa\">🎉 Vem aí na paróquia</h2><div class=\"pt-cartazes\">");
                foreach (var e in cartazes.Take(6)) c.Append(CartazEvento(e));
                c.Append("</div>");
                if (areas.Contains("agenda")) c.Append("<p class=\"mais\"><a href=\"agenda.html\">Ver a agenda completa →</a></p>");
                c.Append(ScriptPassou).Append("</section>\n");
            }
            // ---- pastorais (como a fila de "colunistas")
            if (pastoraisAtual.Count > 0)
            {
                c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">🤝 Pastorais e movimentos</h2><div class=\"pt-pastorais\">");
                foreach (var pg in pastoraisAtual.OrderBy(pg => pg.Eventos.Count == 0).ThenBy(pg => pg.Eventos.FirstOrDefault()?.Ini).Take(8))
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
            }
            // ---- infantil: os vídeos (a tirinha está lá em cima)
            if (infantilAtual.Count > 0)
            {
                c.Append("<section class=\"pt-secao pt-infantil\"><h2 class=\"pt-faixa\">🧸 Para as crianças</h2><div class=\"inf-inicio\">");
                c.Append("<div class=\"videos-inf um\">" + CartaoInfantil(infantilAtual[0]) + "</div></div>");
                if (areas.Contains("infantil")) c.Append("<p class=\"mais\"><a href=\"infantil.html\">Mais tirinhas e vídeos →</a></p>");
                c.Append("</section>\n");
            }
            // ---- Livro Tombo em destaque (quando estiver pronto)
            if (s.LivroDestaque && pub.Count > 0)
            {
                c.Append("<section class=\"pt-secao pt-livro\"><h2 class=\"pt-faixa\">📜 Livro Tombo · a história da paróquia</h2><div class=\"cartoes\">");
                foreach (var e in pub.OrderByDescending(e => e.Publicada).Take(3)) c.Append(Cartao(s, e, ""));
                c.Append("</div><p class=\"mais\"><a href=\"livro-tombo.html\">Conheça a história da paróquia →</a></p></section>\n");
            }
            // ---- notícias da Igreja
            var fontes = s.FontesNoticias;
            var nots = noticiasAtual.Where(n => fontes.Contains(n.Fonte)).OrderByDescending(n => n.Data).Take(8).ToList();
            if (nots.Count > 0)
            {
                c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">🌍 Notícias da Igreja</h2><ul class=\"pt-noticias\">");
                foreach (var n in nots) c.Append(ItemNoticia(n));
                c.Append("</ul><p class=\"pt-fonte\">Manchetes dos sites citados; a notícia abre no site de origem.</p></section>\n");
            }            c.Append("</div>\n<aside class=\"pt-lateral\">\n");
            c.Append(CaixaPadroeiro(s, true));
            c.Append(ProximasCelebracoes(2, 10, areas.Contains("comunidades")));
            var semCartaz = agendaAtual.Where(e => !cartazes.Contains(e)).Take(5).ToList();
            if (semCartaz.Count > 0)
            {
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
            }
            c.Append(CaixaComunidades(areas.Contains("comunidades")));
            if (comunidadesAtual.Locais.Count == 0 && Tem(s.Endereco))
                c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">📍 Venha nos visitar</h2><p>{Linhas(s.Endereco)}</p><p><a href=\"{Mapa(s)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p></section>\n");
            if (Tem(s.Horarios) && comunidadesAtual.Semana.Count == 0)
                c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🕒 Horários</h2><p>{Linhas(s.Horarios)}</p></section>\n");
            if (Tem(s.Pix) || Tem(s.DizimoTexto))
            {
                c.Append("<section class=\"pt-caixa pt-dizimo\"><h2 class=\"pt-faixa\">🙏 Dízimo e ofertas</h2>");
                if (Tem(s.DizimoTexto)) c.Append($"<p>{H(TextoPuro(s.DizimoTexto, 160))}</p>");
                if (qr != null) c.Append($"<img class=\"pt-qr\" src=\"{qr}\" alt=\"QR code do Pix da paróquia\" loading=\"lazy\">");
                c.Append(CaixaPix(s));
                if (areas.Contains("dizimo")) c.Append("<p class=\"mais\"><a href=\"dizimo.html\">Saiba mais →</a></p>");
                c.Append("</section>\n");
            }
            if (Tem(s.Secretaria))
                c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🏛 Secretaria paroquial</h2><p>{Linhas(s.Secretaria)}</p>{(Tem(s.Contato) ? $"<p>{Linhas(s.Contato)}</p>" : "")}</section>\n");
            c.Append("</aside></div>\n</div>\n");
            c.Append("<script>document.querySelectorAll('.pt-agenda li[data-fim]').forEach(e=>{const h=new Date(),p=n=>String(n).padStart(2,'0');if(e.dataset.fim<h.getFullYear()+'-'+p(h.getMonth()+1)+'-'+p(h.getDate()))e.remove()})</script>");
            return c.ToString();
        }

        // ---------------------------------------------------------------- área "Comunidades e horários"
        static string PaginaComunidades(SiteCfg s)
        {
            var c = new StringBuilder("<section class=\"folha\"><h1>Comunidades e horários</h1><p class=\"intro\">A Matriz e as capelas da paróquia, com o endereço e as celebrações de cada semana. Mudanças de horário aparecem em “Próximas celebrações”.</p></section>\n");
            c.Append("<div class=\"pt-colunas\"><div class=\"pt-principal\"><div class=\"pt-comunidades\">");
            foreach (var l in comunidadesAtual.Locais)
            {
                var cel = comunidadesAtual.Semana.Where(x => x.LocalId == l.Id).ToList();
                c.Append($"<article class=\"pt-comunidade\" style=\"--cor-local:{(l.Cor != "" ? l.Cor : "var(--rubrica)")}\">");
                if (padroeiroImg != null && l == Matriz()) c.Append($"<img class=\"pt-comunidade-img\" src=\"{padroeiroImg}\" alt=\"{H(l.Padroeiro)}\" loading=\"lazy\">");
                c.Append($"{Chapeu(l.Tipo == "Outro" ? "Comunidade" : l.Tipo)}<h2>{H(l.Nome)}</h2>");
                if (l.Padroeiro != "") c.Append($"<p class=\"pt-padroeiro\">Padroeiro(a): {H(l.Padroeiro)}{(l.PadroeiroDia != "" ? " · festa em " + DiaMes(l.PadroeiroDia) : "")}</p>");
                if (l.Endereco != "") c.Append($"<p>📍 {H(l.Endereco)} · <a href=\"{MapaDe(l)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p>");
                if (cel.Count > 0)
                {
                    c.Append("<table class=\"pt-horarios\"><tbody>");
                    foreach (var g in cel.GroupBy(x => x.Dia).OrderBy(g => g.Key))
                        c.Append($"<tr><th>{Comunidades.Dias[g.Key]}</th><td>{string.Join("<br>", g.Select(x => $"<b>{HoraTxt(x.Hora)}</b> {H(Comunidades.NomeTipo(x.Tipo))}{(x.Semana != "todas" ? $" <small>({Comunidades.NomeSemana(x.Semana)} {Comunidades.Dias[x.Dia].ToLower()} do mês)</small>" : "")}"))}</td></tr>");
                    c.Append("</tbody></table>");
                }
                c.Append("</article>");
            }
            var semLocal = comunidadesAtual.Semana.Where(x => x.LocalId == "").ToList();
            if (semLocal.Count > 0)
            {
                c.Append("<article class=\"pt-comunidade\"><h2>Outras celebrações</h2><table class=\"pt-horarios\"><tbody>");
                foreach (var g in semLocal.GroupBy(x => x.Dia).OrderBy(g => g.Key))
                    c.Append($"<tr><th>{Comunidades.Dias[g.Key]}</th><td>{string.Join("<br>", g.Select(x => $"<b>{HoraTxt(x.Hora)}</b> {H(Comunidades.NomeTipo(x.Tipo))}"))}</td></tr>");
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
