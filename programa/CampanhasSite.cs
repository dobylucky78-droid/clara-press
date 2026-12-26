// (23/12/2026) 💝 Campanhas da Secretaria no site: as abertas (e as encerradas com "agradecimento"), com a arte do Canva,
// o andamento e o Pix da campanha — o mesmo que já vai para o telão (pasta "MiguelAngelus/campanhas" da nuvem, secc-<id>).
//  - Só o público: título, descrição curta, arte (cópia de 1000 px), percentual, valores só se "mostrar valores" estiver
//    marcado na Secretaria, e o QR/chave Pix da campanha (que o telão já mostra para todos). Pausada não aparece.
//  - Grava campanhas.json + campanhas/<id>-<marca>.jpg na redação; lê na varredura de hora em hora (só baixa se mudou).
//  - Teste: PRESS_CAMPANHAS_TESTE = pasta com os .json (só junto com PRESS_REPO_LOCAL).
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
    sealed class CampanhaSite
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string Arte { get; set; } = "";       // arquivo em campanhas/
        public string Qr { get; set; } = "";         // arquivo em campanhas/
        public string Chave { get; set; } = "";
        public double Pct { get; set; }              // 0..100+
        public string Valores { get; set; } = "";    // "R$ 3.000 de R$ 10.000" (só com "mostrar valores")
        public bool Agradecimento { get; set; }      // encerrada, com agradecimento
    }

    static class CampanhasSite
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_CAMPANHAS_TESTE") : null;
        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string chaveVista = "";
        static bool rodando;

        public static async Task<List<CampanhaSite>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("campanhas.json"); return b == null ? new List<CampanhaSite>() : JsonSerializer.Deserialize<List<CampanhaSite>>(b, js) ?? new List<CampanhaSite>(); }
            catch { return new List<CampanhaSite>(); }
        }
        public static Task<byte[]> Imagem(string arquivo) => Repos.Redacao.Ler("campanhas/" + arquivo);

        static string S(JsonNode n, string k) => n?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : "";
        static double N(JsonNode n, string k) { try { var x = n?[k]; if (x == null) return 0; return x.GetValueKind() == JsonValueKind.Number ? (double)x : double.TryParse(x.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : 0; } catch { return 0; } }
        static string Reais(double v) => v.ToString(v % 1 == 0 ? "C0" : "C2", new System.Globalization.CultureInfo("pt-BR"));

        // de um arquivo da nuvem → a campanha pública (null = não vai ao site); arte/qr ficam com o data: URL até Varrer
        public static CampanhaSite DoArquivo(byte[] b, out string arte, out string qr)
        {
            arte = qr = null;
            var o = JsonNode.Parse(b);
            var c = o?["item"] ?? o?["valor"]?["item"] ?? o?["valor"] ?? o;
            var id = Regex.Replace(S(o, "id") != "" ? S(o, "id") : S(c, "id"), "[^A-Za-z0-9_-]", "_");
            var status = S(c, "status"); if (status == "") status = "ativa";
            var agradecer = c?["agradecer"]?.GetValueKind() == JsonValueKind.True;
            if (id == "" || S(c, "titulo") == "" || !(status == "ativa" || (status == "encerrada" && agradecer))) return null;
            double meta = N(c, "meta"), obtido = N(c, "obtido");
            // (25/12/2026) "Não mostrar a meta" na Secretaria: no site, só o cartaz e o QR (sem percentual nem valores)
            var semMeta = S(c, "mostrador") == "nenhum";
            var pct = semMeta ? 0 : meta > 0 ? obtido / meta * 100 : Math.Max(0, N(c, "pct"));
            var valores = !semMeta && c?["mostrarValores"]?.GetValueKind() == JsonValueKind.True && (meta > 0 || obtido > 0)
                ? (meta > 0 ? $"{Reais(obtido)} de {Reais(meta)}" : $"{Reais(obtido)} arrecadados") : "";
            var desc = S(c, "descricao"); if (desc.Length > 400) desc = desc.Substring(0, 397).TrimEnd() + "…";
            var tit = S(c, "titulo"); if (tit.Length > 120) tit = tit.Substring(0, 120);
            var chave = status == "ativa" ? S(c, "chave") : ""; if (chave.Length > 100) chave = "";
            arte = S(c, "arte"); qr = status == "ativa" ? S(c, "qr") : "";
            return new CampanhaSite { Id = id, Titulo = tit, Descricao = desc, Chave = chave, Pct = Math.Round(pct, 1), Valores = valores, Agradecimento = status == "encerrada" };
        }

        static byte[] Copia(string dataUrl, int lado, int qualidade)
        {
            var m = Regex.Match(dataUrl ?? "", @"^data:image/(jpeg|jpg|png|webp);base64,(.+)$", RegexOptions.Singleline);
            if (!m.Success) return null;
            try
            {
                var b = Convert.FromBase64String(m.Groups[2].Value);
                var tmp = Path.Combine(Path.GetTempPath(), "clarapress-camp-" + Guid.NewGuid().ToString("N") + ".jpg");
                using (var ms = new MemoryStream(b)) using (var img = Image.FromStream(ms)) Fotos.Reduzir(img, lado, tmp, qualidade);
                var saida = File.ReadAllBytes(tmp); try { File.Delete(tmp); } catch { }
                return saida;
            }
            catch { return null; }
        }
        static string Marca(string s) { using var h = SHA1.Create(); return Convert.ToHexString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Substring(0, 10).ToLowerInvariant(); }

        static async Task<List<(string nome, string mod, Func<Task<byte[]>> ler)>> Arquivos()
        {
            var l = new List<(string, string, Func<Task<byte[]>>)>();
            if (Teste != null)
            {
                if (!Directory.Exists(Teste)) return null;
                foreach (var a in Directory.GetFiles(Teste, "*.json")) { var c = a; l.Add((Path.GetFileName(c), File.GetLastWriteTimeUtc(c).ToString("o"), () => Task.FromResult(File.ReadAllBytes(c)))); }
                return l;
            }
            var tok = await Redes.Token();
            async Task<JsonArray> Listar(string q, string campos) => (await Redes.Get(Redes.Api + "files?pageSize=1000&fields=files(" + campos + ")&q=" + Redes.Q(q), tok))["files"]?.AsArray() ?? new JsonArray();
            var raiz = (string)(await Listar($"name='MiguelAngelus' and mimeType='{Redes.TipoPasta}' and trashed=false and 'root' in parents", "id")).FirstOrDefault()?["id"];
            if (raiz == null) return null;
            var pasta = (string)(await Listar($"name='campanhas' and mimeType='{Redes.TipoPasta}' and trashed=false and '{raiz}' in parents", "id")).FirstOrDefault()?["id"];
            if (pasta == null) return null;
            foreach (var x in await Listar($"'{pasta}' in parents and trashed=false", "id,name,modifiedTime"))
            {
                var id = (string)x["id"]; var nome = (string)x["name"] ?? "";
                if (!nome.EndsWith(".json")) continue;
                l.Add((nome, (string)x["modifiedTime"] ?? "", async () =>
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, Redes.Api + "files/" + id + "?alt=media"); req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tok);
                    using var r = await Redes.http.SendAsync(req);
                    if (!r.IsSuccessStatusCode) throw new ErroUsuario($"Google Drive ({(int)r.StatusCode}) ao baixar uma campanha");
                    return await r.Content.ReadAsByteArrayAsync();
                }));
            }
            return l;
        }

        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo as campanhas da Secretaria…");
                var arqs = await Arquivos();
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (arqs == null) { UltimoResultado = "a Secretaria ainda não mandou campanhas para a nuvem"; return false; }
                var chave = string.Join(";", arqs.OrderBy(x => x.nome).Select(x => x.nome + "@" + x.mod));
                if (!forcar && chave == chaveVista) { UltimoResultado = "nada novo nas campanhas"; return false; }
                var antes = await Ler(); var porId = antes.ToDictionary(c => c.Id);
                var lista = new List<CampanhaSite>(); var mud = new Dictionary<string, byte[]>();
                foreach (var a in arqs)
                {
                    CampanhaSite c; string arte, qr;
                    try { c = DoArquivo(await a.ler(), out arte, out qr); } catch { continue; }
                    if (c == null || lista.Any(x => x.Id == c.Id)) continue;
                    porId.TryGetValue(c.Id, out var ant);
                    foreach (var (url, lado, q, campo) in new[] { (arte, 1000, 82, "arte"), (qr, 500, 92, "qr") })
                    {
                        if (string.IsNullOrEmpty(url)) continue;
                        var nome = c.Id + "-" + campo + "-" + Marca(url) + ".jpg";
                        var ja = campo == "arte" ? ant?.Arte : ant?.Qr;
                        if (ja == nome) { if (campo == "arte") c.Arte = nome; else c.Qr = nome; continue; }
                        andamento?.Invoke($"guardando a arte de \"{c.Titulo}\"…");
                        var b = Copia(url, lado, q);
                        if (b != null) { mud["campanhas/" + nome] = b; if (campo == "arte") c.Arte = nome; else c.Qr = nome; }
                    }
                    lista.Add(c);
                }
                lista = lista.OrderBy(c => c.Agradecimento).ThenBy(c => c.Titulo).ToList();
                var ficam = new HashSet<string>(lista.SelectMany(c => new[] { c.Arte, c.Qr }).Where(x => x != ""));
                foreach (var n in antes.SelectMany(c => new[] { c.Arte, c.Qr }).Where(x => x != "" && !ficam.Contains(x))) mud["campanhas/" + n] = null;
                chaveVista = chave;
                if (JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { UltimoResultado = "nada novo nas campanhas"; return false; }
                mud["campanhas.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js);
                await Repos.Redacao.Gravar(mud, $"Campanhas: {lista.Count} no site", Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = $"{lista.Count} campanha(s)";
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }
        public static void Esquecer() { chaveVista = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}
