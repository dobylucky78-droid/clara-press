// (23/12/2026) Área "Infantil" do site: os vídeos 2-D/3-D dos personagens que o Clara Studio mandou com 🧸 "Publicar no
// site" e o Clara Mídias publicou no YouTube como "feito para crianças" (lista pública "MiguelAngelus/Midias/infantil.json").
// Varredura de hora em hora (junto com as outras): só baixa se mudou; guarda uma cópia pequena da miniatura (o site não
// chama o YouTube até a pessoa clicar para assistir) e grava na redação (infantil.json + infantil/<id>.jpg).
// Teste: PRESS_INFANTIL_TESTE = caminho de um infantil.json local (só junto com PRESS_REPO_LOCAL); as miniaturas, nesse
// caso, podem ser caminhos locais no campo "capa".
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class VideoInfantil
    {
        public string Id { get; set; } = "";         // id do vídeo no YouTube
        public string Titulo { get; set; } = "";
        public string Descricao { get; set; } = "";
        public string Data { get; set; } = "";       // aaaa-mm-ddTHH:mm
        public string Capa { get; set; } = "";       // arquivo em infantil/ ou ""
    }

    static class InfantilSite
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_INFANTIL_TESTE") : null;
        static readonly Regex IdOk = new Regex(@"^[A-Za-z0-9_-]{6,20}$");
        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string modVisto = "";
        static bool rodando;

        public static async Task<List<VideoInfantil>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("infantil.json"); return b == null ? new List<VideoInfantil>() : JsonSerializer.Deserialize<List<VideoInfantil>>(b, js) ?? new List<VideoInfantil>(); }
            catch { return new List<VideoInfantil>(); }
        }
        public static Task<byte[]> Capa(string arquivo) => Repos.Redacao.Ler("infantil/" + arquivo);

        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo os vídeos da área Infantil…");
                var lido = await Redes.LerArquivo("Midias", "infantil.json", forcar ? "" : modVisto, Teste);
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (lido == null) { UltimoResultado = "nenhum vídeo mandado pelo Studio ainda"; return false; }
                modVisto = lido.Value.mod;
                if (lido.Value.b == null) { UltimoResultado = "nada novo na área Infantil"; return false; }
                var cru = (JsonNode.Parse(lido.Value.b)?["lista"]?.AsArray() ?? new JsonArray()).ToList();
                var lista = cru.Select(x => new VideoInfantil
                {
                    Id = (string)x["id"] ?? "", Titulo = ((string)x["titulo"] ?? "").Trim(), Descricao = ((string)x["descricao"] ?? "").Trim(), Data = (string)x["data"] ?? "",
                }).Where(v => IdOk.IsMatch(v.Id)).GroupBy(v => v.Id).Select(g => g.First()).OrderByDescending(v => v.Data).Take(60).ToList();
                foreach (var v in lista) { if (v.Titulo.Length > 90) v.Titulo = v.Titulo.Substring(0, 90); if (v.Descricao.Length > 300) v.Descricao = v.Descricao.Substring(0, 300); }

                var antes = await Ler(); var porId = antes.ToDictionary(v => v.Id);
                var mud = new Dictionary<string, byte[]>(); int novos = 0;
                foreach (var v in lista)
                {
                    if (porId.TryGetValue(v.Id, out var a) && a.Capa != "") { v.Capa = a.Capa; continue; }
                    if (a == null) novos++;
                    andamento?.Invoke($"guardando a miniatura de \"{v.Titulo}\"…");
                    var url = Teste != null ? (string)cru.FirstOrDefault(x => (string)x["id"] == v.Id)?["capa"] : null;
                    var b = await Redes.BaixarCapa(string.IsNullOrEmpty(url) ? $"https://i.ytimg.com/vi/{v.Id}/hqdefault.jpg" : url);
                    if (b != null) { v.Capa = v.Id + ".jpg"; mud["infantil/" + v.Capa] = b; }
                }
                var ficam = new HashSet<string>(lista.Select(v => v.Capa).Where(c => c != ""));
                foreach (var a in antes.Where(a => a.Capa != "" && !ficam.Contains(a.Capa))) mud["infantil/" + a.Capa] = null;
                if (JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { UltimoResultado = "nada novo na área Infantil"; return false; }
                mud["infantil.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js);
                await Repos.Redacao.Gravar(mud, $"Infantil: {lista.Count} vídeo(s)" + (novos > 0 ? $" ({novos} novo(s))" : ""), Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = novos > 0 ? $"{novos} vídeo(s) novo(s) na área Infantil" : "área Infantil atualizada";
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { modVisto = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}