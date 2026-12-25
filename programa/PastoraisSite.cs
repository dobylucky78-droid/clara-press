// (23/12/2026) Páginas das pastorais. Duas fontes, nenhuma com dado de fiel (LGPD: participar de pastoral é dado religioso):
//  1) a Secretaria deixa na nuvem da paróquia "MiguelAngelus/site/pastorais.json": o nome de cada pastoral e, se a agenda do
//     portal for aberta, os eventos APROVADOS dos próximos meses (título, dia, hora, local). A varredura de hora em hora copia
//     para a redação (pastorais-agenda.json).
//  2) a Pascom escreve aqui, no Press, o texto público de cada uma (quem somos, encontros, como participar, contato
//     institucional, logo/foto): redação pastorais.json. Nunca lista de membros nem nome/telefone pessoal.
// Uma pastoral aparece no site quando tem texto ou eventos e não está marcada "fora do site".
// Teste: PRESS_PASTORAIS_TESTE = arquivo local no lugar da nuvem (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class PastoralSite
    {
        public string Id { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Icone { get; set; } = "";        // um emoji (opcional)
        public string Sobre { get; set; } = "";        // quem somos / o que fazemos
        public string Encontros { get; set; } = "";    // quando e onde se reúnem (uma linha por encontro)
        public string Participar { get; set; } = "";   // como participar
        public string Contato { get; set; } = "";      // só contato institucional (e-mail/WhatsApp da pastoral) ou "procure a secretaria"
        public string Logo { get; set; } = "";         // como os logos do site (layout/…)
        public bool ForaDoSite { get; set; }
        public bool Social { get; set; }               // (24/12/2026) pastoral social: aparece também na área 🤝 Serviço Social
        public int Ordem { get; set; }
        public string PropostaVista { get; set; } = "";   // (portal 0.7.0) "em" do último texto da coordenação que a Pascom usou ou ignorou
    }
    // (portal 0.7.0) o texto que a coordenação escreveu no portal (🌐 Página no site); só vai ao ar se a Pascom usar
    sealed class PropostaPastoral
    {
        public string Icone { get; set; } = "";
        public string Sobre { get; set; } = "";
        public string Encontros { get; set; } = "";
        public string Participar { get; set; } = "";
        public string Contato { get; set; } = "";
        public string Em { get; set; } = "";
    }
    sealed class EventoPastoral
    {
        public string Pastoral { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Ini { get; set; } = "";
        public string Fim { get; set; } = "";
        public string Hora { get; set; } = "";
        public string Local { get; set; } = "";
    }
    sealed class AgendaPastorais
    {
        public List<PastoralSite> Pastorais { get; set; } = new List<PastoralSite>();   // só Id e Nome (da Secretaria)
        public List<EventoPastoral> Eventos { get; set; } = new List<EventoPastoral>();
        public bool AgendaAberta { get; set; } = true;
        public int DiasAvisos { get; set; } = 21;   // (23/12) os 📢 avisos automáticos da Secretaria entram N dias antes: o mesmo vale para os cartazes no destaque do site
        public Dictionary<string, PropostaPastoral> Paginas { get; set; } = new Dictionary<string, PropostaPastoral>();
    }

    static class PastoraisSite
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, PropertyNameCaseInsensitive = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_PASTORAIS_TESTE") : null;
        static readonly Regex IdOk = new Regex(@"^[a-z0-9][a-z0-9-]{0,39}$"), DataOk = new Regex(@"^\d{4}-\d{2}-\d{2}$"), HoraOk = new Regex(@"^\d{2}:\d{2}$");
        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string modVisto = "";
        static bool rodando;

        static string SemAcento(string s) => new string(s.Normalize(System.Text.NormalizationForm.FormD).Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        public static string NovoId(string nome)
        {
            var s = new string(SemAcento(nome ?? "").ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray());
            s = Regex.Replace(s, "-+", "-").Trim('-'); if (s.Length > 40) s = s[..40].Trim('-');
            return s == "" ? "pastoral" : s;
        }

        // ---- textos da Pascom
        public static async Task<List<PastoralSite>> Textos()
        {
            try { var b = await Repos.Redacao.Ler("pastorais.json"); return b == null ? new List<PastoralSite>() : JsonSerializer.Deserialize<List<PastoralSite>>(b, js) ?? new List<PastoralSite>(); }
            catch { return new List<PastoralSite>(); }
        }
        public static async Task<AgendaPastorais> Agenda()
        {
            try { var b = await Repos.Redacao.Ler("pastorais-agenda.json"); return b == null ? new AgendaPastorais() : JsonSerializer.Deserialize<AgendaPastorais>(b, js) ?? new AgendaPastorais(); }
            catch { return new AgendaPastorais(); }
        }
        static string Corta(string t, int max) { t = (t ?? "").Replace("\r", "").Trim(); return t.Length > max ? t[..max] : t; }
        static PastoralSite Limpa(PastoralSite p) => new PastoralSite
        {
            Id = p.Id, Nome = Corta(p.Nome, 80), Icone = Corta(p.Icone, 8), Sobre = Corta(p.Sobre, 3000), Encontros = Corta(p.Encontros, 800),
            Participar = Corta(p.Participar, 1500), Contato = Corta(p.Contato, 400), Logo = Corta(p.Logo, 120), ForaDoSite = p.ForaDoSite, Social = p.Social, Ordem = p.Ordem, PropostaVista = Corta(p.PropostaVista, 40),
        };

        // a lista para o editor: as da Secretaria (na ordem dela) + as criadas só aqui; cada uma com o texto que já tem
        public static async Task<object> ParaEditor()
        {
            var tx = await Textos(); var ag = await Agenda(); var hoje = DateTime.Today.ToString("yyyy-MM-dd");
            var lista = new List<object>(); var vistas = new HashSet<string>();
            foreach (var p in ag.Pastorais.Concat(tx.Where(t => ag.Pastorais.All(a => a.Id != t.Id))))
            {
                if (!vistas.Add(p.Id)) continue;
                var t = tx.FirstOrDefault(x => x.Id == p.Id) ?? new PastoralSite { Id = p.Id, Nome = p.Nome };
                var daSec = ag.Pastorais.Any(a => a.Id == p.Id);
                lista.Add(new
                {
                    t.Id, Nome = daSec ? ag.Pastorais.First(a => a.Id == p.Id).Nome : t.Nome, t.Icone, t.Sobre, t.Encontros, t.Participar, t.Contato, t.Logo, t.ForaDoSite, t.Social,
                    daSecretaria = daSec, eventos = ag.Eventos.Count(e => e.Pastoral == p.Id && string.CompareOrdinal(e.Fim != "" ? e.Fim : e.Ini, hoje) >= 0),
                    noSite = Visivel(t, ag, hoje),
                    proposta = Pendente(t, ag),
                });
            }
            return new { lista, agendaAberta = ag.AgendaAberta, propostas = Pendentes(tx, ag), lida = UltimaLeitura, resultado = UltimoResultado, erro = UltimoErro };
        }
        static PropostaPastoral Pendente(PastoralSite t, AgendaPastorais ag) => ag.Paginas.TryGetValue(t.Id, out var x) && x.Em != "" && x.Em != t.PropostaVista ? x : null;
        static int Pendentes(List<PastoralSite> tx, AgendaPastorais ag) =>
            ag.Paginas.Count(kv => ag.Pastorais.Any(p => p.Id == kv.Key) && Pendente(tx.FirstOrDefault(t => t.Id == kv.Key) ?? new PastoralSite { Id = kv.Key }, ag) != null);
        public static async Task<int> Pendentes() => Pendentes(await Textos(), await Agenda());

        // ✅ um clique: o texto da coordenação passa a ser o do site (o nome, a imagem e "fora do site" ficam como a Pascom deixou)
        public static async Task<string> UsarProposta(string id)
        {
            var ag = await Agenda(); var tx = await Textos();
            var t = tx.FirstOrDefault(x => x.Id == id) ?? new PastoralSite { Id = id, Nome = ag.Pastorais.FirstOrDefault(p => p.Id == id)?.Nome ?? "" };
            var x = Pendente(t, ag); if (x == null) return "não há texto novo da coordenação";
            t.Icone = x.Icone != "" ? x.Icone : t.Icone; t.Sobre = x.Sobre; t.Encontros = x.Encontros; t.Participar = x.Participar; t.Contato = x.Contato; t.PropostaVista = x.Em;
            return await Salvar(t);
        }
        public static async Task<string> IgnorarProposta(string id)
        {
            var ag = await Agenda(); var tx = await Textos();
            var t = tx.FirstOrDefault(x => x.Id == id) ?? new PastoralSite { Id = id, Nome = ag.Pastorais.FirstOrDefault(p => p.Id == id)?.Nome ?? "" };
            var x = Pendente(t, ag); if (x == null) return null;
            t.PropostaVista = x.Em; return await Salvar(t);
        }

        static bool TemTexto(PastoralSite t) => !string.IsNullOrWhiteSpace(t.Sobre) || !string.IsNullOrWhiteSpace(t.Encontros) || !string.IsNullOrWhiteSpace(t.Participar);
        static bool Visivel(PastoralSite t, AgendaPastorais ag, string hoje) => !t.ForaDoSite
            && (TemTexto(t) || ag.Eventos.Any(e => e.Pastoral == t.Id && string.CompareOrdinal(e.Fim != "" ? e.Fim : e.Ini, hoje) >= 0));

        public static async Task<string> Salvar(PastoralSite p)
        {
            if (Equipe.Logado == null) return "entre primeiro";
            p.Nome = (p.Nome ?? "").Trim();
            if (p.Nome == "") return "falta o nome da pastoral";
            if (string.IsNullOrWhiteSpace(p.Id)) p.Id = NovoId(p.Nome);
            if (!IdOk.IsMatch(p.Id)) return "identificação inválida";
            if (Pessoal(p.Contato)) return "o contato parece pessoal (celular ou e-mail de alguém). No site, use só o contato da pastoral ou \"procure a secretaria\" (LGPD).";
            var l = await Textos(); var i = l.FindIndex(x => x.Id == p.Id);
            var limpa = Limpa(p); if (i >= 0) { limpa.Ordem = l[i].Ordem; if (limpa.PropostaVista == "") limpa.PropostaVista = l[i].PropostaVista; l[i] = limpa; } else { limpa.Ordem = l.Count; l.Add(limpa); }
            await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["pastorais.json"] = JsonSerializer.SerializeToUtf8Bytes(l, js) }, "Pastoral: " + limpa.Nome, Equipe.Logado?.Nome ?? "Clara Press");
            return null;
        }
        public static async Task Excluir(string id)
        {
            var l = await Textos(); if (l.RemoveAll(x => x.Id == id) == 0) return;
            await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["pastorais.json"] = JsonSerializer.SerializeToUtf8Bytes(l, js) }, "Pastoral apagada: " + id, Equipe.Logado?.Nome ?? "Clara Press");
        }
        // aviso de LGPD: contato com cara de pessoa (nome + celular, ou e-mail com nome de gente) — a Pascom confirma ou troca
        public static bool Pessoal(string c)
        {
            c = c ?? "";
            if (Regex.IsMatch(c, @"\(?\d{2}\)?\s*9\s?\d{4}-?\s?\d{4}") && !Regex.IsMatch(c, @"(?i)whats\w*\s+da\s+pastoral|pastoral|secretaria")) return true;
            return false;
        }

        // ---- o que o site usa (Gerador)
        public sealed class Pagina { public PastoralSite P; public List<EventoPastoral> Eventos; }
        public static async Task<List<Pagina>> DoSite()
        {
            var tx = await Textos(); var ag = await Agenda(); var hoje = DateTime.Today.ToString("yyyy-MM-dd");
            var ordem = ag.Pastorais.Select(p => p.Id).ToList();
            var todas = ag.Pastorais.Select(a => { var t = tx.FirstOrDefault(x => x.Id == a.Id) ?? new PastoralSite { Id = a.Id }; t.Nome = a.Nome; return t; })
                .Concat(tx.Where(t => !ordem.Contains(t.Id)).OrderBy(t => t.Ordem)).ToList();
            return todas.Where(t => Visivel(t, ag, hoje)).Select(t => new Pagina
            {
                P = t, Eventos = ag.Eventos.Where(e => e.Pastoral == t.Id && string.CompareOrdinal(e.Fim != "" ? e.Fim : e.Ini, hoje) >= 0).OrderBy(e => e.Ini).ThenBy(e => e.Hora).Take(30).ToList(),
            }).ToList();
        }

        // ---- varredura: a nuvem da Secretaria → redação
        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo as pastorais da Secretaria…");
                var lido = await Redes.LerArquivo("site", "pastorais.json", forcar ? "" : modVisto, Teste);
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (lido == null) { UltimoResultado = "a Secretaria ainda não mandou as pastorais"; return false; }
                modVisto = lido.Value.mod;
                if (lido.Value.b == null) { UltimoResultado = "nada novo nas pastorais"; return false; }
                var j = JsonNode.Parse(lido.Value.b);
                var nova = new AgendaPastorais { AgendaAberta = (bool?)j?["agendaAberta"] ?? true };
                try { var d = j?["diasAvisos"]; if (d != null && d.GetValueKind() == JsonValueKind.Number) nova.DiasAvisos = Math.Clamp((int)(double)d, 1, 120); } catch { }
                foreach (var x in j?["pastorais"]?.AsArray() ?? new JsonArray())
                {
                    var id = (string)x?["id"] ?? ""; var nome = Corta((string)x?["nome"], 80);
                    if (IdOk.IsMatch(id) && nome != "" && nova.Pastorais.All(p => p.Id != id)) nova.Pastorais.Add(new PastoralSite { Id = id, Nome = nome });
                }
                var ids = nova.Pastorais.Select(p => p.Id).ToHashSet();
                if (nova.AgendaAberta)
                    foreach (var x in (j?["eventos"]?.AsArray() ?? new JsonArray()).Take(400))
                    {
                        var e = new EventoPastoral
                        {
                            Pastoral = (string)x?["pastoral"] ?? "", Titulo = Corta((string)x?["titulo"], 120), Ini = (string)x?["ini"] ?? "", Fim = (string)x?["fim"] ?? "",
                            Hora = (string)x?["hora"] ?? "", Local = Corta((string)x?["local"], 120),
                        };
                        if (!ids.Contains(e.Pastoral) || e.Titulo == "" || !DataOk.IsMatch(e.Ini)) continue;
                        if (e.Fim != "" && (!DataOk.IsMatch(e.Fim) || string.CompareOrdinal(e.Fim, e.Ini) <= 0)) e.Fim = "";
                        if (!HoraOk.IsMatch(e.Hora)) e.Hora = "";
                        nova.Eventos.Add(e);
                    }
                if (j?["paginas"] is JsonObject pgs)
                    foreach (var kv in pgs)
                    {
                        if (!ids.Contains(kv.Key) || kv.Value == null) continue;
                        var x = kv.Value; string L(string k, int max) => Corta((string)x[k], max);
                        var pr = new PropostaPastoral { Icone = L("icone", 8), Sobre = L("sobre", 3000), Encontros = L("encontros", 800), Participar = L("participar", 1500), Contato = L("contato", 400), Em = L("em", 40) };
                        if (pr.Em != "" && (pr.Sobre != "" || pr.Encontros != "" || pr.Participar != "")) nova.Paginas[kv.Key] = pr;
                    }
                var antes = await Agenda();
                if (JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(nova, js)) { UltimoResultado = "nada novo nas pastorais"; return false; }
                await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["pastorais-agenda.json"] = JsonSerializer.SerializeToUtf8Bytes(nova, js) },
                    $"Pastorais: {nova.Pastorais.Count} da Secretaria, {nova.Eventos.Count} evento(s)", Equipe.Logado?.Nome ?? "Clara Press");
                var pend = Pendentes(await Textos(), nova);
                UltimoResultado = $"{nova.Pastorais.Count} pastoral(is) e {nova.Eventos.Count} evento(s) da Secretaria" + (pend > 0 ? $"; {pend} texto(s) novo(s) das coordenações esperando a Pascom (⛪ Pastorais)" : "");
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { modVisto = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}