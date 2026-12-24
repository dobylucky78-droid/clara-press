// (23/12/2026, noite) 🎉 Jubileu (70 anos da paróquia, 1957–2027) e ✠ padroeiro (São José Operário), a pedido do Marcio:
//  - área "Jubileu" (jubileu.html): o selo, a contagem regressiva até a grande celebração, o texto dos preparativos (Pascom),
//    a programação (eventos da Secretaria e encontros das pastorais com as palavras do jubileu no título/descrição),
//    as postagens das redes sobre o jubileu e os 70 anos de história (Livro Tombo);
//  - faixa do jubileu na página inicial (portal e blocos) e a caixa do padroeiro (imagem, nome e a festa).
// O nome e a festa do padroeiro vêm da Matriz na agenda do MiguelAngelus (dá para escrever outro nome no Press).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MiguelAngelusPress
{
    static partial class Gerador
    {
        static string jubileuImg, padroeiroImg;   // caminhos no site (img/...) ou null

        static LocalSite Matriz() => comunidadesAtual.Locais.FirstOrDefault(l => l.Tipo == "Matriz") ?? comunidadesAtual.Locais.FirstOrDefault(l => l.Padroeiro != "");
        static string NomeDoPadroeiro(SiteCfg s) => Tem(s.NomePadroeiro) ? s.NomePadroeiro.Trim() : Matriz()?.Padroeiro ?? "";

        static string SemAcento(string t)
        {
            var n = (t ?? "").Normalize(NormalizationForm.FormD);
            return new string(n.Where(ch => CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
        }
        static bool DoJubileu(SiteCfg s, string texto)
        {
            var t = SemAcento(texto);
            return (s.JubileuPalavras ?? "").Split(',', ';', '\n').Select(p => SemAcento(p.Trim())).Where(p => p.Length >= 3).Any(p => t.Contains(p));
        }
        static List<EventoSite> EventosJubileu(SiteCfg s) =>
            agendaAtual.Where(e => DoJubileu(s, e.Titulo + " " + e.Descricao))
            .Concat(pastoraisAtual.SelectMany(pg => pg.Eventos).Where(e => DoJubileu(s, e.Titulo) && string.CompareOrdinal(e.Fim != "" ? e.Fim : e.Ini, AgendaSite.Hoje) >= 0).Select(ComoEvento))
            .GroupBy(e => e.Id).Select(g => g.First()).OrderBy(e => e.Data).ThenBy(e => e.Hora).ToList();

        // contagem regressiva: o número sai certo no dia da geração e o navegador de quem visita acerta no dia dele
        static string Contagem(SiteCfg s)
        {
            if (!Tem(s.JubileuData)) return "";
            var alvo = Dia(s.JubileuData); var falta = (alvo - Dia(AgendaSite.Hoje)).Days;
            string Txt(int n) => n > 1 ? $"Faltam <b>{n}</b> dias" : n == 1 ? "Falta <b>1</b> dia" : n == 0 ? "<b>É hoje!</b>" : "Celebramos juntos — obrigado!";
            return $"<p class=\"jub-conta\" data-alvo=\"{s.JubileuData}\">{Txt(falta)}</p><p class=\"jub-quando\">{H(char.ToUpper(alvo.ToString("dddd", pt)[0]) + alvo.ToString("dddd, d 'de' MMMM 'de' yyyy", pt).Substring(1))}</p>"
                + "<script>(()=>{document.querySelectorAll('.jub-conta[data-alvo]').forEach(e=>{const [y,m,d]=e.dataset.alvo.split('-').map(Number),h=new Date(),hoje=new Date(h.getFullYear(),h.getMonth(),h.getDate()),"
                + "n=Math.round((new Date(y,m-1,d)-hoje)/864e5);e.innerHTML=n>1?'Faltam <b>'+n+'</b> dias':n==1?'Falta <b>1</b> dia':n==0?'<b>É hoje!</b>':'Celebramos juntos — obrigado!'})})()</script>";
        }

        static string FaixaJubileu(SiteCfg s, List<string> areas)
        {
            if (!s.ModeloParoquia || !(s.Areas?.Contains("jubileu") ?? false) || (jubileuImg == null && !Tem(s.JubileuTexto))) return "";
            var prox = EventosJubileu(s).FirstOrDefault();
            var link = areas.Contains("jubileu");
            return $"<section class=\"jub-faixa\">"
                + (jubileuImg != null ? $"<img class=\"jub-selo\" src=\"{jubileuImg}\" alt=\"Selo: {H(s.JubileuTitulo)}\">" : "")
                + $"<div class=\"jub-txt\">{Chapeu("🎉 Rumo ao jubileu", "jub")}<h2>{H(s.JubileuTitulo)}</h2>{(Tem(s.JubileuSubtitulo) ? $"<p class=\"jub-sub\">{H(s.JubileuSubtitulo)}</p>" : "")}"
                + (Tem(s.JubileuTexto) ? $"<p class=\"jub-resumo\">{H(TextoPuro(s.JubileuTexto, 180))}</p>" : "")
                + (prox != null ? $"<p class=\"jub-prox\">Próximo: <b>{H(prox.Titulo)}</b> · {H(QuandoEvento(prox))}</p>" : "")
                + (link ? "<a class=\"botao\" href=\"jubileu.html\">Acompanhe os preparativos →</a>" : "") + "</div>"
                + (Tem(s.JubileuData) ? $"<div class=\"jub-contador\">{Contagem(s)}</div>" : "")
                + "</section>\n";
        }

        static string CaixaPadroeiro(SiteCfg s, bool lateral)
        {
            var nome = NomeDoPadroeiro(s); var m = Matriz();
            if (padroeiroImg == null && nome == "") return "";
            var festa = m != null && m.PadroeiroDia != "" && (!Tem(s.NomePadroeiro) || s.NomePadroeiro.Trim() == m.Padroeiro) ? DiaMes(m.PadroeiroDia) : "";
            return $"<section class=\"{(lateral ? "pt-caixa " : "")}padroeiro\">"
                + (padroeiroImg != null ? $"<img src=\"{padroeiroImg}\" alt=\"{H(nome == "" ? "Nosso padroeiro" : nome)}\" loading=\"lazy\">" : "")
                + $"<div>{Chapeu("✠ Nosso padroeiro")}{(nome != "" ? $"<h3>{H(nome)}</h3>" : "")}"
                + (festa != "" ? $"<p>Festa em {H(festa)}</p>" : "")
                + (nome != "" ? $"<p class=\"padroeiro-prece\">{H(nome)}, rogai por nós!</p>" : "") + "</div></section>\n";
        }

        static string PaginaJubileu(SiteCfg s, List<Entrada> pub)
        {
            var c = new StringBuilder("<div class=\"portal jub-pagina\">");
            c.Append("<section class=\"jub-capa\">")
             .Append(jubileuImg != null ? $"<img class=\"jub-selo\" src=\"{jubileuImg}\" alt=\"Selo: {H(s.JubileuTitulo)}\">" : "")
             .Append($"<div class=\"jub-txt\">{Chapeu("🎉 " + s.Paroquia)}<h1>{H(s.JubileuTitulo)}</h1>{(Tem(s.JubileuSubtitulo) ? $"<p class=\"jub-sub\">{H(s.JubileuSubtitulo)}</p>" : "")}")
             .Append(Tem(s.JubileuData) ? $"<div class=\"jub-contador\">{Contagem(s)}</div>" : "")
             .Append("</div></section>\n");
            c.Append("<div class=\"pt-colunas\"><div class=\"pt-principal\">");
            if (Tem(s.JubileuTexto)) c.Append($"<section class=\"pt-secao folha jub-texto\"><h2 class=\"pt-faixa\">Os preparativos</h2>{Marcacao(s.JubileuTexto)}</section>\n");
            var evs = EventosJubileu(s);
            c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">🗓 Programação do jubileu</h2>");
            if (evs.Count == 0) c.Append("<p class=\"vazio\">A programação será divulgada aqui, à medida que os eventos forem marcados.</p>");
            else { c.Append("<div class=\"eventos\">"); foreach (var e in evs) c.Append(CartaoEvento(e)); c.Append("</div>").Append(ScriptPassou); }
            c.Append("</section>\n");
            var posts = redesAtual.Where(p => DoJubileu(s, p.Titulo)).OrderByDescending(p => p.Data).Take(9).ToList();
            if (posts.Count > 0)
            {
                c.Append("<section class=\"pt-secao\"><h2 class=\"pt-faixa\">📱 O jubileu nas redes</h2><div class=\"pt-cartazes\">");
                foreach (var p in posts) c.Append(MancheteRede(p, false));
                c.Append("</div></section>\n");
            }
            if (pub.Count > 0)
            {
                c.Append("<section class=\"pt-secao pt-livro\"><h2 class=\"pt-faixa\">📜 70 anos de história</h2><div class=\"cartoes\">");
                foreach (var e in pub.OrderBy(Chave).Take(3)) c.Append(Cartao(s, e, ""));
                c.Append("</div><p class=\"mais\"><a href=\"livro-tombo.html\">A história completa no Livro Tombo →</a></p></section>\n");
            }
            c.Append("</div><aside class=\"pt-lateral\">").Append(CaixaPadroeiro(s, true));
            if (Tem(s.Contato)) c.Append($"<section class=\"pt-caixa\"><h2 class=\"pt-faixa\">Quer ajudar?</h2><p>Fale com a secretaria paroquial:</p><p>{Linhas(s.Contato)}</p></section>");
            c.Append("</aside></div></div>");
            return c.ToString();
        }
    }
}
