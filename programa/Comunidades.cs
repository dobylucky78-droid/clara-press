// (23/12/2026) ⛪ Comunidades: a Matriz e as capelas com endereço, padroeiro e as celebrações da semana, vindos da agenda do
// MiguelAngelus (o mesmo "MiguelAngelus/config/agenda.json" da nuvem que a Agenda do site já lê para os locais).
//  - Só o que é público: tipo/nome/endereço/padroeiro do local; das celebrações, tipo, dia, hora e local.
//  - Nada de descrição livre, casamentos e batizados (têm nomes de pessoas), contatos, pároco, roteiros ou vínculos.
//  - "Próximas" = os próximos 14 dias já com as exceções (cancelada / outro horário / outro local) e as avulsas públicas.
//  - Grava comunidades.json na redação; a varredura da Agenda chama Montar a cada leitura (inclui a virada do dia).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class LocalSite
    {
        public string Id { get; set; } = "";
        public string Tipo { get; set; } = "";          // Matriz | Capela | Comunidade | Santuário | Outro
        public string Nome { get; set; } = "";
        public string Endereco { get; set; } = "";
        public string Padroeiro { get; set; } = "";
        public string PadroeiroDia { get; set; } = "";  // MM-DD
        public string Cor { get; set; } = "";
    }
    sealed class CelebracaoSite
    {
        public string LocalId { get; set; } = "";
        public string Tipo { get; set; } = "";
        public int Dia { get; set; }                     // 0 = domingo
        public string Semana { get; set; } = "todas";    // todas | 1..4 | ultima
        public int DiaMes { get; set; }                  // (31/12/2026) 1–31 = "todo dia X do mês" (aí Dia = Comunidades.DiaMensal)
        public string Hora { get; set; } = "";
    }
    sealed class OcorrenciaSite
    {
        public string Data { get; set; } = "";           // aaaa-mm-dd
        public string Hora { get; set; } = "";
        public string Tipo { get; set; } = "";
        public string LocalId { get; set; } = "";
        public bool Cancelada { get; set; }
        public bool Mudou { get; set; }
    }
    sealed class ComunidadesSite
    {
        public string Dia { get; set; } = "";            // quando "Proximas" foi calculado
        public List<LocalSite> Locais { get; set; } = new List<LocalSite>();
        public List<CelebracaoSite> Semana { get; set; } = new List<CelebracaoSite>();
        public List<OcorrenciaSite> Proximas { get; set; } = new List<OcorrenciaSite>();
    }

    static class Comunidades
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        // casamento e batizado ficam de fora (são de famílias, com nomes); "Outro" também (o texto é livre)
        static readonly HashSet<string> Publicos = new HashSet<string> { "Missa", "Crisma", "Primeira Eucaristia", "Adoração", "Celebração da Palavra", "Terço", "Ângelus", "Confissões" };
        public static readonly string[] Dias = { "Domingo", "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado" };
        // (31/12/2026) celebração de "todo dia X do mês": vai numa linha própria, "Todo mês", depois do sábado
        public const int DiaMensal = 8;
        public static string NomeDia(int d) => d == DiaMensal ? "Todo mês" : Dias[Math.Clamp(d, 0, 6)];
        // o complemento entre parênteses: "1ª quinta-feira do mês" / "todo dia 13"; "" quando é toda semana
        public static string Complemento(CelebracaoSite x) => x.Dia == DiaMensal ? $"todo dia {x.DiaMes}" : x.Semana != "todas" ? NoMes(x.Semana, x.Dia) : "";
        static readonly Regex HoraOk = new Regex(@"^\d{2}:\d{2}$"), DataOk = new Regex(@"^\d{4}-\d{2}-\d{2}$");
        static readonly string[] OrdemTipo = { "Matriz", "Santuário", "Capela", "Comunidade", "Outro" };

        public static async Task<ComunidadesSite> Ler()
        {
            try { var b = await Repos.Redacao.Ler("comunidades.json"); return b == null ? new ComunidadesSite() : JsonSerializer.Deserialize<ComunidadesSite>(b, js) ?? new ComunidadesSite(); }
            catch { return new ComunidadesSite(); }
        }
        public static byte[] Bytes(ComunidadesSite c) => JsonSerializer.SerializeToUtf8Bytes(c, js);

        static string S(JsonNode n, string k) => n?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        static string Corta(string s, int n) => s.Length > n ? s.Substring(0, n) : s;
        public static bool Casa(string semana, DateTime d)
        {
            if (string.IsNullOrEmpty(semana) || semana == "todas") return true;
            if (semana == "ultima") return d.Day + 7 > DateTime.DaysInMonth(d.Year, d.Month);
            return int.TryParse(semana, out var n) && (int)Math.Ceiling(d.Day / 7.0) == n;
        }

        // do agenda.json do MiguelAngelus (registro { id:'agenda', valor:{…} } ou o próprio valor) → só o público
        public static ComunidadesSite Montar(byte[] agenda, DateTime hoje)
        {
            var c = new ComunidadesSite { Dia = hoje.ToString("yyyy-MM-dd") };
            if (agenda == null) return c;
            JsonNode v;
            try { var o = JsonNode.Parse(agenda); v = o?["valor"] ?? o; } catch { return c; }
            if (v == null) return c;
            foreach (var l in v["locais"]?.AsArray() ?? new JsonArray())
            {
                var id = S(l, "id"); var nome = S(l, "nome");
                if (id == "" || nome == "") continue;
                var pad = l["padroeiro"];
                var cor = S(l, "cor");
                c.Locais.Add(new LocalSite
                {
                    Id = Regex.Replace(id, "[^A-Za-z0-9_-]", "_"), Tipo = S(l, "tipo") == "" ? "Outro" : Corta(S(l, "tipo"), 20), Nome = Corta(nome, 80),
                    Endereco = Corta(S(l, "endereco"), 200),
                    Padroeiro = pad is JsonObject ? Corta(S(pad, "nome"), 80) : "",
                    PadroeiroDia = pad is JsonObject && Regex.IsMatch(S(pad, "dia"), @"^\d{2}-\d{2}$") ? S(pad, "dia") : "",
                    Cor = Regex.IsMatch(cor, "^#[0-9a-fA-F]{6}$") ? cor : "",
                });
            }
            c.Locais = c.Locais.OrderBy(l => Array.IndexOf(OrdemTipo, l.Tipo) < 0 ? 9 : Array.IndexOf(OrdemTipo, l.Tipo)).ThenBy(l => l.Nome, StringComparer.Create(new CultureInfo("pt-BR"), true)).ToList();
            var ids = new HashSet<string>(c.Locais.Select(l => l.Id));
            string Loc(string id) { id = Regex.Replace(id ?? "", "[^A-Za-z0-9_-]", "_"); return ids.Contains(id) ? id : ""; }

            var regras = new List<(string id, CelebracaoSite c)>();
            foreach (var r in v["regras"]?.AsArray() ?? new JsonArray())
            {
                if (r?["ativa"]?.GetValueKind() == JsonValueKind.False) continue;
                var tipo = S(r, "tipo"); var hora = S(r, "hora");
                if (!Publicos.Contains(tipo) || !HoraOk.IsMatch(hora)) continue;
                // (31/12/2026) "todo dia X do mês" do MiguelAngelus 1.9.40: diaMes no lugar de dia/semana
                if (r["dia"] == null && r["diaMes"] is JsonValue dmv && int.TryParse(dmv.ToString(), out var dm) && dm >= 1 && dm <= 31)
                {
                    regras.Add((S(r, "id"), new CelebracaoSite { LocalId = Loc(S(r, "localId")), Tipo = tipo, Dia = DiaMensal, DiaMes = dm, Hora = hora }));
                    continue;
                }
                int dia; try { dia = r["dia"]?.GetValueKind() == JsonValueKind.Number ? (int)r["dia"] : int.Parse(S(r, "dia")); } catch { continue; }
                if (dia < 0 || dia > 6) continue;
                var sem = r["semana"] is JsonValue sv ? sv.ToString() : "todas"; if (sem == "") sem = "todas";
                if (!Regex.IsMatch(sem, "^(todas|[1-4]|ultima)$")) sem = "todas";
                regras.Add((S(r, "id"), new CelebracaoSite { LocalId = Loc(S(r, "localId")), Tipo = tipo, Dia = dia, Semana = sem, Hora = hora }));
            }
            c.Semana = regras.Select(x => x.c).OrderBy(x => x.Dia == 0 ? 7 : x.Dia).ThenBy(x => x.DiaMes).ThenBy(x => x.Hora).ThenBy(x => x.LocalId).ToList();

            var exc = v["excecoes"] as JsonObject;
            for (int i = 0; i < 14; i++)
            {
                var d = hoje.Date.AddDays(i); var iso = d.ToString("yyyy-MM-dd");
                foreach (var (id, r) in regras)
                {
                    if (r.Dia == DiaMensal ? d.Day != r.DiaMes : (r.Dia != (int)d.DayOfWeek || !Casa(r.Semana, d))) continue;
                    var ex = exc?[iso + "|" + id];
                    var hora = HoraOk.IsMatch(S(ex, "hora")) ? S(ex, "hora") : r.Hora;
                    var local = S(ex, "localId") != "" ? Loc(S(ex, "localId")) : r.LocalId;
                    c.Proximas.Add(new OcorrenciaSite
                    {
                        Data = iso, Hora = hora, Tipo = r.Tipo, LocalId = local,
                        Cancelada = ex?["cancelada"]?.GetValueKind() == JsonValueKind.True, Mudou = hora != r.Hora || local != r.LocalId,
                    });
                }
                foreach (var a in v["avulsos"]?.AsArray() ?? new JsonArray())
                {
                    if (S(a, "data") != iso || !Publicos.Contains(S(a, "tipo")) || !HoraOk.IsMatch(S(a, "hora"))) continue;
                    c.Proximas.Add(new OcorrenciaSite { Data = iso, Hora = S(a, "hora"), Tipo = S(a, "tipo"), LocalId = Loc(S(a, "localId")) });
                }
            }
            c.Proximas = c.Proximas.OrderBy(o => o.Data).ThenBy(o => o.Hora).ToList();
            return c;
        }

        // texto curto: "Missa · 19:00" / "1º sábado"
        public static string NomeSemana(string sem) => sem switch { "1" => "1º", "2" => "2º", "3" => "3º", "4" => "4º", "ultima" => "último", _ => "" };
        // (25/12/2026) "1ª quinta-feira do mês" / "último sábado do mês" (antes "1º quinta do mês")
        static readonly string[] DiasCheios = { "domingo", "segunda-feira", "terça-feira", "quarta-feira", "quinta-feira", "sexta-feira", "sábado" };
        public static string NoMes(string sem, int dia)
        {
            bool fem = dia >= 1 && dia <= 5;
            var n = sem switch { "1" or "2" or "3" or "4" => sem + (fem ? "ª" : "º"), "ultima" => fem ? "última" : "último", _ => "" };
            return n == "" ? "" : $"{n} {DiasCheios[Math.Clamp(dia, 0, 6)]} do mês";
        }
        // (25/12/2026) "Padroeira: Nossa Senhora de Fátima", "Padroeiro: São Jorge" (antes "Padroeiro(a)")
        public static string TituloPadroeiro(string nome) =>
            System.Text.RegularExpressions.Regex.IsMatch((nome ?? "").Trim(), @"^(Nossa Senhora|N\.?\s?Sra|Santa\s|Sagrada|Santíssima|Imaculada|Virgem|Mãe|Rainha|Divina|Bem-aventurada|Beata)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                ? "Padroeira" : "Padroeiro";
        public static string NomeTipo(string t) => t == "Adoração" ? "Adoração ao Santíssimo" : t;
    }
}
