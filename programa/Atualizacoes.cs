// (31/12/2026) 🕘 Registro de atualizações do site: cada vez que o site muda de verdade (⟳ Atualizar o site, ✓ Aprovar e
// publicar, Tirar do site, publicação sozinha da varredura), guarda dia, hora, o que mudou, quem fez e se deu certo.
//  - Fica na redação ("atualizacoes.json"), que vai para os outros computadores da equipe; os últimos 500.
//  - "O site já estava igual" não entra (a varredura de hora em hora encheria o registro de nada).
//  - Nada de dados de fiéis: só a mensagem da publicação (título do registro, "Nas redes e Agenda…") e o nome de quem publicou.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class AtualizacaoSite
    {
        public DateTime Quando { get; set; }
        public string OQue { get; set; } = "";
        public string Quem { get; set; } = "";       // nome de quem estava logado; "automático" na varredura
        public bool Ok { get; set; } = true;
        public string Erro { get; set; } = "";
    }

    static class Atualizacoes
    {
        public const string Arquivo = "atualizacoes.json";
        const int Maximo = 500;
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        static List<AtualizacaoSite> cache;
        static DateTime lido;
        public static void Esquecer() { cache = null; }   // trocou de site

        // a tela pergunta a cada varredura (2 min): lê da redação no máximo a cada 10 min, ou quando pedem (janela do registro)
        public static async Task<List<AtualizacaoSite>> Ler(bool forcar = true)
        {
            if (!forcar && cache != null && DateTime.Now - lido < TimeSpan.FromMinutes(10)) return cache;
            lido = DateTime.Now;
            try
            {
                var b = await Repos.Redacao.Ler(Arquivo);
                cache = b == null ? new List<AtualizacaoSite>() : JsonSerializer.Deserialize<List<AtualizacaoSite>>(b, js) ?? new List<AtualizacaoSite>();
            }
            catch { cache ??= new List<AtualizacaoSite>(); }
            return cache;
        }
        public static AtualizacaoSite Ultima => cache?.FirstOrDefault();

        // nunca derruba a publicação: se não conseguir gravar o registro, só anota no log do programa
        public static async Task Registrar(string oQue, bool automatico, Exception erro = null)
        {
            try
            {
                var l = await Ler();
                l.Insert(0, new AtualizacaoSite
                {
                    Quando = DateTime.Now, OQue = Corta(oQue ?? "", 200),
                    Quem = automatico ? "automático" : Corta(Equipe.Logado?.Nome ?? "", 80),
                    Ok = erro == null, Erro = erro == null ? "" : Corta(erro.Message, 300),
                });
                if (l.Count > Maximo) l.RemoveRange(Maximo, l.Count - Maximo);
                cache = l;
                await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { [Arquivo] = JsonSerializer.SerializeToUtf8Bytes(l, js) },
                    "registro de atualização do site", Equipe.Logado?.Nome ?? "Clara Press");
            }
            catch (Exception e) { Registro.Erro("registro de atualizações", e); }
        }
        static string Corta(string s, int n) => s.Length > n ? s.Substring(0, n) : s;

        // "Site atualizado em 31/12/2026 às 14h32" (o rodapé das páginas lê do atualizado.js)
        public static string TextoRodape(DateTime d) => $"Site atualizado em {d:dd/MM/yyyy} às {d:HH}h{d:mm}";
        public static byte[] ArquivoRodape(DateTime d) => System.Text.Encoding.UTF8.GetBytes(
            "document.querySelectorAll('[data-atualizado]').forEach(e=>{e.textContent=" + JsonSerializer.Serialize(TextoRodape(d)) + ";e.hidden=false})\n");
    }
}
