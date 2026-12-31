// As entradas do Livro Tombo (registros): rascunho → revisão → publicada.
// No repositório "redação":  rascunhos/<id>.json · entradas/<id>.json (publicadas) · fotos/<id>/<arquivo>.jpg · site.json
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    // mídia de uma entrada: foto, animação (GIF ou vídeo curto, guardados no site) ou vídeo do YouTube (só o link)
    sealed class Foto
    {
        public string Tipo { get; set; } = "foto";       // foto | gif | video | youtube
        public string Url { get; set; } = "";            // youtube: o endereço
        public string Arquivo { get; set; } = "";
        public string Legenda { get; set; } = "";
        public string Credito { get; set; } = "";
    }

    sealed class Entrada
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Data { get; set; } = "";            // "1957", "1957-03" ou "1957-03-19"
        public bool DataAproximada { get; set; }
        public string Secao { get; set; } = "acontecimentos";
        public string Texto { get; set; } = "";
        public List<Foto> Fotos { get; set; } = new List<Foto>();
        public string Fontes { get; set; } = "";
        public bool AConfirmar { get; set; }
        public string Estado { get; set; } = "rascunho";  // rascunho | revisao | publicada
        public string Autor { get; set; } = "";
        public string Revisor { get; set; } = "";
        public string Criada { get; set; } = "";
        public string Atualizada { get; set; } = "";
        public string Publicada { get; set; } = "";
        public string Observacao { get; set; } = "";       // recado do revisor para quem escreveu (não vai para o site)
    }

    sealed class SiteCfg
    {
        // o site é o da paróquia; o funcionamento é o de um livro tombo digital
        public string Paroquia { get; set; } = "Paróquia São José Operário";
        public string Titulo { get; set; } = "Livro Tombo digital";
        public string Subtitulo { get; set; } = "Ilha do Governador · Rio de Janeiro · Missionários da Sagrada Família";
        public string Apresentacao { get; set; } = "";
        public string Endereco { get; set; } = "";       // "Visite-nos" na página inicial
        public string Horarios { get; set; } = "";       // missas e secretaria (texto livre, uma linha por horário)
        public string Dominio { get; set; } = "";
        public string Contato { get; set; } = "";
        public string Congregacao { get; set; } = "Missionários da Sagrada Família";   // quem cuida da paróquia (vazio = não mostra a seção)

        // aparência (editor de layout simplificado). Os valores iniciais são os do primeiro site (SJO);
        // um site novo começa com SiteCfg.Novo(): sem logos e sem congregação.
        public string Tema { get; set; } = "livro";              // livro | azul | verde | vinho | moderno
        public string CorDestaque { get; set; } = "";            // "#rrggbb" (vazio = a do tema)
        public string FonteTitulos { get; set; } = "classica";   // classica | moderna
        public string Logo { get; set; } = "embutido:brasao-paroquia.png";   // topo, capa e rodapé
        public string Logo2 { get; set; } = "embutido:logo-pascom.png";      // rodapé (ex.: logo da Pascom)
        public string Logo2Texto { get; set; } = "Pascom — Pastoral da Comunicação";
        public string Rodape { get; set; } = "Mantido pela Pascom da paróquia";

        // (23/12/2026) montado pelo wizard: "" ou "livro" = só o Livro Tombo (como antes); "paroquia" = site da paróquia com áreas
        public string Modelo { get; set; } = "";
        public List<string> Areas { get; set; } = new List<string>();    // áreas do menu, na ordem (ids de Gerador.AreasCatalogo)
        public List<string> Inicio { get; set; } = new List<string>();   // blocos da página inicial, na ordem (ids de Gerador.BlocosCatalogo)
        public string Secretaria { get; set; } = "";     // atendimento da secretaria (uma linha por horário/telefone)
        public string Sacramentos { get; set; } = "";    // texto da área Sacramentos (batismo, crisma, casamento… e documentos)
        public string DizimoTexto { get; set; } = "";
        public string Pix { get; set; } = "";            // chave PIX da paróquia (é pública: CNPJ, e-mail ou telefone da paróquia)
        public string PixNome { get; set; } = "";        // favorecido, como aparece no banco
        public string PixQr { get; set; } = "";          // imagem do QR (gerada pelo banco), guardada como os logos
        public List<SecaoSite> Secoes { get; set; } = new List<SecaoSite>();   // (23/12/2026) seções do Livro Tombo editadas (vazio = as de fábrica)
        // (23/12/2026, noite) 📰 página inicial em portal (colunas, como site de notícias; as redes sociais na manchete) ou em blocos
        public string Layout { get; set; } = "";         // "" ou "portal" = portal; "blocos" = um bloco embaixo do outro (como antes)
        public List<string> Noticias { get; set; }       // fontes das Notícias da Igreja (null = as de fábrica; vazio = nenhuma)
        public bool LivroDestaque { get; set; }          // o Livro Tombo pronto: entra com destaque no portal
        // (23/12/2026, noite) ✠ padroeiro e 🎉 Jubileu (70 anos da paróquia, 1957–2027): imagens guardadas como os logos
        public string ImagemPadroeiro { get; set; } = "embutido:sao-jose-operario.png";
        public string NomePadroeiro { get; set; } = "";       // vazio = o padroeiro da Matriz na agenda do MiguelAngelus
        public string JubileuLogo { get; set; } = "embutido:jubileu-70-anos.png";
        public string JubileuTitulo { get; set; } = "Jubileu de 70 anos";
        public string JubileuSubtitulo { get; set; } = "1957 – 2027";
        public string JubileuData { get; set; } = "";         // aaaa-mm-dd da grande celebração (contagem regressiva)
        public string JubileuTexto { get; set; } = "";        // os preparativos (texto da Pascom)
        public string JubileuPalavras { get; set; } = "jubileu, 70 anos";   // eventos e postagens com estas palavras entram na página
        // (26/12/2026) 📲 ícone do app do site: "" = o logo principal (brasão); "jubileu" ou "padroeiro" = essas imagens,
        // até AppIconeAte (aaaa-mm-dd; vazio = sem data) — passada a data, volta sozinho ao brasão
        public string AppIcone { get; set; } = "";
        public string AppIconeAte { get; set; } = "";
        public bool FundoLiturgico { get; set; } = true; // laterais do site em degradê até a cor litúrgica do dia (cálculo do MiguelAngelus)
        // (24/12/2026) 🏠 Estúdio do site, fase 1: onde fica cada bloco do portal (vazio = o portal de fábrica)
        public List<BlocoLugar> PortalBlocos { get; set; } = new List<BlocoLugar>();
        // fase 2: as linhas da página (molde de colunas + os blocos de cada coluna, com ajustes). Vazio = vem da fase 1 / de fábrica
        public List<LinhaPortal> PortalLinhas { get; set; } = new List<LinhaPortal>();
        // fase 3: 🎨 aparência além do tema (tokens e CSS avançado). fase 4: 📄 páginas montadas com blocos e 🗓 layouts por época
        public AparenciaCfg Aparencia { get; set; } = new AparenciaCfg();
        public List<PaginaLivre> Paginas { get; set; } = new List<PaginaLivre>();
        public List<EpocaPortal> Epocas { get; set; } = new List<EpocaPortal>();
        // 🧭 menu do site: a ordem é a de Areas; aqui os nomes trocados, o que vai para "Mais ▾" e o que fica fora do menu (a página continua existindo)
        public Dictionary<string, string> MenuNomes { get; set; } = new Dictionary<string, string>();
        public List<string> MenuMais { get; set; } = new List<string>();
        public List<string> MenuFora { get; set; } = new List<string>();
        // (24/12/2026) pedidos do pároco: textos de ⛪ A Paróquia, 🤝 Serviço Social e a história de cada comunidade (conteúdo: vale em todos os perfis)
        public string HistoriaParoquia { get; set; } = "";
        public string TextoCongregacao { get; set; } = "";
        public string NossosPadres { get; set; } = "";       // um por linha ("Pe. Fulano, MSF — pároco")
        public string SocialTexto { get; set; } = "";
        public string SocialAtendimento { get; set; } = "";  // dias, horários e como procurar (uma linha por item)
        public Dictionary<string, string> HistoriaComunidades { get; set; } = new Dictionary<string, string>();   // id do local na agenda do MA → texto
        // (24/12/2026) 🗂 perfis do site: a estrutura (menu, página inicial, épocas, aparência) guardada com um nome. A que está nos
        // campos acima é a ATIVA (a que vai para o site); as outras ficam em Perfis, fora do ar, para ver na prévia, editar e trocar.
        public string PerfilId { get; set; } = "";           // "" = "basico"
        public string PerfilNome { get; set; } = "";         // "" = "Básico"
        public List<PerfilSite> Perfis { get; set; } = new List<PerfilSite>();
        [System.Text.Json.Serialization.JsonIgnore] public bool Portal => ModeloParoquia && Layout != "blocos";
        [System.Text.Json.Serialization.JsonIgnore] public List<string> FontesNoticias => Noticias ?? global::MiguelAngelusPress.Noticias.Padrao.ToList();
        public bool RodapeAtualizado { get; set; } = true; // (31/12/2026) 🕘 "Site atualizado em… às…" no rodapé de todas as páginas
        public bool PublicarSozinho { get; set; } = true; // varredura: com postagens novas das redes, o Press atualiza o site sozinho (se quem estiver logado for revisor)
        [System.Text.Json.Serialization.JsonIgnore] public bool ModeloParoquia => Modelo == "paroquia" && TiposSite.Paroquia(this);
        // (30/12/2026) 🧭 tipo do site: paroquia (o de sempre) | pessoal | projeto (TiposSite.cs). "Sobre" = Sobre mim / Sobre o projeto
        public string Tipo { get; set; } = "paroquia";
        public string Sobre { get; set; } = "";
        // (30/12/2026, fase 3) 📱 código da vitrine de uma conta do Clara Mídias (o arquivo público das redes no Drive daquela conta);
        // vazio = os tipos novos não têm "Nas redes" (nunca leem a nuvem da paróquia)
        public string VitrineMidias { get; set; } = "";

        public static SiteCfg Novo(string nome) => new SiteCfg
        {
            Paroquia = string.IsNullOrWhiteSpace(nome) ? "Nossa paróquia" : nome.Trim(), Subtitulo = "", Congregacao = "",
            Logo = "", Logo2 = "", Logo2Texto = "", Rodape = "",
        };
    }

    // (24/12/2026) 🗂 um perfil guardado (fora do ar): a estrutura do site com um nome
    sealed class PerfilSite
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Criado { get; set; } = "";
        public SiteCfg Estrutura { get; set; } = new SiteCfg();
    }

    // (24/12/2026) um bloco da página inicial em portal: zona = topo | principal | lado | baixo
    sealed class BlocoLugar
    {
        public string Id { get; set; } = "";
        public string Zona { get; set; } = "";
        public bool Oculto { get; set; }
    }

    // (24/12/2026, F2) uma linha da página inicial: molde "1" | "2-1" | "1-2" | "1-1" | "1-1-1" e os blocos de cada coluna
    sealed class LinhaPortal
    {
        public string Molde { get; set; } = "1";
        public List<List<BlocoCfg>> Colunas { get; set; } = new List<List<BlocoCfg>>();
    }
    // um bloco numa coluna, com os ajustes (vazio/0 = o de fábrica)
    sealed class BlocoCfg
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public int Qtd { get; set; }
        public string Variante { get; set; } = "";
        public string Aparelho { get; set; } = "";   // "" = todos | "pc" = só computador | "cel" = só celular
        public string De { get; set; } = "";         // aaaa-mm-dd: só aparece a partir deste dia
        public string Ate { get; set; } = "";        // aaaa-mm-dd: some depois deste dia
        public string Celular { get; set; } = "";    // (F3) "" = na ordem das linhas | "topo" = no celular sobe para o alto da página
        // (F3) blocos novos (texto, banner, botão, vídeo, contagem): o conteúdo fica no próprio bloco
        public string Texto { get; set; } = "";
        public string Link { get; set; } = "";
        public string Imagem { get; set; } = "";     // nome guardado como os logos (layout/)
        public string Data { get; set; } = "";       // aaaa-mm-dd (contagem regressiva; na matéria, o dia dela)
        // (24/12/2026) 📰 matéria da paróquia: fica nas Manchetes por alguns dias (passando à frente das redes) e pode ir para o Livro Tombo
        public bool Manchete { get; set; }
        public int Dias { get; set; }                // quantos dias fica nas Manchetes, contando da Data
        public bool Livro { get; set; }              // gravar também no 📜 Livro Tombo (vai para a revisão)
        public string Registro { get; set; } = "";   // o registro do Livro Tombo criado a partir dela
    }
    // (24/12/2026, F3) 🎨 os "tokens" da aparência (vazio/0 = o do tema) e o CSS avançado do designer
    // uma marca do histórico do Estúdio: o que estava salvo antes de alguém salvar
    sealed class MarcaEstudio { public string Quando { get; set; } = ""; public string Quem { get; set; } = ""; public string Resumo { get; set; } = ""; public SiteCfg Antes { get; set; } }
    sealed class AparenciaCfg
    {
        public string CorApoio { get; set; } = "";   // #rrggbb (detalhes dourados)
        public string CorFundo { get; set; } = "";
        public string CorTexto { get; set; } = "";
        public string FonteTexto { get; set; } = ""; // "" = a do tema | classica | moderna
        public int Cantos { get; set; } = -1;        // px; -1 = o do tema
        public string Sombra { get; set; } = "";     // "" | nenhuma | leve | forte
        public int Largura { get; set; }             // largura do centro do site, px (0 = a do tema)
        public string Css { get; set; } = "";
    }
    // (24/12/2026, F4) 📄 página nova montada com blocos (vai para o menu como "pg-<id>")
    sealed class PaginaLivre
    {
        public string Id { get; set; } = "";         // a-z0-9- : o arquivo é pagina-<id>.html
        public string Titulo { get; set; } = "";
        public string Resumo { get; set; } = "";     // uma frase embaixo do título
        public List<LinhaPortal> Linhas { get; set; } = new List<LinhaPortal>();
    }
    // (24/12/2026, F4) 🗓 layout da página inicial para uma época: pelo tempo litúrgico ou entre duas datas que se repetem todo ano
    sealed class EpocaPortal
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Tempo { get; set; } = "";      // "" | advento | natal | quaresma | pascoa
        public string De { get; set; } = "";         // mm-dd (quando não usa o tempo litúrgico)
        public string Ate { get; set; } = "";        // mm-dd (pode virar o ano: 12-20 até 01-06)
        public bool Ligada { get; set; } = true;
        public List<LinhaPortal> Linhas { get; set; } = new List<LinhaPortal>();
    }

    static class Secoes
    {
        public static readonly (string id, string nome, string desc)[] Todas =
        {
            ("origens", "Origens e fundação", "Como a paróquia começou"),
            ("msf", "Missionários da Sagrada Família", "A congregação fundada pelo Pe. João Batista Berthier e a sua presença aqui"),
            ("parocos", "Párocos e vigários", "Os padres que serviram a comunidade"),
            ("matriz", "A igreja matriz", "A construção, as reformas e o que guarda"),
            ("capelas", "Capelas e comunidades", "As comunidades que formam a paróquia"),
            ("pastorais", "Pastorais e movimentos", "Quem serve e como"),
            ("acontecimentos", "Acontecimentos", "Festas, visitas, celebrações e marcos"),
        };
        public static string Nome(string id) => Todas.FirstOrDefault(s => s.id == id).nome ?? "Acontecimentos";
        public const string PadraoId = "acontecimentos";   // a de quem não escolhe (não pode sair nem ser escondida)
        // as de fábrica deste site: a da congregação só aparece se houver uma (e leva o nome dela)
        public static List<SecaoSite> Padrao(SiteCfg s) => TiposSite.Categorias(s) is { } cats   // (30/12/2026) tipos novos: categorias
            ? cats.Select(x => new SecaoSite { Id = x.id, Nome = x.nome, Desc = x.desc }).ToList()
            : Todas.Select(x =>
        {
            var c = (s.Congregacao ?? "").Trim();
            if (x.id != "msf") return new SecaoSite { Id = x.id, Nome = x.nome, Desc = x.desc };
            return c == "" ? new SecaoSite { Id = x.id, Nome = x.nome, Desc = x.desc, Oculta = true }
                : c == "Missionários da Sagrada Família" ? new SecaoSite { Id = x.id, Nome = x.nome, Desc = x.desc }
                : new SecaoSite { Id = x.id, Nome = c, Desc = "A congregação que cuida da paróquia e a sua presença aqui" };
        }).ToList();
        // (23/12/2026) seções editáveis por site: renomear, reordenar, esconder, criar; o endereço (id) nunca muda
        public static List<SecaoSite> Editaveis(SiteCfg s) => s.Secoes != null && s.Secoes.Count > 0 ? s.Secoes : Padrao(s);
        public static List<(string id, string nome, string desc)> Do(SiteCfg s) => Editaveis(s).Where(x => !x.Oculta).Select(x => (x.Id, x.Nome, x.Desc)).ToList();
        public static bool Visivel(SiteCfg s, string id) => Do(s).Any(x => x.id == id);
        public static string Nome(SiteCfg s, string id) => Editaveis(s).FirstOrDefault(x => x.Id == id)?.Nome ?? Nome(id);
        public static bool Existe(SiteCfg s, string id) => Editaveis(s).Any(x => x.Id == id);

        static string IdDe(string nome)
        {
            var t = new string((nome ?? "").Normalize(System.Text.NormalizationForm.FormD).Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant();
            t = Regex.Replace(t, "[^a-z0-9]+", "-").Trim('-'); if (t.Length > 30) t = t[..30].Trim('-');
            return t == "" ? "secao" : t;
        }
        // confere e arruma a lista que veio da tela; devolve o erro (ou null). emUso = ids com registros (não podem sair)
        public static string Arrumar(SiteCfg s, List<SecaoSite> nova, ICollection<string> emUso)
        {
            nova = (nova ?? new List<SecaoSite>()).Where(x => x != null).ToList();
            if (nova.Count == 0) return "deixe pelo menos uma seção";
            if (nova.Count > 20) return "no máximo 20 seções";
            var antigos = Editaveis(s).Select(x => x.Id).ToHashSet();
            var ids = new HashSet<string>();
            foreach (var x in nova)
            {
                x.Nome = Regex.Replace((x.Nome ?? "").Trim(), @"\s+", " "); x.Desc = Regex.Replace((x.Desc ?? "").Trim(), @"\s+", " ");
                if (x.Nome.Length < 2) return "toda seção precisa de um nome";
                if (x.Nome.Length > 60) return $"nome comprido demais: \"{x.Nome[..30]}…\" (até 60 letras)";
                if (x.Desc.Length > 160) return $"a descrição de \"{x.Nome}\" passa de 160 letras";
                x.Id = (x.Id ?? "").Trim();
                if (x.Id != "" && !antigos.Contains(x.Id)) x.Id = "";   // id que não existia: vira seção nova
                if (x.Id != "" && !ids.Add(x.Id)) return $"a seção \"{x.Nome}\" está repetida";
            }
            // seções novas ganham o endereço pelo nome (sem acento); um endereço de seção apagada pode voltar
            foreach (var x in nova.Where(x => x.Id == ""))
            { var b = IdDe(x.Nome); var id = b; for (int n = 2; ids.Contains(id); n++) id = b + "-" + n; x.Id = id; ids.Add(id); }
            var nomes = nova.GroupBy(x => x.Nome.ToLowerInvariant()).FirstOrDefault(g => g.Count() > 1);
            if (nomes != null) return $"há duas seções com o nome \"{nomes.First().Nome}\"";
            var pad = nova.FirstOrDefault(x => x.Id == PadraoId);
            if (pad == null) return $"a seção \"{Nome(s, PadraoId)}\" não pode sair: é nela que entra o registro sem seção (pode trocar o nome)";
            if (pad.Oculta) return $"a seção \"{pad.Nome}\" não pode ser escondida: é nela que entra o registro sem seção";
            var saiu = (emUso ?? Array.Empty<string>()).Where(id => antigos.Contains(id) && !ids.Contains(id)).ToList();
            if (saiu.Count > 0) return $"a seção \"{Nome(s, saiu[0])}\" tem registros: mude os registros de seção antes, ou só esconda a seção";
            s.Secoes = nova;
            return null;
        }
    }

    sealed class SecaoSite
    {
        public string Id { get; set; } = "";     // endereço da página (secao/<id>.html) — não muda ao renomear
        public string Nome { get; set; } = "";
        public string Desc { get; set; } = "";
        public bool Oculta { get; set; }          // não aparece no menu de seções (os registros continuam na linha do tempo)
    }

    static class Entradas
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { WriteIndented = true };
        static string CacheJson => Path.Combine(Program.PastaSite, "cache", "json");
        public static string PastaFotos => Path.Combine(Program.PastaSite, "fotos");
        static string Agora => DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        static string Quem => Equipe.Logado?.Nome ?? "?";

        // ---------------------------------------------------------------- ler (com cache pelo sha: só baixa o que mudou)
        static async Task<Entrada> LerJson(string caminho, string sha)
        {
            Directory.CreateDirectory(CacheJson);
            var c = Path.Combine(CacheJson, sha + ".json");
            byte[] b = File.Exists(c) ? File.ReadAllBytes(c) : null;
            if (b == null) { b = await Repos.Redacao.Ler(caminho); if (b == null) return null; File.WriteAllBytes(c, b); }
            return JsonSerializer.Deserialize<Entrada>(b);
        }

        // todas: (publicadas, rascunhos) — rascunho de uma publicada = alteração pendente
        public static async Task<(List<Entrada> pub, List<Entrada> ras)> Todas()
        {
            var lista = await Repos.Redacao.Listar();
            if (!Config.Atual.NoDrive && lista.ContainsKey(Nuvem.Marcador)) throw new ErroUsuario("a redação deste site mudou para o Google Drive da paróquia — peça ao administrador um arquivo do site (convite) novo");
            async Task<List<Entrada>> De(string pasta)
            {
                var t = lista.Where(k => k.Key.StartsWith(pasta + "/") && k.Key.EndsWith(".json")).Select(k => LerJson(k.Key, k.Value)).ToList();
                return (await Task.WhenAll(t)).Where(e => e != null).ToList();
            }
            return (await De("entradas"), await De("rascunhos"));
        }

        public static async Task<Entrada> Abrir(string id)
        {
            var b = await Repos.Redacao.Ler($"rascunhos/{id}.json") ?? await Repos.Redacao.Ler($"entradas/{id}.json");
            if (b == null) return null;
            var e = JsonSerializer.Deserialize<Entrada>(b);
            await BaixarFotos(e);
            return e;
        }

        public static async Task BaixarFotos(Entrada e)
        {
            var pasta = Path.Combine(PastaFotos, e.Id); Directory.CreateDirectory(pasta);
            foreach (var f in e.Fotos)
            {
                if (f.Tipo == "youtube" || f.Arquivo == "") continue;
                var local = Path.Combine(pasta, f.Arquivo);
                if (File.Exists(local)) continue;
                var b = await Repos.Redacao.Ler($"fotos/{e.Id}/{f.Arquivo}");
                if (b != null) File.WriteAllBytes(local, b);
            }
        }

        // ---------------------------------------------------------------- novo id: ano + título (sem acento)
        public static string Slug(string s, int max = 50)
        {
            var n = (s ?? "").Normalize(NormalizationForm.FormD); var sb = new StringBuilder();
            foreach (var ch in n)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
                var c = char.ToLowerInvariant(ch);
                if (c >= 'a' && c <= 'z' || c >= '0' && c <= '9') sb.Append(c);
                else if (sb.Length > 0 && sb[^1] != '-') sb.Append('-');
            }
            var r = sb.ToString().Trim('-');
            return r.Length > max ? r.Substring(0, max).Trim('-') : r;
        }
        static async Task<string> NovoId(Entrada e)
        {
            var ano = e.Data.Length >= 4 ? e.Data.Substring(0, 4) : "sem-data";
            var bas = ano + "-" + (Slug(e.Titulo) is string s && s != "" ? s : "registro");
            var existentes = (await Repos.Redacao.Listar()).Keys.Select(k => Path.GetFileNameWithoutExtension(k)).ToHashSet();
            var id = bas; for (int i = 2; existentes.Contains(id); i++) id = bas + "-" + i;
            return id;
        }

        public static string ValidarData(string d)
        {
            d = (d ?? "").Trim();
            if (d == "") return "falta a data (pode ser só o ano, ex.: 1957)";
            var ok = DateTime.TryParseExact(d, new[] { "yyyy", "yyyy-MM", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
            return ok ? null : "a data deve ser 1957, 1957-03 ou 1957-03-19";
        }

        // ---------------------------------------------------------------- salvar rascunho (ou mandar para revisão)
        public static async Task<Entrada> Salvar(Entrada e, bool paraRevisao)
        {
            if (string.IsNullOrWhiteSpace(e.Titulo)) throw new ErroUsuario("falta o título");
            if (ValidarData(e.Data) is string ed) throw new ErroUsuario(ed);
            e.Titulo = e.Titulo.Trim(); e.Data = e.Data.Trim();
            if (!Secoes.Existe(await LerSite(), e.Secao ?? "")) e.Secao = Secoes.PadraoId;   // seção que não existe (mais) neste site
            bool novo = string.IsNullOrEmpty(e.Id);
            if (novo) { e.Id = await NovoId(e); e.Criada = Agora; e.Autor = Quem; Fotos.MoverNovas(e); }
            e.Estado = paraRevisao ? "revisao" : "rascunho";
            e.Atualizada = Agora;
            var mud = new Dictionary<string, byte[]> { [$"rascunhos/{e.Id}.json"] = JsonSerializer.SerializeToUtf8Bytes(e, js) };
            // fotos novas (as que estão só neste computador)
            var noRepo = await Repos.Redacao.Listar($"fotos/{e.Id}");
            foreach (var f in e.Fotos)
            {
                if (f.Tipo == "youtube" || f.Arquivo == "") continue;
                var cam = $"fotos/{e.Id}/{f.Arquivo}";
                if (noRepo.ContainsKey(cam)) continue;
                var local = Path.Combine(PastaFotos, e.Id, f.Arquivo);
                if (File.Exists(local)) mud[cam] = File.ReadAllBytes(local);
            }
            await Repos.Redacao.Gravar(mud, (paraRevisao ? "Para revisão: " : "Rascunho: ") + e.Titulo, Quem);
            return e;
        }

        // ---------------------------------------------------------------- aprovar e publicar (revisor)
        public static async Task Publicar(string id, Action<string> andamento)
        {
            if (Equipe.Logado?.PodePublicar != true) throw new ErroUsuario("só revisores publicam");
            var b = await Repos.Redacao.Ler($"rascunhos/{id}.json") ?? throw new ErroUsuario("não achei o rascunho");
            var e = JsonSerializer.Deserialize<Entrada>(b);
            e.Estado = "publicada"; e.Revisor = Quem; e.Publicada = Agora; e.Observacao = "";
            var mud = new Dictionary<string, byte[]>
            {
                [$"entradas/{id}.json"] = JsonSerializer.SerializeToUtf8Bytes(e, js),
                [$"rascunhos/{id}.json"] = null,
            };
            // fotos que saíram da entrada: apagar
            var usadas = e.Fotos.Select(f => $"fotos/{id}/{f.Arquivo}").ToHashSet();
            foreach (var k in (await Repos.Redacao.Listar($"fotos/{id}")).Keys) if (!usadas.Contains(k)) mud[k] = null;
            andamento?.Invoke("guardando o registro aprovado…");
            await Repos.Redacao.Gravar(mud, "Publicado: " + e.Titulo, Quem);
            await Gerador.PublicarSite(andamento, "Publicado: " + e.Titulo);
        }

        public static async Task Devolver(string id, string observacao)
        {
            if (Equipe.Logado?.PodePublicar != true) throw new ErroUsuario("só revisores devolvem");
            var b = await Repos.Redacao.Ler($"rascunhos/{id}.json") ?? throw new ErroUsuario("não achei o rascunho");
            var e = JsonSerializer.Deserialize<Entrada>(b);
            e.Estado = "rascunho"; e.Observacao = (observacao ?? "").Trim(); e.Atualizada = Agora;
            await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { [$"rascunhos/{id}.json"] = JsonSerializer.SerializeToUtf8Bytes(e, js) }, "Devolvido para ajustes: " + e.Titulo, Quem);
        }

        public static async Task Despublicar(string id, Action<string> andamento)
        {
            if (Equipe.Logado?.PodePublicar != true) throw new ErroUsuario("só revisores tiram registros do site");
            var b = await Repos.Redacao.Ler($"entradas/{id}.json") ?? throw new ErroUsuario("não achei o registro publicado");
            var e = JsonSerializer.Deserialize<Entrada>(b);
            e.Estado = "rascunho"; e.Atualizada = Agora;
            var mud = new Dictionary<string, byte[]> { [$"entradas/{id}.json"] = null };
            if (await Repos.Redacao.Ler($"rascunhos/{id}.json") == null) mud[$"rascunhos/{id}.json"] = JsonSerializer.SerializeToUtf8Bytes(e, js);
            await Repos.Redacao.Gravar(mud, "Tirado do site: " + e.Titulo, Quem);
            await Gerador.PublicarSite(andamento, "Tirado do site: " + e.Titulo);
        }

        // apaga o rascunho; se a entrada nunca foi publicada, apaga também as fotos
        public static async Task ExcluirRascunho(string id)
        {
            var b = await Repos.Redacao.Ler($"rascunhos/{id}.json") ?? throw new ErroUsuario("não achei o rascunho");
            var e = JsonSerializer.Deserialize<Entrada>(b);
            if (Equipe.Logado?.PodePublicar != true && e.Autor != Quem) throw new ErroUsuario("só quem escreveu (ou um revisor) pode apagar este rascunho");
            var mud = new Dictionary<string, byte[]> { [$"rascunhos/{id}.json"] = null };
            var pub = await Repos.Redacao.Ler($"entradas/{id}.json");
            var usadas = pub == null ? new HashSet<string>() : JsonSerializer.Deserialize<Entrada>(pub).Fotos.Select(f => $"fotos/{id}/{f.Arquivo}").ToHashSet();
            foreach (var k in (await Repos.Redacao.Listar($"fotos/{id}")).Keys) if (!usadas.Contains(k)) mud[k] = null;
            await Repos.Redacao.Gravar(mud, "Rascunho apagado: " + e.Titulo, Quem);
        }

        // ---------------------------------------------------------------- site.json
        public static async Task<SiteCfg> LerSite()
        {
            var b = await Repos.Redacao.Ler("site.json");
            var s = b == null ? new SiteCfg() : JsonSerializer.Deserialize<SiteCfg>(b) ?? new SiteCfg();
            if (!Repos.ModoLocal) Sites.Renomear(s.Paroquia);   // a lista de sites mostra o nome da paróquia
            return s;
        }
        // primeiro site.json de um site novo (só se a redação ainda não tiver um)
        public static async Task IniciarSite(string nome, string tipo = "")
        {
            if (await Repos.Redacao.Ler("site.json") != null) return;
            var s = SiteCfg.Novo(nome); TiposSite.Iniciar(s, tipo);   // (30/12/2026) 🧭 tipo escolhido na configuração
            await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["site.json"] = JsonSerializer.SerializeToUtf8Bytes(s, js) }, "Site novo: " + nome, "Clara Press");
        }

        // logos: reduz (lado maior 600, mantém o fundo transparente), guarda na redação em layout/ e no cache local
        public static string PastaLayout => Path.Combine(PastaFotos, "_layout");
        public static async Task<string> NovoLogo(string origem, int lado = 600)
        {
            if (Equipe.Logado?.Designer != true) throw new ErroUsuario("só o administrador ou o designer muda a aparência do site");
            var ext = Path.GetExtension(origem).ToLowerInvariant();
            if (!new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif" }.Contains(ext)) throw new ErroUsuario("use uma imagem PNG (de preferência com fundo transparente) ou JPG");
            byte[] png;
            using (var img = System.Drawing.Image.FromFile(origem))
            {
                double k = Math.Min(1.0, (double)lado / Math.Max(img.Width, img.Height));
                int w = Math.Max(1, (int)(img.Width * k)), h = Math.Max(1, (int)(img.Height * k));
                using var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = System.Drawing.Graphics.FromImage(bmp)) { g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic; g.Clear(System.Drawing.Color.Transparent); g.DrawImage(img, 0, 0, w, h); }
                using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png); png = ms.ToArray();
            }
            var nome = "logo-" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".png";
            Directory.CreateDirectory(PastaLayout); File.WriteAllBytes(Path.Combine(PastaLayout, nome), png);
            await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["layout/" + nome] = png }, "Logo novo", Quem);
            return nome;
        }
        public static async Task<byte[]> LerLogo(string nome)
        {
            if (string.IsNullOrWhiteSpace(nome)) return null;
            if (nome.StartsWith("embutido:")) { var e = Path.Combine(Program.Pasta, "modelo-site", "img", nome.Substring(9)); return File.Exists(e) ? File.ReadAllBytes(e) : null; }
            var local = Path.Combine(PastaLayout, nome);
            if (File.Exists(local)) return File.ReadAllBytes(local);
            var b = await Repos.Redacao.Ler("layout/" + nome);
            if (b != null) { Directory.CreateDirectory(PastaLayout); File.WriteAllBytes(local, b); }
            return b;
        }

        public static async Task SalvarSite(SiteCfg s)
        {
            if (Equipe.Logado?.Admin != true) throw new ErroUsuario("só o administrador muda os dados do site");
            await Gravar(s, "Dados do site");
        }

        // (24/12/2026, F4) o designer salva só o que é do 🏠 Estúdio (layout, páginas, épocas, menu e aparência). Antes de gravar,
        // o estado anterior vai para o histórico (estudio-historico.json, os últimos 30), para poder desfazer.
        public static readonly string[] CamposEstudio = { "PortalBlocos", "PortalLinhas", "Paginas", "Epocas", "Areas", "MenuNomes", "MenuMais", "MenuFora", "Aparencia", "Tema", "CorDestaque", "FonteTitulos" };
        public static async Task<int> SalvarEstudio(SiteCfg novo, string resumo, string perfil = "")
        {
            if (Equipe.Logado?.Designer != true) throw new ErroUsuario("só o administrador ou o designer muda o layout do site");
            var s = await LerSite();
            // (24/12/2026) 🗂 editando um perfil fora do ar: guarda nele (o site no ar não mude); as páginas novas valem para todos
            if (!string.IsNullOrEmpty(perfil) && perfil != PerfisSite.IdAtivo(s))
            {
                var p = PerfisSite.Achar(s, perfil) ?? throw new ErroUsuario("esse perfil não existe mais");
                var eram = p.Estrutura.Areas ?? new List<string>();
                PerfisSite.GuardarNoPerfil(s, perfil, novo);
                if (Equipe.Logado?.Admin != true) { var ag = p.Estrutura.Areas ?? new List<string>(); p.Estrutura.Areas = ag.Where(a => eram.Contains(a) || a.StartsWith("pg-")).Concat(eram.Where(a => !a.StartsWith("pg-") && !ag.Contains(a))).ToList(); }
                await Gravar(s, $"Estúdio do site (perfil {p.Nome}): " + (string.IsNullOrWhiteSpace(resumo) ? "layout" : resumo.Trim()));
                return 0;
            }
            var antes = Estudio(s);
            foreach (var c in CamposEstudio) { var p = typeof(SiteCfg).GetProperty(c); p.SetValue(s, p.GetValue(novo)); }
            var noLivro = await MateriasNoLivro(s);
            // o designer não liga nem desliga áreas (isso é do 🪄 Montar o site): só a ordem e as páginas novas
            if (Equipe.Logado?.Admin != true) { var eram = antes.Areas ?? new List<string>(); s.Areas = (s.Areas ?? new List<string>()).Where(a => eram.Contains(a) || a.StartsWith("pg-")).Concat(eram.Where(a => !a.StartsWith("pg-") && !(s.Areas ?? new List<string>()).Contains(a))).ToList(); }
            var hist = await HistoricoEstudio();
            hist.Insert(0, new MarcaEstudio { Quando = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Quem = Quem, Resumo = string.IsNullOrWhiteSpace(resumo) ? "layout" : resumo.Trim(), Antes = antes });
            await Gravar(s, "Estúdio do site: " + (string.IsNullOrWhiteSpace(resumo) ? "layout" : resumo.Trim()), new Dictionary<string, byte[]> { ["estudio-historico.json"] = JsonSerializer.SerializeToUtf8Bytes(hist.Take(30).ToList(), js) });
            return noLivro;
        }
        // (24/12/2026) 📰 matéria com "📜 Gravar no Livro Tombo": na 1ª vez que é salva vira um registro do Livro Tombo, que vai para a
        // revisão como qualquer outro (o revisor aprova). Depois disso o registro se edita no 📜 Livro Tombo; a matéria guarda o id dele.
        static async Task<int> MateriasNoLivro(SiteCfg s)
        {
            var blocos = (s.PortalLinhas ?? new List<LinhaPortal>()).Concat((s.Epocas ?? new List<EpocaPortal>()).SelectMany(e => e.Linhas ?? new List<LinhaPortal>()))
                .Concat((s.Paginas ?? new List<PaginaLivre>()).SelectMany(p => p.Linhas ?? new List<LinhaPortal>()))
                .SelectMany(l => l.Colunas ?? new List<List<BlocoCfg>>()).SelectMany(c => c ?? new List<BlocoCfg>()).Where(b => b != null && Gerador.TipoBloco(b.Id) == "materia").ToList();
            int feitos = 0;
            foreach (var g in blocos.GroupBy(b => b.Id))
            {
                var b = g.First();
                var ja = g.Select(x => x.Registro).FirstOrDefault(r => !string.IsNullOrEmpty(r));
                if (ja != null) { foreach (var x in g) x.Registro = ja; continue; }
                if (!b.Livro || string.IsNullOrWhiteSpace(b.Titulo)) continue;
                var e = new Entrada
                {
                    Titulo = b.Titulo.Trim(), Data = DateTime.TryParseExact(b.Data ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) ? b.Data : DateTime.Today.ToString("yyyy-MM-dd"),
                    Secao = Secoes.PadraoId, Texto = (b.Texto ?? "").Trim(),
                };
                var img = await LerLogo(b.Imagem);
                if (img != null)
                {
                    var tmp = Path.Combine(Path.GetTempPath(), "clara-press-materia-" + Guid.NewGuid().ToString("N") + (img.Length > 3 && img[0] == 0x89 ? ".png" : ".jpg"));
                    File.WriteAllBytes(tmp, img);
                    try { var (tipo, nome) = Fotos.Preparar(tmp, ""); e.Fotos.Add(new Foto { Tipo = tipo, Arquivo = nome }); } finally { try { File.Delete(tmp); } catch { } }
                }
                await Salvar(e, paraRevisao: true);
                foreach (var x in g) x.Registro = e.Id;
                feitos++;
            }
            return feitos;
        }
        // (24/12/2026) 🗂 perfis do site: criar e renomear (designer); usar no site e apagar (só o administrador)
        public static async Task<object> Perfis(string acao, string id, string nome, string modelo, string de)
        {
            var s = await LerSite();
            if (acao == "lista") return PerfisSite.Lista(s);
            if (Equipe.Logado?.Designer != true) throw new ErroUsuario("só o administrador ou o designer mexe nos perfis do site");
            if ((acao == "ativar" || acao == "apagar") && Equipe.Logado?.Admin != true) throw new ErroUsuario("só o administrador troca o perfil que está no site ou apaga um perfil");
            string novo = null;
            switch (acao)
            {
                case "criar": var p = PerfisSite.Criar(s, modelo, de, nome); novo = p.Id; await Gravar(s, "Perfil do site criado: " + p.Nome); break;
                case "renomear": PerfisSite.Renomear(s, id, nome); await Gravar(s, "Perfil do site renomeado: " + nome); break;
                case "apagar": var ap = PerfisSite.Achar(s, id)?.Nome ?? id; PerfisSite.Apagar(s, id); await Gravar(s, "Perfil do site apagado: " + ap); break;
                case "ativar":
                    {
                        var antes = Estudio(s);
                        PerfisSite.Ativar(s, id);
                        await MateriasNoLivro(s);
                        var hist = await HistoricoEstudio();
                        hist.Insert(0, new MarcaEstudio { Quando = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Quem = Quem, Resumo = "perfil no site: " + PerfisSite.NomeAtivo(s), Antes = antes });
                        await Gravar(s, "Perfil do site em uso: " + PerfisSite.NomeAtivo(s), new Dictionary<string, byte[]> { ["estudio-historico.json"] = JsonSerializer.SerializeToUtf8Bytes(hist.Take(30).ToList(), js) });
                        break;
                    }
                default: throw new ErroUsuario("ação de perfil desconhecida");
            }
            s = await LerSite();
            return new { lista = PerfisSite.Lista(s), novo };
        }
        static SiteCfg Estudio(SiteCfg s) { var e = new SiteCfg(); foreach (var c in CamposEstudio) { var p = typeof(SiteCfg).GetProperty(c); p.SetValue(e, p.GetValue(s)); } return e; }
        public static async Task<List<MarcaEstudio>> HistoricoEstudio()
        {
            var b = await Repos.Redacao.Ler("estudio-historico.json");
            try { return b == null ? new List<MarcaEstudio>() : JsonSerializer.Deserialize<List<MarcaEstudio>>(b) ?? new List<MarcaEstudio>(); } catch { return new List<MarcaEstudio>(); }
        }

        static async Task Gravar(SiteCfg s, string mensagem, Dictionary<string, byte[]> junto = null)
        {
            s.Dominio = (s.Dominio ?? "").Trim().ToLowerInvariant().Replace("https://", "").Replace("http://", "").TrimEnd('/');
            if (!Gerador.Temas.Any(x => x.id == s.Tema)) s.Tema = "livro";
            if (!Regex.IsMatch(s.CorDestaque ?? "", "^#[0-9a-fA-F]{6}$")) s.CorDestaque = "";
            if (s.FonteTitulos != "moderna") s.FonteTitulos = "classica";
            if (s.Modelo != "paroquia") s.Modelo = "livro";
            TiposSite.Arrumar(s);   // (30/12/2026) tipos novos: sempre "livro" na fase 1, sem liturgia
            if (!DateTime.TryParseExact(s.JubileuData ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)) s.JubileuData = "";
            s.JubileuTitulo = (s.JubileuTitulo ?? "").Trim(); s.JubileuSubtitulo = (s.JubileuSubtitulo ?? "").Trim(); s.NomePadroeiro = (s.NomePadroeiro ?? "").Trim();
            s.ImagemPadroeiro ??= ""; s.JubileuLogo ??= ""; s.JubileuTexto ??= ""; s.JubileuPalavras ??= "";
            if (s.AppIcone is not ("jubileu" or "padroeiro")) s.AppIcone = "";
            if (!DateTime.TryParseExact(s.AppIconeAte ?? "", "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out _)) s.AppIconeAte = "";
            Gerador.ArrumarEstudio(s);   // páginas, épocas, linhas e aparência (antes das áreas: as páginas novas entram no menu como "pg-<id>")
            s.Areas = (s.Areas ?? new List<string>()).Where(a => Gerador.AreasCatalogo.Any(c => c.id == a && c.pronta) || (a.StartsWith("pg-") && s.Paginas.Any(p => "pg-" + p.Id == a))).Distinct().ToList();
            s.Inicio = (s.Inicio ?? new List<string>()).Where(a => Gerador.BlocosCatalogo.Any(c => c.id == a && c.pronto)).Distinct().ToList();
            s.Pix = (s.Pix ?? "").Trim(); s.PixNome = (s.PixNome ?? "").Trim();
            string Txt(string t, int max) { t = (t ?? "").Replace("\r", "").Trim(); return t.Length > max ? t[..max] : t; }
            s.HistoriaParoquia = Txt(s.HistoriaParoquia, 8000); s.TextoCongregacao = Txt(s.TextoCongregacao, 8000); s.NossosPadres = Txt(s.NossosPadres, 1000);
            s.SocialTexto = Txt(s.SocialTexto, 6000); s.SocialAtendimento = Txt(s.SocialAtendimento, 1500);
            s.HistoriaComunidades = (s.HistoriaComunidades ?? new Dictionary<string, string>()).Where(kv => Regex.IsMatch(kv.Key ?? "", "^[A-Za-z0-9_-]{1,60}$") && !string.IsNullOrWhiteSpace(kv.Value))
                .Take(60).ToDictionary(kv => kv.Key, kv => Txt(kv.Value, 4000));
            PerfisSite.Arrumar(s);
            // seções: vêm como foram carregadas (a edição de verdade é a 📚 Seções, que confere os registros)
            s.Secoes = (s.Secoes ?? new List<SecaoSite>()).Where(x => x != null && Regex.IsMatch(x.Id ?? "", "^[a-z0-9-]{1,40}$") && !string.IsNullOrWhiteSpace(x.Nome))
                .GroupBy(x => x.Id).Select(g => g.First()).Take(20).ToList();
            if (s.Secoes.Count > 0)
            {
                var p = s.Secoes.FirstOrDefault(x => x.Id == Secoes.PadraoId);
                var fab = Secoes.Padrao(s).First(x => x.Id == Secoes.PadraoId);
                if (p == null) s.Secoes.Add(new SecaoSite { Id = Secoes.PadraoId, Nome = fab.Nome, Desc = fab.Desc }); else p.Oculta = false;
            }
            var arq = new Dictionary<string, byte[]>(junto ?? new Dictionary<string, byte[]>()) { ["site.json"] = JsonSerializer.SerializeToUtf8Bytes(s, js) };
            await Repos.Redacao.Gravar(arq, mensagem, Quem);
        }
    }

    // ---------------------------------------------------------------- fotos: reduz (lado maior 1600) e grava em JPEG
    static class Fotos
    {
        public const long MaxGif = 8L << 20, MaxVideo = 25L << 20;   // o GitHub aceita até 100 MB por arquivo e ~1 GB no site todo
        public static readonly string[] ExtImagem = { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".tif", ".tiff" };
        public static readonly string[] ExtVideo = { ".mp4", ".webm" };

        // devolve (tipo, nome do arquivo guardado). Fotos são reduzidas; GIF e vídeo curto vão como estão (com limite de tamanho).
        public static (string tipo, string nome) Preparar(string origem, string idEntrada)
        {
            var pasta = Path.Combine(Entradas.PastaFotos, string.IsNullOrEmpty(idEntrada) ? "_nova" : idEntrada);
            Directory.CreateDirectory(pasta);
            var ext = Path.GetExtension(origem).ToLowerInvariant();
            var bas = DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Entradas.Slug(Path.GetFileNameWithoutExtension(origem), 30);
            var tam = new FileInfo(origem).Length;
            if (ext == ".gif")
            {
                if (tam > MaxGif) throw new ErroUsuario($"o GIF tem {tam >> 20} MB — o limite é {MaxGif >> 20} MB. Salve como vídeo MP4 (fica bem menor) ou publique no YouTube e use o link.");
                File.Copy(origem, Path.Combine(pasta, bas + ".gif")); return ("gif", bas + ".gif");
            }
            if (ExtVideo.Contains(ext))
            {
                if (tam > MaxVideo) throw new ErroUsuario($"o vídeo tem {tam >> 20} MB — o limite para guardar no site é {MaxVideo >> 20} MB (animações curtas). Vídeos maiores: publique no YouTube e use \"Vídeo do YouTube\".");
                File.Copy(origem, Path.Combine(pasta, bas + ext)); return ("video", bas + ext);
            }
            if (!ExtImagem.Contains(ext)) throw new ErroUsuario("tipo de arquivo não aceito: " + ext);
            using var img = Image.FromFile(origem);
            Orientar(img);
            Reduzir(img, 1600, Path.Combine(pasta, bas + ".jpg"), 84);
            return ("foto", bas + ".jpg");
        }

        // youtube.com/watch?v=ID, youtu.be/ID, youtube.com/shorts/ID → ID (null se não for do YouTube)
        public static string IdYoutube(string url)
        {
            var m = System.Text.RegularExpressions.Regex.Match(url ?? "", @"(?:youtube\.com/(?:watch\?(?:.*&)?v=|shorts/|embed/|live/)|youtu\.be/)([A-Za-z0-9_-]{11})");
            return m.Success ? m.Groups[1].Value : null;
        }
        // a câmera do celular grava a foto "deitada" e diz como girar (EXIF 0x0112)
        static void Orientar(Image img)
        {
            if (!img.PropertyIdList.Contains(0x0112)) return;
            var o = img.GetPropertyItem(0x0112).Value[0];
            var r = o switch { 3 => RotateFlipType.Rotate180FlipNone, 6 => RotateFlipType.Rotate90FlipNone, 8 => RotateFlipType.Rotate270FlipNone, _ => RotateFlipType.RotateNoneFlipNone };
            if (r != RotateFlipType.RotateNoneFlipNone) img.RotateFlip(r);
            img.RemovePropertyItem(0x0112);
        }
        public static void Reduzir(Image img, int lado, string destino, long qualidade)
        {
            double k = Math.Min(1.0, (double)lado / Math.Max(img.Width, img.Height));
            int w = Math.Max(1, (int)Math.Round(img.Width * k)), h = Math.Max(1, (int)Math.Round(img.Height * k));
            using var bmp = new Bitmap(w, h);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.SmoothingMode = SmoothingMode.HighQuality;
                g.Clear(Color.White); g.DrawImage(img, 0, 0, w, h);
            }
            var cod = ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg");
            using var ps = new EncoderParameters(1); ps.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, qualidade);
            bmp.Save(destino, cod, ps);
        }
        // fotos de uma entrada nova (ainda sem id) passam para a pasta da entrada depois de salvar
        public static void MoverNovas(Entrada e)
        {
            var de = Path.Combine(Entradas.PastaFotos, "_nova"); if (!Directory.Exists(de)) return;
            var para = Path.Combine(Entradas.PastaFotos, e.Id); Directory.CreateDirectory(para);
            foreach (var f in e.Fotos)
            {
                var o = Path.Combine(de, f.Arquivo);
                if (File.Exists(o) && !File.Exists(Path.Combine(para, f.Arquivo))) File.Move(o, Path.Combine(para, f.Arquivo));
            }
        }
    }

    sealed class ErroUsuario : Exception { public ErroUsuario(string m) : base(m) { } }
}
