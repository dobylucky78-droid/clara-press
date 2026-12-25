// (24/12/2026) 🗂 perfis do site: a estrutura do site (áreas e menu, página inicial, épocas e aparência) guardada com um nome.
// A ativa fica nos campos de sempre do site.json (é a que vai para o site); as outras ficam em SiteCfg.Perfis, fora do ar, para
// ver na prévia, editar no 🏠 Estúdio e trocar com um clique (só o administrador troca). O conteúdo (textos, Pix, jubileu,
// páginas novas, seções) é um só para todos os perfis.
// Pedido do usuário: montar o portal do pároco "como outro perfil, para não perder esse layout básico".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace MiguelAngelusPress
{
    static class PerfisSite
    {
        public const string BasicoId = "basico", BasicoNome = "Básico", ParocoId = "paroco";
        // o que muda de um perfil para outro (as páginas novas do Estúdio não: são conteúdo, valem em todos)
        public static readonly string[] Campos = { "Areas", "Inicio", "Layout", "PortalBlocos", "PortalLinhas", "Epocas", "MenuNomes", "MenuMais", "MenuFora", "Aparencia", "Tema", "CorDestaque", "FonteTitulos" };

        public static string IdAtivo(SiteCfg s) => string.IsNullOrWhiteSpace(s.PerfilId) ? BasicoId : s.PerfilId;
        public static string NomeAtivo(SiteCfg s) => string.IsNullOrWhiteSpace(s.PerfilNome) ? BasicoNome : s.PerfilNome;

        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        static T Clonar<T>(T x) => JsonSerializer.Deserialize<T>(JsonSerializer.SerializeToUtf8Bytes(x, js), js);
        static object ClonarComo(object x, Type t) => x == null ? null : JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(x, t, js), t, js);
        static void Copiar(SiteCfg de, SiteCfg para) { foreach (var c in Campos) { var p = typeof(SiteCfg).GetProperty(c); p.SetValue(para, ClonarComo(p.GetValue(de), p.PropertyType)); } }
        static SiteCfg Estrutura(SiteCfg s) { var e = new SiteCfg(); Copiar(s, e); e.Perfis = new List<PerfilSite>(); return e; }

        public static PerfilSite Achar(SiteCfg s, string id) => (s.Perfis ?? new List<PerfilSite>()).FirstOrDefault(p => p.Id == id);

        // a lista para a tela: o ativo primeiro
        public static List<object> Lista(SiteCfg s)
        {
            var l = new List<object> { new { id = IdAtivo(s), nome = NomeAtivo(s), ativo = true, criado = "" } };
            l.AddRange((s.Perfis ?? new List<PerfilSite>()).Select(p => (object)new { id = p.Id, nome = p.Nome, ativo = false, criado = p.Criado }));
            return l;
        }

        // o site como ficaria com esse perfil (para editar no Estúdio e para a prévia); o ativo volta como está
        public static SiteCfg Com(SiteCfg s, string id)
        {
            var r = Clonar(s);
            if (string.IsNullOrEmpty(id) || id == IdAtivo(s)) return r;
            var p = Achar(s, id) ?? throw new ErroUsuario("esse perfil não existe mais");
            Copiar(p.Estrutura, r);
            return r;
        }

        static string NovoId(SiteCfg s, string base_)
        {
            base_ = Entradas.Slug(base_); if (base_ == "") base_ = "perfil";
            if (base_.Length > 30) base_ = base_[..30];
            var id = base_; int n = 2;
            while (id == IdAtivo(s) || Achar(s, id) != null) id = base_ + "-" + n++;
            return id;
        }

        // novo perfil: cópia de um (o ativo, se de = "") ou o modelo "Portal do pároco"
        public static PerfilSite Criar(SiteCfg s, string modelo, string de, string nome)
        {
            s.Perfis ??= new List<PerfilSite>();
            if (s.Perfis.Count >= 9) throw new ErroUsuario("já são 10 perfis: apague um antes de criar outro");
            var origem = Com(s, string.IsNullOrEmpty(de) ? IdAtivo(s) : de);
            var e = Estrutura(origem);
            if (modelo == ParocoId) { ModeloParoco(e); if (string.IsNullOrWhiteSpace(nome)) nome = "Portal do pároco"; }
            nome = string.IsNullOrWhiteSpace(nome) ? "Cópia de " + (string.IsNullOrEmpty(de) || de == IdAtivo(s) ? NomeAtivo(s) : Achar(s, de)?.Nome ?? "perfil") : nome.Trim();
            if (nome.Length > 60) nome = nome[..60];
            var p = new PerfilSite { Id = NovoId(s, nome), Nome = nome, Criado = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Estrutura = e };
            s.Perfis.Add(p);
            return p;
        }

        // os pedidos do pároco (áudio de 24/12): A Paróquia; Comunidades separada do Horário de missas; Pastorais, movimentos e
        // serviços; Serviço Social. A ordem do menu segue o pedido; o que já estava ligado e não entrou no pedido vai para "Mais".
        public static void ModeloParoco(SiteCfg e)
        {
            var antes = e.Areas ?? new List<string>();
            var ordem = new List<string> { "jubileu", "paroquia", "comunidades", "missas", "pastorais", "social", "agenda", "redes", "aovivo", "livro", "contato" };
            var resto = antes.Where(a => !ordem.Contains(a) && a != "horarios").ToList();
            e.Areas = ordem.Where(a => a != "jubileu" || antes.Contains("jubileu")).Concat(resto).ToList();
            if (antes.Contains("horarios")) e.Areas.Add("horarios");   // a página antiga continua (os links já espalhados), fora do menu
            e.MenuNomes = new Dictionary<string, string>(e.MenuNomes ?? new Dictionary<string, string>())
            {
                ["comunidades"] = "Comunidades", ["missas"] = "Horário de missas", ["pastorais"] = "Pastorais, movimentos e serviços",
                ["paroquia"] = "A Paróquia", ["social"] = "Serviço Social",
            };
            e.MenuMais = resto.Where(a => a != "jubileu").ToList();
            e.MenuFora = antes.Contains("horarios") ? new List<string> { "horarios" } : new List<string>();
        }

        // usar este no site: o ativo vira um perfil guardado e este vai para os campos de sempre
        public static void Ativar(SiteCfg s, string id)
        {
            if (id == IdAtivo(s)) return;
            var p = Achar(s, id) ?? throw new ErroUsuario("esse perfil não existe mais");
            var velho = new PerfilSite { Id = IdAtivo(s), Nome = NomeAtivo(s), Criado = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), Estrutura = Estrutura(s) };
            Copiar(p.Estrutura, s);
            s.PerfilId = p.Id == BasicoId ? "" : p.Id; s.PerfilNome = p.Nome == BasicoNome ? "" : p.Nome;
            s.Perfis.Remove(p); s.Perfis.Insert(0, velho);
        }

        public static void Renomear(SiteCfg s, string id, string nome)
        {
            nome = (nome ?? "").Trim(); if (nome == "") throw new ErroUsuario("escreva o nome do perfil");
            if (nome.Length > 60) nome = nome[..60];
            if (id == IdAtivo(s)) s.PerfilNome = nome; else (Achar(s, id) ?? throw new ErroUsuario("esse perfil não existe mais")).Nome = nome;
        }

        public static void Apagar(SiteCfg s, string id)
        {
            if (id == IdAtivo(s)) throw new ErroUsuario("esse é o perfil que está no site: use outro no site antes de apagar este");
            var p = Achar(s, id) ?? throw new ErroUsuario("esse perfil não existe mais");
            s.Perfis.Remove(p);
        }

        // o Estúdio salvou editando um perfil fora do ar: a estrutura vai para ele; as páginas novas (de todos) vão para o site
        public static void GuardarNoPerfil(SiteCfg s, string id, SiteCfg novo)
        {
            var p = Achar(s, id) ?? throw new ErroUsuario("esse perfil não existe mais");
            foreach (var c in Entradas.CamposEstudio)
            {
                var pr = typeof(SiteCfg).GetProperty(c);
                pr.SetValue(c == "Paginas" ? s : p.Estrutura, ClonarComo(pr.GetValue(novo), pr.PropertyType));
            }
        }

        // no Gravar: confere os perfis guardados como o site (ids, nomes, áreas, linhas, aparência)
        public static void Arrumar(SiteCfg s)
        {
            var ids = new HashSet<string> { IdAtivo(s) };
            s.Perfis = (s.Perfis ?? new List<PerfilSite>()).Where(p => p != null && System.Text.RegularExpressions.Regex.IsMatch(p.Id ?? "", "^[a-z0-9][a-z0-9-]{0,39}$") && ids.Add(p.Id)).Take(9).ToList();
            foreach (var p in s.Perfis)
            {
                p.Nome = string.IsNullOrWhiteSpace(p.Nome) ? p.Id : p.Nome.Trim(); if (p.Nome.Length > 60) p.Nome = p.Nome[..60];
                var e = p.Estrutura ?? new SiteCfg();
                e.Perfis = new List<PerfilSite>();
                e.Paginas = s.Paginas;   // só para conferir as áreas "pg-…"
                Gerador.ArrumarEstudio(e);
                e.Areas = (e.Areas ?? new List<string>()).Where(a => Gerador.AreasCatalogo.Any(c => c.id == a && c.pronta) || (a.StartsWith("pg-") && s.Paginas.Any(x => "pg-" + x.Id == a))).Distinct().ToList();
                e.Inicio = (e.Inicio ?? new List<string>()).Where(a => Gerador.BlocosCatalogo.Any(c => c.id == a && c.pronto)).Distinct().ToList();
                if (!Gerador.Temas.Any(x => x.id == e.Tema)) e.Tema = s.Tema;
                if (e.Layout != "blocos" && e.Layout != "portal") e.Layout = s.Layout;
                var limpa = Estrutura(e);   // só os campos do perfil (o resto do SiteCfg fica vazio no site.json)
                limpa.Paginas = new List<PaginaLivre>();
                p.Estrutura = limpa;
            }
        }
    }
}
