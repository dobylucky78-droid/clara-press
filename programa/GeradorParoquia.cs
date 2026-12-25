// (24/12/2026) pedidos do pároco para o portal (áudio de 24/12): áreas novas
//  - ⛪ A Paróquia (paroquia.html): a história da paróquia, a congregação que a atende e os padres (textos da Pascom);
//  - 🕒 Horário de missas (horario-de-missas.html): montado sozinho da agenda do MiguelAngelus — a Matriz primeiro, depois as
//    missas nas comunidades, as outras celebrações, as mudanças dos próximos dias e o texto da secretaria;
//  - 🤝 Serviço Social (servico-social.html): o texto do serviço social, o atendimento e as pastorais marcadas como sociais.
// Elas entram pelo perfil "Portal do pároco" (🗂 Perfis do site); o perfil Básico continua igual.
// Área sem texto não aparece no site; na prévia do Estúdio aparece com o aviso do que falta escrever.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace MiguelAngelusPress
{
    static partial class Gerador
    {
        public static readonly string[] AreasNovasParoco = { "paroquia", "missas", "social" };
        static bool EmPrevia => marcarBlocos.Value;
        static string FaltaEscrever(string o) => EmPrevia ? $"<p class=\"dica-previa\">✍ Ainda não escrito: {H(o)} (em 🪄 Montar o site → Conteúdo). Só aparece aqui na prévia.</p>" : "";

        static bool TemParoquia(SiteCfg s) => Tem(s.HistoriaParoquia) || Tem(s.TextoCongregacao) || Tem(s.NossosPadres);
        static bool TemSocial(SiteCfg s) => Tem(s.SocialTexto) || Tem(s.SocialAtendimento) || pastoraisAtual.Any(p => p.P.Social);
        static bool TemMissas(SiteCfg s) => comunidadesAtual.Semana.Count > 0 || Tem(s.Horarios);

        // as celebrações de um lugar, dia a dia (domingo primeiro); "Missa" não se repete quando a tabela é só de missas
        static string TabelaCelebracoes(IEnumerable<CelebracaoSite> cel, bool soMissas, bool comLocal)
        {
            var l = cel.ToList(); if (l.Count == 0) return "";
            var sb = new StringBuilder("<table class=\"pt-horarios\"><tbody>");
            foreach (var g in l.GroupBy(x => x.Dia).OrderBy(g => g.Key))
                sb.Append($"<tr><th>{Comunidades.Dias[g.Key]}</th><td>{string.Join("<br>", g.OrderBy(x => x.Hora).Select(x =>
                    $"<b>{HoraTxt(x.Hora)}</b>{(soMissas ? "" : " " + H(Comunidades.NomeTipo(x.Tipo)))}"
                    + (comLocal && comunidadesAtual.Locais.FirstOrDefault(c => c.Id == x.LocalId) is LocalSite lc ? $" <small>· {H(NomeLocal(lc))}</small>" : "")
                    + (x.Semana != "todas" ? $" <small>({Comunidades.NomeSemana(x.Semana)} {Comunidades.Dias[x.Dia].ToLower()} do mês)</small>" : "")))}</td></tr>");
            return sb.Append("</tbody></table>").ToString();
        }

        static string PaginaMissas(SiteCfg s)
        {
            var c = new StringBuilder($"<section class=\"folha\"><h1>{H(NomeMenu(s, "missas"))}</h1><p class=\"intro\">As Missas na Matriz e nas comunidades da paróquia. Mudanças de horário aparecem em “Mudanças nos próximos dias”.</p></section>\n");
            c.Append("<div class=\"pt-colunas\"><div class=\"pt-principal\">");
            var missas = comunidadesAtual.Semana.Where(x => x.Tipo == "Missa").ToList();
            var m = Matriz();
            if (m != null && missas.Any(x => x.LocalId == m.Id))
                c.Append($"<section class=\"pt-missas-matriz\" id=\"c-{H(m.Id)}\"><h2 class=\"faixa\">⛪ {H(NomeLocal(m))}</h2><div class=\"pt-comunidade\" style=\"--cor-local:{(m.Cor != "" ? m.Cor : "var(--rubrica)")}\">"
                    + (m.Endereco != "" ? $"<p>📍 {H(m.Endereco)} · <a href=\"{MapaDe(m)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p>" : "")
                    + TabelaCelebracoes(missas.Where(x => x.LocalId == m.Id), true, false) + "</div></section>");
            var outras = comunidadesAtual.Locais.Where(l => l != m && missas.Any(x => x.LocalId == l.Id)).ToList();
            if (outras.Count > 0)
            {
                c.Append("<section><h2 class=\"faixa\">Missas nas comunidades</h2><div class=\"pt-comunidades\">");
                foreach (var l in outras)
                    c.Append($"<article class=\"pt-comunidade\" id=\"c-{H(l.Id)}\" style=\"--cor-local:{(l.Cor != "" ? l.Cor : "var(--rubrica)")}\">{Chapeu(l.Tipo == "Outro" ? "Comunidade" : l.Tipo)}<h3>{H(l.Nome)}</h3>"
                        + (l.Endereco != "" ? $"<p>📍 {H(l.Endereco)} · <a href=\"{MapaDe(l)}\" target=\"_blank\" rel=\"noopener\">Ver no mapa →</a></p>" : "")
                        + TabelaCelebracoes(missas.Where(x => x.LocalId == l.Id), true, false) + "</article>");
                c.Append("</div></section>");
            }
            var semLocal = missas.Where(x => x.LocalId == "").ToList();
            if (semLocal.Count > 0) c.Append($"<section><h2 class=\"faixa\">Outras missas</h2><div class=\"pt-comunidade\">{TabelaCelebracoes(semLocal, true, false)}</div></section>");
            var demais = comunidadesAtual.Semana.Where(x => x.Tipo != "Missa").ToList();
            if (demais.Count > 0) c.Append($"<section><h2 class=\"faixa\">Confissões, adoração e outras celebrações</h2><div class=\"pt-comunidade\">{TabelaCelebracoes(demais, false, true)}</div></section>");
            if (Tem(s.Horarios)) c.Append($"<section><h2 class=\"faixa\">Outros horários</h2><div class=\"visita folha\"><div><p>{Linhas(s.Horarios)}</p></div></div></section>");
            if (AreasDo(s).Contains("comunidades")) c.Append($"<p class=\"mais\"><a href=\"comunidades.html\">📍 Conheça as comunidades →</a></p>");
            c.Append("</div><aside class=\"pt-lateral\">");
            c.Append(MudancasProximas());
            c.Append(ProximasCelebracoes(7, 40, false));
            if (Tem(s.Secretaria)) c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">🏛 Secretaria paroquial</h2><p>{Linhas(s.Secretaria)}</p></section>");
            c.Append("</aside></div>");
            return c.ToString();
        }
        // celebrações canceladas ou com outro horário/local nos próximos 14 dias (das exceções da agenda do MA)
        static string MudancasProximas()
        {
            var l = comunidadesAtual.Proximas.Where(o => o.Cancelada || o.Mudou).Take(20).ToList();
            if (l.Count == 0) return "";
            var sb = new StringBuilder("<section class=\"pt-caixa pt-mudancas\"><h2 class=\"pt-faixa\">⚠ Mudanças nos próximos dias</h2><ul>");
            foreach (var o in l)
            {
                var d = DateTime.ParseExact(o.Data, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var lc = comunidadesAtual.Locais.FirstOrDefault(x => x.Id == o.LocalId);
                sb.Append($"<li><b>{H(d.ToString("dddd, d/MM", pt))}</b> · {H(Comunidades.NomeTipo(o.Tipo))}"
                    + (o.Cancelada ? " <span class=\"pt-cancelada\">(não haverá)</span>" : $" às {HoraTxt(o.Hora)}") + (lc != null ? " · " + H(NomeLocal(lc)) : "") + "</li>");
            }
            return sb.Append("</ul></section>").ToString();
        }

        static string PaginaParoquia(SiteCfg s)
        {
            var c = new StringBuilder($"<article class=\"folha area-texto paroquia\"><h1>{H(NomeMenu(s, "paroquia"))}</h1>");
            c.Append($"<p class=\"intro\">{H(s.Paroquia)}{(Tem(s.Congregacao) ? " · atendida pelos " + H(s.Congregacao.Trim()) : "")}</p>");
            c.Append("<h2>Nossa história</h2>" + (Tem(s.HistoriaParoquia) ? $"<div class=\"texto\">{Marcacao(s.HistoriaParoquia)}</div>" : FaltaEscrever("a história da paróquia")));
            c.Append($"<h2>{H(Tem(s.Congregacao) ? s.Congregacao.Trim() : "A congregação")}</h2>" + (Tem(s.TextoCongregacao) ? $"<div class=\"texto\">{Marcacao(s.TextoCongregacao)}</div>" : FaltaEscrever("a história da congregação")));
            c.Append("<h2>Nossos padres</h2>" + (Tem(s.NossosPadres) ? $"<p class=\"padres\">{Linhas(s.NossosPadres)}</p>" : FaltaEscrever("os padres (um por linha)")));
            var links = new List<string>();
            var areas = AreasDo(s);
            if (areas.Contains("livro")) links.Add("<a href=\"livro-tombo.html\">📜 A história completa no Livro Tombo →</a>");
            if (areas.Contains("jubileu")) links.Add($"<a href=\"jubileu.html\">🎉 {H(Tem(s.JubileuTitulo) ? s.JubileuTitulo : "Jubileu")} →</a>");
            if (areas.Contains("comunidades")) links.Add("<a href=\"comunidades.html\">📍 As comunidades →</a>");
            if (links.Count > 0) c.Append("<p class=\"mais paroquia-links\">" + string.Join(" ", links) + "</p>");
            return c.Append("</article>").ToString();
        }

        static string PaginaSocial(SiteCfg s)
        {
            var c = new StringBuilder($"<article class=\"folha area-texto social\"><h1>{H(NomeMenu(s, "social"))}</h1>");
            c.Append(Tem(s.SocialTexto) ? $"<div class=\"texto\">{Marcacao(s.SocialTexto)}</div>" : FaltaEscrever("o texto do serviço social"));
            c.Append("<h2>Atendimento</h2>" + (Tem(s.SocialAtendimento) ? $"<p>{Linhas(s.SocialAtendimento)}</p>" : FaltaEscrever("os dias, horários e como procurar o atendimento")));
            c.Append("</article>");
            var sociais = pastoraisAtual.Where(p => p.P.Social).ToList();
            if (sociais.Count > 0)
            {
                c.Append("<section><h2 class=\"faixa\">Pastorais sociais</h2><div class=\"pastorais\">");
                foreach (var pg in sociais) c.Append(CartaoPastoral(pg));
                c.Append("</div></section>");
            }
            else if (EmPrevia) c.Append("<p class=\"dica-previa\">✍ Nenhuma pastoral marcada como social (em ⛪ Pastorais, marque \"Pastoral social\"). Só aparece aqui na prévia.</p>");
            return c.ToString();
        }
    }
}
