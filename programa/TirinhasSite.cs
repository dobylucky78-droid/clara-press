// (23/12/2026) Tirinhas do santo do dia na área "Infantil": o Clara Studio desenha, a Pascom aprova com um clique e só o
// aprovado vai para "MiguelAngelus/Studio/Tirinhas" (aaaa-mm-dd.jpg + tirinhas.json). Aqui: na varredura de hora em hora,
// só as de hoje para trás (as aprovadas para os próximos dias esperam o dia delas), as 30 mais novas, copiadas para a
// redação (tirinhas.json + tirinhas/<data>.jpg). Muda de dia → a de hoje entra sozinha.
// Teste: PRESS_TIRINHAS_TESTE = pasta local com tirinhas.json e as imagens (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class TirinhaSite
    {
        public string Data { get; set; } = "";       // aaaa-mm-dd
        public string Santo { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Alt { get; set; } = "";
        public string Arquivo { get; set; } = "";    // em tirinhas/
    }

    static class TirinhasSite
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_TIRINHAS_TESTE") : null;
        static readonly Regex DataOk = new Regex(@"^\d{4}-\d{2}-\d{2}$");
        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string modVisto = "", diaVisto = "", sufixoVisto = "";
        static byte[] indice;
        static bool rodando;
        internal static Func<DateTime> Hoje = () => DateTime.Today;   // o teste muda o "hoje"

        public static async Task<List<TirinhaSite>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("tirinhas.json"); return b == null ? new List<TirinhaSite>() : JsonSerializer.Deserialize<List<TirinhaSite>>(b, js) ?? new List<TirinhaSite>(); }
            catch { return new List<TirinhaSite>(); }
        }
        public static Task<byte[]> Imagem(string arquivo) => Repos.Redacao.Ler("tirinhas/" + arquivo);

        static Task<(byte[] b, string mod)?> LerNuvem(string nome, string jaVi) =>
            Redes.LerArquivo("Studio/Tirinhas", nome, jaVi, Teste == null ? null : Path.Combine(Teste, nome));

        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo as tirinhas aprovadas…");
                var hoje = Hoje().ToString("yyyy-MM-dd");
                var lido = await LerNuvem("tirinhas.json", forcar || indice == null ? "" : modVisto);
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (lido == null) { UltimoResultado = "nenhuma tirinha aprovada ainda"; indice = null; return false; }
                if (lido.Value.b != null) indice = lido.Value.b;
                else if (diaVisto == hoje) { UltimoResultado = "nada novo nas tirinhas" + sufixoVisto; return false; }
                modVisto = lido.Value.mod; diaVisto = hoje;

                var todas = (JsonNode.Parse(indice)?["lista"]?.AsArray() ?? new JsonArray()).Select(x => new TirinhaSite
                {
                    Data = (string)x["data"] ?? "", Santo = ((string)x["santo"] ?? "").Trim(), Titulo = ((string)x["titulo"] ?? "").Trim(), Alt = ((string)x["alt"] ?? "").Trim(), Arquivo = (string)x["arquivo"] ?? "",
                }).Where(t => DataOk.IsMatch(t.Data) && t.Arquivo == t.Data + ".jpg").GroupBy(t => t.Data).Select(g => g.Last()).ToList();
                var lista = todas.Where(t => string.CompareOrdinal(t.Data, hoje) <= 0).OrderByDescending(t => t.Data).Take(30).ToList();
                foreach (var t in lista) { if (t.Santo.Length > 60) t.Santo = t.Santo[..60]; if (t.Titulo.Length > 60) t.Titulo = t.Titulo[..60]; if (t.Alt.Length > 1200) t.Alt = t.Alt[..1200]; }
                var esperando = todas.Count(t => string.CompareOrdinal(t.Data, hoje) > 0);

                var antes = await Ler(); var tinha = antes.Select(a => a.Data).ToHashSet();
                var mud = new Dictionary<string, byte[]>(); int novas = 0;
                foreach (var t in lista.Where(t => !tinha.Contains(t.Data)))
                {
                    andamento?.Invoke($"baixando a tirinha de {t.Data[8..]}/{t.Data[5..7]}…");
                    var img = await LerNuvem(t.Arquivo, "");
                    if (img?.b == null || img.Value.b.Length < 100 || img.Value.b[0] != 0xFF || img.Value.b[1] != 0xD8) { t.Arquivo = ""; continue; }   // só JPG
                    mud["tirinhas/" + t.Arquivo] = img.Value.b; novas++;
                }
                lista = lista.Where(t => t.Arquivo != "").ToList();
                var ficam = lista.Select(t => t.Arquivo).ToHashSet();
                foreach (var a in antes.Where(a => !ficam.Contains(a.Arquivo))) mud["tirinhas/" + a.Arquivo] = null;
                var sufixo = esperando > 0 ? $" ({esperando} aprovada(s) esperando o dia)" : ""; sufixoVisto = sufixo;
                if (JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { UltimoResultado = "nada novo nas tirinhas" + sufixo; return false; }
                mud["tirinhas.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js);
                await Repos.Redacao.Gravar(mud, $"Tirinhas: {lista.Count} no site" + (novas > 0 ? $" ({novas} nova(s))" : ""), Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = (novas > 0 ? $"{novas} tirinha(s) nova(s) no site" : "tirinhas atualizadas") + sufixo;
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { modVisto = ""; diaVisto = ""; sufixoVisto = ""; indice = null; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}