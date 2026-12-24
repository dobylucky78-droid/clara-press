// (23/12/2026) Área "Agenda" do site: os 🎉 eventos da Secretaria MiguelAngelus (os mesmos do telão e do QR),
// lidos da nuvem da paróquia ("MiguelAngelus/eventos/sece-<id>.json", um arquivo por evento). Varredura com o programa aberto:
//  - só baixa os eventos se algum arquivo mudou (nome + data de modificação), ou se virou o dia (o que passou sai sozinho);
//  - do evento guardamos só o que já é público: título, datas, horário, local, descrição curta e o cartaz (cópia pequena);
//  - eventos apagados na Secretaria ficam marcados em "removidos/config__sece-<id>.json" e não entram;
//  - grava na redação (agenda.json + agenda/<id>-<marca>.jpg), para qualquer computador da equipe publicar igual.
// Acesso ao Drive: o mesmo da área Nas redes (Redes.Token). Teste: PRESS_AGENDA_TESTE = uma pasta local com
// eventos/, removidos/ e config/agenda.json, como no Drive (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class EventoSite
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Data { get; set; } = "";       // aaaa-mm-dd
        public string DataFim { get; set; } = "";
        public string Hora { get; set; } = "";       // HH:mm ou ""
        public string HoraFim { get; set; } = "";
        public bool Diario { get; set; }            // vários dias, cada dia no mesmo horário (novena…)
        public string Local { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string Cartaz { get; set; } = "";     // arquivo em agenda/ ou ""
        [System.Text.Json.Serialization.JsonIgnore] public string Fim => DataFim != "" && string.CompareOrdinal(DataFim, Data) > 0 ? DataFim : Data;
    }

    static class AgendaSite
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_AGENDA_TESTE") : null;
        static readonly Regex DataOk = new Regex(@"^\d{4}-\d{2}-\d{2}$"), HoraOk = new Regex(@"^\d{2}:\d{2}$");

        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string chaveVista = "";
        static bool rodando;
        public static string Hoje => DateTime.Today.ToString("yyyy-MM-dd");

        // ---------------------------------------------------------------- o que está na redação
        public static async Task<List<EventoSite>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("agenda.json"); return b == null ? new List<EventoSite>() : JsonSerializer.Deserialize<List<EventoSite>>(b, js) ?? new List<EventoSite>(); }
            catch { return new List<EventoSite>(); }
        }
        public static Task<byte[]> Cartaz(string arquivo) => Repos.Redacao.Ler("agenda/" + arquivo);

        // ---------------------------------------------------------------- a nuvem (ou a pasta de teste)
        sealed class Fonte
        {
            public List<(string nome, string mod, Func<Task<byte[]>> ler)> Eventos = new List<(string, string, Func<Task<byte[]>>)>();
            public List<string> Removidos = new List<string>();
            public string ModLocais = "";
            public Func<Task<byte[]>> LerLocais;
        }

        static async Task<Fonte> Abrir()
        {
            var f = new Fonte();
            if (Teste != null)
            {
                if (!Directory.Exists(Teste)) return null;
                var pe = Path.Combine(Teste, "eventos");
                if (Directory.Exists(pe))
                    foreach (var a in Directory.GetFiles(pe, "*.json")) { var c = a; f.Eventos.Add((Path.GetFileName(c), File.GetLastWriteTimeUtc(c).ToString("o"), () => Task.FromResult(File.ReadAllBytes(c)))); }
                var pr = Path.Combine(Teste, "removidos");
                if (Directory.Exists(pr)) f.Removidos.AddRange(Directory.GetFiles(pr, "*.json").Select(Path.GetFileName));
                var al = Path.Combine(Teste, "config", "agenda.json");
                if (File.Exists(al)) { f.ModLocais = File.GetLastWriteTimeUtc(al).ToString("o"); f.LerLocais = () => Task.FromResult(File.ReadAllBytes(al)); }
                return f;
            }
            var tok = await Redes.Token();
            async Task<List<JsonNode>> Listar(string q, string campos)
            {
                var l = new List<JsonNode>(); string pag = null;
                do
                {
                    var d = await Redes.Get(Redes.Api + "files?pageSize=1000&fields=nextPageToken,files(" + campos + ")&q=" + Redes.Q(q) + (pag != null ? "&pageToken=" + pag : ""), tok);
                    foreach (var x in d["files"]?.AsArray() ?? new JsonArray()) l.Add(x);
                    pag = (string)d["nextPageToken"];
                } while (pag != null);
                return l;
            }
            async Task<string> Pasta(string nome, string pai) => (string)(await Listar($"name='{nome}' and mimeType='{Redes.TipoPasta}' and trashed=false and '{pai}' in parents", "id")).FirstOrDefault()?["id"];
            Func<Task<byte[]>> Baixar(string id) => async () =>
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, Redes.Api + "files/" + id + "?alt=media"); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
                using var r = await Redes.http.SendAsync(req);
                if (!r.IsSuccessStatusCode) throw new ErroUsuario($"Google Drive ({(int)r.StatusCode}) ao baixar um evento");
                return await r.Content.ReadAsByteArrayAsync();
            };
            var raiz = await Pasta("MiguelAngelus", "root");
            if (raiz == null) return null;
            var pev = await Pasta("eventos", raiz);   // (23/12) sem eventos ainda: lê só a config (comunidades)
            if (pev != null)
            foreach (var x in await Listar($"'{pev}' in parents and trashed=false", "id,name,modifiedTime"))
                if (((string)x["name"] ?? "").EndsWith(".json")) f.Eventos.Add(((string)x["name"], (string)x["modifiedTime"] ?? "", Baixar((string)x["id"])));
            var prem = await Pasta("removidos", raiz);
            if (prem != null) f.Removidos.AddRange((await Listar($"'{prem}' in parents and trashed=false and name contains 'config__sece-'", "name")).Select(x => (string)x["name"] ?? ""));
            var pcfg = await Pasta("config", raiz);
            if (pcfg != null)
            {
                var a = (await Listar($"name='agenda.json' and trashed=false and '{pcfg}' in parents", "id,modifiedTime")).FirstOrDefault();
                if (a != null) { f.ModLocais = (string)a["modifiedTime"] ?? ""; f.LerLocais = Baixar((string)a["id"]); }
            }
            return f;
        }

        // ---------------------------------------------------------------- de cada arquivo, só o que é público
        static string S(JsonNode n, string k) => n?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        static EventoSite DoArquivo(byte[] b, Dictionary<string, string> locais)
        {
            var o = JsonNode.Parse(b);
            var it = o?["item"] ?? o?["valor"]?["item"] ?? o;
            var e = new EventoSite
            {
                Id = Regex.Replace(S(o, "id") != "" ? S(o, "id") : S(it, "id"), "[^A-Za-z0-9_-]", "_"),
                Titulo = S(it, "titulo"), Data = S(it, "data"), DataFim = S(it, "dataFim"), Hora = S(it, "hora"), HoraFim = S(it, "horaFim"),
                Diario = it?["diario"]?.GetValueKind() == JsonValueKind.True,
                Descricao = S(it, "descricao"),
            };
            if (e.Titulo == "" || !DataOk.IsMatch(e.Data)) return null;
            if (!DataOk.IsMatch(e.DataFim)) e.DataFim = "";
            if (!HoraOk.IsMatch(e.Hora)) e.Hora = "";
            if (!HoraOk.IsMatch(e.HoraFim)) e.HoraFim = "";
            e.Diario = e.Diario && e.DataFim != "" && string.CompareOrdinal(e.DataFim, e.Data) > 0;
            e.Local = S(it, "localTexto");
            if (e.Local == "" && locais.TryGetValue(S(it, "localId"), out var l)) e.Local = l;
            if (e.Titulo.Length > 120) e.Titulo = e.Titulo.Substring(0, 120);
            if (e.Descricao.Length > 300) e.Descricao = e.Descricao.Substring(0, 300);
            if (e.Local.Length > 160) e.Local = e.Local.Substring(0, 160);
            e.Cartaz = S(it, "cartaz");   // por enquanto o data: URL; vira arquivo em Varrer
            return e;
        }
        static Dictionary<string, string> Locais(byte[] b)
        {
            var d = new Dictionary<string, string>();
            try
            {
                var o = JsonNode.Parse(b); var v = o?["valor"] ?? o;
                foreach (var l in v?["locais"]?.AsArray() ?? new JsonArray())
                {
                    var tipo = S(l, "tipo"); var nome = S(l, "nome"); var end = S(l, "endereco");
                    var txt = string.Join(", ", new[] { (tipo != "" && tipo != "Outro" ? tipo + " " : "") + nome, end }.Where(x => x.Trim() != ""));
                    if (S(l, "id") != "" && txt.Trim() != "") d[S(l, "id")] = txt.Trim();
                }
            }
            catch { }
            return d;
        }

        // cartaz: data:image/...;base64 → cópia com lado maior 800
        static byte[] CopiaCartaz(string dataUrl)
        {
            var m = Regex.Match(dataUrl ?? "", @"^data:image/(jpeg|jpg|png|webp);base64,(.+)$", RegexOptions.Singleline);
            if (!m.Success) return null;
            try
            {
                var b = Convert.FromBase64String(m.Groups[2].Value);
                var tmp = Path.Combine(Path.GetTempPath(), "clarapress-cartaz-" + Guid.NewGuid().ToString("N") + ".jpg");
                using (var ms = new MemoryStream(b)) using (var img = Image.FromStream(ms)) Fotos.Reduzir(img, 800, tmp, 80);
                var saida = File.ReadAllBytes(tmp); try { File.Delete(tmp); } catch { }
                return saida;
            }
            catch { return null; }
        }
        static string Marca(string s) { using var h = SHA1.Create(); return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Substring(0, 10).ToLowerInvariant(); }

        // ---------------------------------------------------------------- a varredura: true se a agenda da redação mudou
        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo a agenda da Secretaria…");
                var f = await Abrir();
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (f == null) { UltimoResultado = "a Secretaria ainda não mandou eventos para a nuvem"; return false; }
                var hoje = Hoje;
                var chave = hoje + "|" + f.ModLocais + "|" + string.Join(";", f.Eventos.OrderBy(x => x.nome).Select(x => x.nome + "@" + x.mod)) + "|" + string.Join(";", f.Removidos.OrderBy(x => x));
                if (!forcar && chave == chaveVista) { UltimoResultado = "nada novo na agenda"; return false; }

                var removidos = new HashSet<string>(f.Removidos.Select(n => Regex.Replace(n, @"^config__|\.json$", "")));
                var cfgAgenda = f.LerLocais != null ? await f.LerLocais() : null;
                var locais = cfgAgenda != null ? Locais(cfgAgenda) : new Dictionary<string, string>();
                // (23/12) ⛪ Matriz, capelas e celebrações da semana, do mesmo arquivo (Comunidades.cs)
                var comBytes = cfgAgenda != null ? Comunidades.Bytes(Comunidades.Montar(cfgAgenda, DateTime.Today)) : null;
                var comAntes = await Repos.Redacao.Ler("comunidades.json");
                var comMudou = comBytes != null && (comAntes == null || !comAntes.AsSpan().SequenceEqual(comBytes));
                var trava = new System.Threading.SemaphoreSlim(6);
                var lidos = await Task.WhenAll(f.Eventos.Where(x => !removidos.Contains(Path.GetFileNameWithoutExtension(x.nome))).Select(async x =>
                {
                    await trava.WaitAsync();
                    try { return DoArquivo(await x.ler(), locais); }
                    catch { return null; }
                    finally { trava.Release(); }
                }));
                var lista = lidos.Where(e => e != null && string.CompareOrdinal(e.Fim, hoje) >= 0 && !removidos.Contains(e.Id))
                    .GroupBy(e => e.Id).Select(g => g.First())
                    .OrderBy(e => e.Data).ThenBy(e => e.Hora).Take(60).ToList();

                var antes = await Ler(); var porId = antes.ToDictionary(e => e.Id);
                var mud = new Dictionary<string, byte[]>(); int novos = 0;
                foreach (var e in lista)
                {
                    var url = e.Cartaz; e.Cartaz = "";
                    if (!porId.ContainsKey(e.Id)) novos++;
                    if (string.IsNullOrEmpty(url)) continue;
                    var nome = e.Id + "-" + Marca(url) + ".jpg";
                    if (porId.TryGetValue(e.Id, out var a) && a.Cartaz == nome) { e.Cartaz = nome; continue; }   // mesmo cartaz, já guardado
                    andamento?.Invoke($"guardando o cartaz de \"{e.Titulo}\"…");
                    var b = CopiaCartaz(url);
                    if (b != null) { e.Cartaz = nome; mud["agenda/" + nome] = b; }
                }
                var ficam = new HashSet<string>(lista.Select(e => e.Cartaz).Where(c => c != ""));
                foreach (var a in antes.Where(a => a.Cartaz != "" && !ficam.Contains(a.Cartaz))) mud["agenda/" + a.Cartaz] = null;
                chaveVista = chave;
                var agendaIgual = JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js);
                if (agendaIgual && !comMudou) { UltimoResultado = "nada novo na agenda"; return false; }
                if (comMudou) mud["comunidades.json"] = comBytes;
                if (!agendaIgual) mud["agenda.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js);
                await Repos.Redacao.Gravar(mud, $"Agenda: {lista.Count} evento(s) por vir" + (novos > 0 ? $" ({novos} novo(s))" : ""), Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = novos > 0 ? $"{novos} evento(s) novo(s) na agenda" : "agenda atualizada";
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { chaveVista = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}
