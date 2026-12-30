// (30/12/2026) 🧭 Tipos de site: ⛪ Paróquia (como sempre foi), 👤 Pessoal e 🚀 Projeto (empresa, programa, estúdio).
// Nos tipos novos o Livro Tombo vira 📔 Diário (pessoal) ou 🕘 Histórico (projeto), as seções viram categorias e nada fala
// de paróquia (missas, padroeiro, jubileu, liturgia). Os registros continuam iguais: texto, fotos e vídeo do YouTube.
// Fase 1: os nomes, os dados do site e o site gerado; os blocos de cada tipo no Estúdio ficam para a fase 2.
using System.Collections.Generic;
using System.Linq;

namespace MiguelAngelusPress
{
    static class TiposSite
    {
        public static readonly (string id, string nome, string desc)[] Todos =
        {
            ("paroquia", "⛪ Paróquia", "Site da paróquia: Livro Tombo, horários, pastorais, agenda, redes e ao vivo puxados dos outros programas da série."),
            ("pessoal", "👤 Pessoal", "Site de uma pessoa: diário, blog e vlog, com posts de texto, fotos e vídeos."),
            ("projeto", "🚀 Projeto", "Site de um projeto, empresa, programa ou estúdio: histórico, novidades e vídeos."),
        };
        public static string Normal(string t) => t is "pessoal" or "projeto" ? t : "paroquia";
        public static string De(SiteCfg s) => Normal(s?.Tipo);
        public static bool Paroquia(SiteCfg s) => De(s) == "paroquia";

        // como se chama o "Livro Tombo" e as suas partes em cada tipo
        public static string Livro(SiteCfg s) => De(s) switch { "pessoal" => "Diário", "projeto" => "Histórico", _ => "Livro Tombo" };
        public static string Secoes(SiteCfg s) => Paroquia(s) ? "Seções" : "Categorias";
        public static string Secao(SiteCfg s) => Paroquia(s) ? "Seção" : "Categoria";
        public static string Registro(SiteCfg s, int n) => Paroquia(s) ? (n == 1 ? "registro" : "registros") : (n == 1 ? "post" : "posts");
        public static string Conta(SiteCfg s, int n) => n == 0 ? "em preparo" : n + " " + Registro(s, n);

        // as categorias de fábrica dos tipos novos ("acontecimentos" é a de quem não escolhe: existe em todos os tipos)
        public static readonly (string id, string nome, string desc)[] CategoriasPessoal =
        {
            ("acontecimentos", "Dia a dia", "O que vai acontecendo"),
            ("viagens", "Viagens", "Lugares, passeios e descobertas"),
            ("reflexoes", "Reflexões", "Pensamentos, leituras e aprendizados"),
        };
        public static readonly (string id, string nome, string desc)[] CategoriasProjeto =
        {
            ("lancamentos", "Lançamentos", "Versões, produtos e novidades"),
            ("acontecimentos", "Bastidores", "Como o projeto é feito"),
            ("imprensa", "Imprensa", "O que falaram de nós"),
        };
        public static (string id, string nome, string desc)[] Categorias(SiteCfg s) => De(s) switch
        {
            "pessoal" => CategoriasPessoal,
            "projeto" => CategoriasProjeto,
            _ => null,
        };

        // o que o site gerado diz em cada tipo
        public static string IntroLinhaDoTempo(SiteCfg s) => De(s) switch
        {
            "pessoal" => "Os posts do diário em ordem, do mais antigo ao mais recente.",
            "projeto" => "A história do projeto em ordem, do começo até hoje.",
            _ => "Os registros da paróquia em ordem, do mais antigo ao mais recente.",
        };
        public static string Recentes(SiteCfg s) => Paroquia(s) ? "Registros recentes" : "Posts recentes";
        public static string Vazio(SiteCfg s) => Paroquia(s) ? "Os primeiros registros estão sendo preparados." : "Os primeiros posts estão sendo preparados.";
        public static string NomeSobre(SiteCfg s) => De(s) switch { "pessoal" => "Sobre mim", "projeto" => "Sobre o projeto", _ => "Sobre" };

        // dados iniciais de um site novo de cada tipo
        // (fase 2) nos tipos novos a página inicial é montada com blocos; a lista dos posts fica numa página própria
        public static string ArquivoLivro(SiteCfg s) => De(s) == "projeto" ? "historico.html" : "diario.html";

        public static void Iniciar(SiteCfg s, string tipo)
        {
            s.Tipo = Normal(tipo);
            if (Paroquia(s)) return;
            s.Titulo = Livro(s); s.Subtitulo = ""; s.Congregacao = ""; s.Horarios = ""; s.Endereco = "";
            s.Logo = ""; s.Logo2 = ""; s.Logo2Texto = ""; s.Rodape = "";
            s.ImagemPadroeiro = ""; s.JubileuLogo = ""; s.FundoLiturgico = false; s.Modelo = "livro";
            s.Tema = De(s) == "projeto" ? "moderno" : "livro"; s.FonteTitulos = De(s) == "projeto" ? "moderna" : "classica";
        }

        // (fase 3) o código da vitrine do Clara Mídias: aceita o código puro ou um link do Drive com ele; "" se não parece código
        public static string CodigoVitrine(string t)
        {
            t = (t ?? "").Trim();
            var m = System.Text.RegularExpressions.Regex.Match(t, @"(?:[?&]id=|/d/)([A-Za-z0-9_-]{20,80})");
            if (m.Success) return m.Groups[1].Value;
            return System.Text.RegularExpressions.Regex.IsMatch(t, "^[A-Za-z0-9_-]{20,80}$") ? t : "";
        }
        // (fase 3) os tipos novos só têm "Nas redes" com uma vitrine do Mídias
        public static bool TemRedes(SiteCfg s) => s.ModeloParoquia || (!Paroquia(s) && s.VitrineMidias != "");

        // os tipos novos não usam o que é de paróquia (o que estava guardado fica no site.json, só não aparece)
        public static void Arrumar(SiteCfg s)
        {
            s.Tipo = De(s);
            s.Sobre = (s.Sobre ?? "").Replace("\r", "").Trim(); if (s.Sobre.Length > 8000) s.Sobre = s.Sobre[..8000];
            s.VitrineMidias = CodigoVitrine(s.VitrineMidias);
            if (Paroquia(s)) return;
            s.Modelo = "livro"; s.FundoLiturgico = false; s.AppIcone = "";
        }
    }
}
