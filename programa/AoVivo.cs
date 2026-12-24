// (23/12/2026) Área "Ao vivo" do site: as lives públicas do canal que o MiguelAngelus Cast grava na nuvem
// ("MiguelAngelus/Cast/ao-vivo.json": a que está no ar e as agendadas). Com o Press aberto, confere a cada 2 minutos
// (só a data do arquivo; baixa se mudou) e grava na redação (aovivo.json). As transmissões já feitas vêm da área
// Nas redes (vídeos do YouTube do tipo "live", do Clara Mídias). O site é estático: o aviso "no ar agora" e as
// agendadas que já passaram somem pelo próprio navegador de quem visita (data-ate), mesmo se o Press fechar no meio.
// Teste: PRESS_AOVIVO_TESTE = caminho de um ao-vivo.json local (só junto com PRESS_REPO_LOCAL).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class LiveSite
    {
        public string Id { get; set; } = "";
        public string Titulo { get; set; } = "";
        public string Inicio { get; set; } = "";     // aaaa-mm-ddTHH:mm (hora local)
        public string Estado { get; set; } = "";     // "aovivo" ou "agendada"
        public string Link { get; set; } = "";
    }

    static class AoVivo
    {
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
        static string Teste => Repos.ModoLocal ? Environment.GetEnvironmentVariable("PRESS_AOVIVO_TESTE") : null;
        static readonly Regex IdOk = new Regex(@"^[A-Za-z0-9_-]{6,20}$");

        public static DateTime? UltimaLeitura { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        public static string UltimoResultado { get; private set; } = "";
        static string modVisto = "";
        static bool rodando;

        public static async Task<List<LiveSite>> Ler()
        {
            try { var b = await Repos.Redacao.Ler("aovivo.json"); return b == null ? new List<LiveSite>() : JsonSerializer.Deserialize<List<LiveSite>>(b, js) ?? new List<LiveSite>(); }
            catch { return new List<LiveSite>(); }
        }

        // true se a lista da redação mudou
        public static async Task<bool> Varrer(Action<string> andamento, bool forcar = false)
        {
            if (rodando || Equipe.Logado == null) return false;
            rodando = true;
            try
            {
                andamento?.Invoke("lendo as transmissões do Cast…");
                var lido = await Redes.LerArquivo("Cast", "ao-vivo.json", forcar ? "" : modVisto, Teste);
                UltimaLeitura = DateTime.Now; UltimoErro = "";
                if (lido == null) { UltimoResultado = "o Cast ainda não mandou as transmissões"; return false; }
                modVisto = lido.Value.mod;
                if (lido.Value.b == null) { UltimoResultado = "nada novo nas transmissões"; return false; }
                var lista = (JsonNode.Parse(lido.Value.b)?["lista"]?.AsArray() ?? new JsonArray())
                    .Select(x => new LiveSite
                    {
                        Id = (string)x["id"] ?? "", Titulo = ((string)x["titulo"] ?? "").Trim(), Inicio = (string)x["inicio"] ?? "",
                        Estado = (string)x["estado"] == "aovivo" ? "aovivo" : "agendada",
                    })
                    .Where(l => IdOk.IsMatch(l.Id))
                    .Select(l => { l.Link = "https://www.youtube.com/watch?v=" + l.Id; if (l.Titulo.Length > 140) l.Titulo = l.Titulo.Substring(0, 140); return l; })
                    .OrderBy(l => l.Estado == "aovivo" ? 0 : 1).ThenBy(l => l.Inicio).Take(10).ToList();
                var antes = await Ler();
                if (JsonSerializer.Serialize(antes, js) == JsonSerializer.Serialize(lista, js)) { UltimoResultado = "nada novo nas transmissões"; return false; }
                var noAr = lista.FirstOrDefault(l => l.Estado == "aovivo");
                await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["aovivo.json"] = JsonSerializer.SerializeToUtf8Bytes(lista, js) },
                    noAr != null ? "Ao vivo: " + noAr.Titulo : $"Ao vivo: {lista.Count} transmissão(ões) agendada(s)", Equipe.Logado?.Nome ?? "Clara Press");
                UltimoResultado = noAr != null ? "🔴 no ar: " + noAr.Titulo : lista.Count > 0 ? $"{lista.Count} transmissão(ões) agendada(s)" : "nenhuma transmissão no ar nem agendada";
                return true;
            }
            catch (Exception e) { UltimoErro = e.Message; UltimoResultado = ""; return false; }
            finally { rodando = false; }
        }

        public static void Esquecer() { modVisto = ""; UltimaLeitura = null; UltimoErro = ""; UltimoResultado = ""; }
        public static object Info() => new { lida = UltimaLeitura, erro = UltimoErro, resultado = UltimoResultado };
    }
}
