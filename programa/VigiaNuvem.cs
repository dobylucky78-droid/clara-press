// (31/12/2026) 📨 Atualização "empurrada": em vez de esperar a leitura de hora em hora, o Press pergunta ao Google Drive a
// cada minuto "o que mudou desde a última vez?" (API de mudanças: changes.list com o pageToken). É uma consulta leve, que
// quase sempre responde "nada". Quando muda um arquivo que o site usa, a varredura roda na hora (e publica sozinha, se
// estiver ligado). A leitura de hora em hora continua como rede de segurança.
//  - O "push de verdade" do Google (webhook) precisa de um endereço público na internet: não serve para programa de computador.
//  - Só as pastas que alimentam o site contam: MiguelAngelus/Midias (redes, infantil), site (pastorais), Cast (ao vivo),
//    Studio/Tirinhas, eventos, removidos, campanhas e o config/agenda.json. O resto da nuvem (roteiros, cantos…) é ignorado.
//  - Usa o mesmo acesso da leitura (Redes.Token: o da Secretaria/MiguelAngelus deste computador, ou a conta do Press).
//  - Teste (só com PRESS_REPO_LOCAL): olha a data dos arquivos/pastas PRESS_*_TESTE no lugar do Drive.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    static class VigiaNuvem
    {
        static string pageToken, tok;
        static DateTime tokVence;
        static Dictionary<string, string> pastas;           // id da pasta → nome ("Midias", "site"…)
        static DateTime pastasLidas;
        static string configId;                             // MiguelAngelus/config: lá só o agenda.json interessa
        public static string UltimoAviso { get; private set; } = "";      // "Clara Mídias às 14h32"
        public static DateTime? UltimaConsulta { get; private set; }
        public static string UltimoErro { get; private set; } = "";
        static readonly Dictionary<string, string> NomePrograma = new Dictionary<string, string>
        {
            ["Midias"] = "Clara Mídias", ["site"] = "Secretaria", ["Cast"] = "Cast", ["Tirinhas"] = "Clara Studio",
            ["eventos"] = "Secretaria", ["removidos"] = "Secretaria", ["campanhas"] = "Secretaria", ["config"] = "Secretaria",
        };

        // devolve de onde veio a mudança ("Clara Mídias", "Secretaria e Cast"…) ou null se nada do site mudou
        public static async Task<string> Mudou()
        {
            try
            {
                var r = Repos.ModoLocal ? MudouTeste() : await MudouDrive();
                UltimaConsulta = DateTime.Now; UltimoErro = "";
                if (r != null) UltimoAviso = $"{r} às {DateTime.Now:HH}h{DateTime.Now:mm}";
                return r;
            }
            catch (Exception e)
            {
                // sem acesso à nuvem neste computador, ou o Google fora: a leitura de hora em hora segue normal
                tok = null;
                if (UltimoErro != e.Message) Registro.Info("vigia da nuvem: " + e.Message);
                UltimoErro = e.Message; return null;
            }
        }
        public static void Esquecer() { pageToken = null; tok = null; pastas = null; configId = null; teste.Clear(); }

        static async Task<string> MudouDrive()
        {
            if (tok == null || DateTime.Now > tokVence) { tok = await Redes.Token(); tokVence = DateTime.Now.AddMinutes(50); }
            if (pageToken == null)
            {
                pageToken = (string)(await Redes.Get(Redes.Api + "changes/startPageToken", tok))["startPageToken"];
                return null;                        // primeira vez: só marca o ponto de partida
            }
            if (pastas == null || DateTime.Now - pastasLidas > TimeSpan.FromHours(1)) await LerPastas(tok);
            var de = new SortedSet<string>();
            for (var volta = 0; volta < 20; volta++)       // mais de 20 páginas de mudanças num minuto: o resto fica para o próximo
            {
                var d = await Redes.Get(Redes.Api + "changes?pageSize=200&spaces=drive&includeRemoved=true&pageToken=" + Uri.EscapeDataString(pageToken)
                    + "&fields=" + Redes.Q("nextPageToken,newStartPageToken,changes(fileId,removed,file(name,parents,trashed))"), tok);
                foreach (var c in d["changes"]?.AsArray() ?? new JsonArray())
                {
                    var f = c?["file"]; var nome = (string)f?["name"] ?? "";
                    foreach (var p in f?["parents"]?.AsArray() ?? new JsonArray())
                    {
                        var pid = (string)p; if (pid == null || !pastas.TryGetValue(pid, out var qual)) continue;
                        if (pid == configId && nome != "agenda.json") continue;
                        de.Add(NomePrograma.GetValueOrDefault(qual, qual));
                    }
                }
                if (d["newStartPageToken"] is JsonNode ns) { pageToken = (string)ns; break; }
                pageToken = (string)d["nextPageToken"];
                if (pageToken == null) break;
            }
            return de.Count == 0 ? null : string.Join(" e ", de);
        }

        static async Task LerPastas(string tok)
        {
            async Task<string> Achar(string nome, string pai)
            {
                var l = (await Redes.Get(Redes.Api + "files?fields=files(id)&q=" + Redes.Q($"name='{nome}' and mimeType='{Redes.TipoPasta}' and trashed=false and '{pai}' in parents"), tok))["files"]?.AsArray();
                return l != null && l.Count > 0 ? (string)l[0]["id"] : null;
            }
            var p = new Dictionary<string, string>();
            var raiz = await Achar("MiguelAngelus", "root");
            if (raiz != null)
            {
                foreach (var n in new[] { "Midias", "site", "Cast", "eventos", "removidos", "campanhas", "config" })
                    if (await Achar(n, raiz) is string id) p[id] = n;
                if (await Achar("Studio", raiz) is string st && await Achar("Tirinhas", st) is string ti) p[ti] = "Tirinhas";
            }
            configId = p.FirstOrDefault(x => x.Value == "config").Key;
            pastas = p; pastasLidas = DateTime.Now;
        }

        // ---------------------------------------------------------------- teste: a data mais nova de cada fonte local
        static readonly Dictionary<string, DateTime> teste = new Dictionary<string, DateTime>();
        static string MudouTeste()
        {
            var fontes = new (string env, string programa)[] { ("PRESS_REDES_TESTE", "Clara Mídias"), ("PRESS_INFANTIL_TESTE", "Clara Mídias"), ("PRESS_PASTORAIS_TESTE", "Secretaria"),
                ("PRESS_AGENDA_TESTE", "Secretaria"), ("PRESS_CAMPANHAS_TESTE", "Secretaria"), ("PRESS_AOVIVO_TESTE", "Cast"), ("PRESS_TIRINHAS_TESTE", "Clara Studio") };
            var de = new SortedSet<string>(); bool primeira = teste.Count == 0;
            foreach (var (env, prog) in fontes)
            {
                var c = Environment.GetEnvironmentVariable(env); if (string.IsNullOrEmpty(c)) continue;
                var m = File.Exists(c) ? File.GetLastWriteTimeUtc(c)
                      : Directory.Exists(c) ? Directory.EnumerateFiles(c, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max() : default;
                if (teste.TryGetValue(env, out var antes) && antes != m) de.Add(prog);
                teste[env] = m;
            }
            return primeira || de.Count == 0 ? null : string.Join(" e ", de);
        }
    }
}
