// 🤖 Conector de IA da Clara Press (29/12/2026, pedido do Marcio), no mesmo molde do Clara Studio: deixa uma IA (Claude ou outra
// que fale MCP) ler os registros do site e ESCREVER RASCUNHOS. Publicar, devolver, tirar do site e apagar ficam só com a pessoa,
// na própria Press (não há ferramenta para isso).
//  • na Press aberta: uma porta só deste computador (127.0.0.1) com senha sorteada a cada vez que liga; desligado de fábrica
//    (🤖 IA, no alto da janela). Só funciona com alguém logado: o rascunho sai no nome de quem está logado.
//  • "ClaraPress.exe --mcp" ou a extensão .mcpb (Node): o que o app da IA abre; só repassa os pedidos para a porta da Press aberta.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    static class ConectorIA
    {
        public const string Protocolo = "2025-06-18";
        static string PastaIA => Path.Combine(Program.PastaDados, "ia");
        static string ArqPorta => Path.Combine(PastaIA, "conector.json");
        static string ArqPermitir => Path.Combine(PastaIA, "ligado.txt");
        static bool DadosDeTeste => !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PRESS_DADOS"));
        // cópia fora do AppData (o app Claude, empacotado, pode ver uma cópia velha do AppData\Local)
        static string ArqPortaCasa => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".clarapress", "conector.json");

        public static bool Permitido
        {
            get { try { return File.Exists(ArqPermitir); } catch { return false; } }
            set { try { Directory.CreateDirectory(PastaIA); if (value) File.WriteAllText(ArqPermitir, "sim"); else if (File.Exists(ArqPermitir)) File.Delete(ArqPermitir); } catch { } }
        }

        // ------------------------------------------------------------------ as ferramentas
        static JsonObject Obj(params (string k, JsonNode v)[] p) { var o = new JsonObject(); foreach (var (k, v) in p) o[k] = v; return o; }
        static JsonObject T(string tipo, string desc) => Obj(("type", tipo), ("description", desc));
        static JsonObject Esquema(string[] req, params (string k, JsonNode v)[] props)
        {
            var o = Obj(("type", "object"), ("properties", Obj(props)));
            if (req.Length > 0) o["required"] = new JsonArray(req.Select(x => (JsonNode)x).ToArray());
            return o;
        }
        static readonly string[] Nada = Array.Empty<string>();

        public static JsonArray Ferramentas()
        {
            JsonObject F(string nome, string desc, JsonObject esquema, bool so_le = false)
            {
                var f = Obj(("name", nome), ("description", desc), ("inputSchema", esquema));
                f["annotations"] = Obj(("readOnlyHint", so_le), ("destructiveHint", false));
                return f;
            }
            return new JsonArray(new JsonNode[] {
                F("ver_site", "Mostra o site aberto na Clara Press: nome da paróquia, endereço do site, quem está logado (e o papel), as seções do Livro Tombo (id, nome, descrição) e quantos registros há em cada estado. Comece sempre por aqui.", Esquema(Nada), true),
                F("listar_registros", "Lista os registros do Livro Tombo/site: id, título, data, seção, estado (rascunho | revisao | publicada), se já está no site, se tem alteração pendente, autor, última mudança e o recado do revisor.", Esquema(Nada, ("busca", T("string", "filtra por título, data ou autor")), ("estado", T("string", "rascunho, revisao ou publicada"))), true),
                F("ler_registro", "Lê um registro inteiro (o rascunho, se houver; senão o publicado): título, data, seção, texto completo, fotos (arquivo, legenda, crédito), fontes, 'a confirmar' e o recado do revisor.", Esquema(new[] { "id" }, ("id", T("string", "id do registro"))), true),
                F("escrever_rascunho", "Cria um registro novo (sem id) ou muda um que já existe (com id) e guarda como RASCUNHO na redação — nada vai para o site. Só os campos enviados mudam. O texto aceita: **negrito**, *itálico*, '## Subtítulo' numa linha, '> citação' e [texto](https://link); parágrafos separados por linha em branco. data: '1957', '1957-03' ou '1957-03-19'. Com para_revisao=true, entra na fila 'Para revisar' (um revisor aprova e publica na Press). Registro publicado que for mudado vira 'alteração' (o site só muda quando um revisor aprovar). Escreva com fidelidade aos fatos que a pessoa der; marque a_confirmar=true quando houver dúvida.",
                    Esquema(Nada, ("id", T("string", "id de um registro existente; sem ele, cria um novo")), ("titulo", T("string", "")), ("data", T("string", "1957, 1957-03 ou 1957-03-19")),
                        ("data_aproximada", T("boolean", "a data é aproximada")), ("secao", T("string", "id da seção (ver_site)")), ("texto", T("string", "o texto do registro")),
                        ("fontes", T("string", "de onde veio a informação (documentos, depoimentos)")), ("a_confirmar", T("boolean", "há algo a confirmar")), ("para_revisao", T("boolean", "manda para a fila de revisão")))),
                F("adicionar_fotos", "Põe fotos, GIFs ou vídeos curtos do computador (caminhos completos) num registro, com legenda e crédito opcionais, e guarda como rascunho (ou alteração).",
                    Esquema(new[] { "id", "caminhos" }, ("id", T("string", "id do registro")), ("caminhos", Obj(("type", "array"), ("items", Obj(("type", "string"))))),
                        ("legendas", Obj(("type", "array"), ("items", Obj(("type", "string"))), ("description", "uma por arquivo, na mesma ordem"))), ("credito", T("string", "crédito de todas (ex.: Arquivo da paróquia)")))),
                F("mostrar_registro", "Abre o registro no editor da Clara Press, para a pessoa ver e revisar na tela.", Esquema(new[] { "id" }, ("id", T("string", "id do registro"))), true),
            });
        }

        public const string Instrucoes = "Ferramentas da Clara Press (o site da paróquia, que funciona como um Livro Tombo digital), no computador da pessoa. A Press precisa estar aberta, com alguém logado e o 🤖 IA ligado. Comece por ver_site. Você só lê e escreve RASCUNHOS (escrever_rascunho, adicionar_fotos): publicar no site, devolver, tirar do site e apagar ficam sempre com a pessoa, na Press. Não invente fatos, nomes ou datas: escreva o que a pessoa contar ou o que estiver nos documentos que ela der, e marque a_confirmar quando houver dúvida. Não ponha dados pessoais de fiéis (telefones, endereços, documentos, saúde) no texto.";

        // 🧩 extensão para o app Claude (.mcpb = zip com manifest.json + o repassador em Node)
        public static string GerarExtensao(string pastaDestino)
        {
            var origem = Path.Combine(Program.Pasta, "ia", "index.js");
            if (!File.Exists(origem)) throw new ErroUsuario("falta ia\\index.js na pasta do programa (reinstale a Clara Press)");
            Directory.CreateDirectory(pastaDestino);
            var arq = Path.Combine(pastaDestino, "Clara Press (extensão para o Claude).mcpb");
            var info = Obj(("versao", Program.Versao), ("protocolo", Protocolo), ("instrucoes", Instrucoes), ("ferramentas", Ferramentas()));
            var manifesto = Obj(
                ("manifest_version", "0.3"), ("name", "clara-press"), ("display_name", "Clara Press"), ("version", Program.Versao),
                ("description", "Deixa o Claude ler os registros do site da paróquia e escrever rascunhos na Clara Press. Publicar fica com você."),
                ("long_description", "Funciona só com a Clara Press aberta neste computador, com alguém logado e o 🤖 IA ligado (botão no alto da janela). O Claude lê os registros e escreve rascunhos, que aparecem na lista da Press; aprovar e publicar no site é sempre de um revisor, na própria Press."),
                ("author", Obj(("name", "Clara Press (série MiguelAngelus)"))), ("license", "MIT"),
                ("server", Obj(("type", "node"), ("entry_point", "server/index.js"),
                    ("mcp_config", Obj(("command", "node"), ("args", new JsonArray(new JsonNode[] { "${__dirname}/server/index.js", Program.PastaDados })))))),
                ("tools", new JsonArray(Ferramentas().Select(f => (JsonNode)Obj(("name", f["name"].GetValue<string>()), ("description", f["description"].GetValue<string>()))).ToArray())),
                ("compatibility", Obj(("platforms", new JsonArray(new JsonNode[] { "win32" })), ("runtimes", Obj(("node", ">=16.0.0"))))));
            var tmp = arq + ".tmp"; if (File.Exists(tmp)) File.Delete(tmp);
            using (var z = System.IO.Compression.ZipFile.Open(tmp, System.IO.Compression.ZipArchiveMode.Create))
            {
                void Por(string nome, string conteudo) { using var w = new StreamWriter(z.CreateEntry(nome).Open(), new UTF8Encoding(false)); w.Write(conteudo); }
                var op = new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
                Por("manifest.json", manifesto.ToJsonString(op));
                Por("server/ferramentas.json", info.ToJsonString(op));
                Por("server/index.js", File.ReadAllText(origem));
            }
            File.Move(tmp, arq, true);
            return arq;
        }

        // ------------------------------------------------------------------ na Press: a porta local
        static HttpListener ouvinte; static string senha;
        static Func<string, JsonNode, Task<JsonNode>> executar;
        public static bool Ligado => ouvinte != null;
        public static int Porta { get; private set; }

        public static void Ligar(Func<string, JsonNode, Task<JsonNode>> exec)
        {
            if (ouvinte != null) return;
            executar = exec;
            senha = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            for (int p = 47881; p < 47901 && ouvinte == null; p++)
            {
                var l = new HttpListener(); l.Prefixes.Add($"http://127.0.0.1:{p}/");
                try { l.Start(); ouvinte = l; Porta = p; } catch { try { l.Close(); } catch { } }
            }
            if (ouvinte == null) throw new ErroUsuario("nenhuma porta livre entre 47881 e 47900");
            Directory.CreateDirectory(PastaIA);
            var info = JsonSerializer.Serialize(new { porta = Porta, senha, pid = Environment.ProcessId });
            File.WriteAllText(ArqPorta, info, new UTF8Encoding(false));
            if (!DadosDeTeste) try { Directory.CreateDirectory(Path.GetDirectoryName(ArqPortaCasa)); File.WriteAllText(ArqPortaCasa, info, new UTF8Encoding(false)); } catch { }
            var l2 = ouvinte;
            Task.Run(async () =>
            {
                while (l2.IsListening)
                {
                    HttpListenerContext ctx;
                    try { ctx = await l2.GetContextAsync(); } catch { break; }
                    _ = Task.Run(() => Atender(ctx));
                }
            });
            Registro.Info($"🤖 conector de IA ligado (porta {Porta})");
        }
        public static void Desligar()
        {
            var l = ouvinte; ouvinte = null; if (l == null) return;
            try { l.Stop(); l.Close(); } catch { }
            try { File.Delete(ArqPorta); } catch { }
            if (!DadosDeTeste) try { File.Delete(ArqPortaCasa); } catch { }
            Registro.Info("🤖 conector de IA desligado");
        }

        static async Task Atender(HttpListenerContext ctx)
        {
            JsonNode resp; int cod = 200;
            try
            {
                if (ctx.Request.HttpMethod != "POST" || ctx.Request.Url.AbsolutePath != "/ferramenta" || ctx.Request.Headers["X-Senha"] != senha
                    || !(ctx.Request.RemoteEndPoint?.Address is IPAddress ip && IPAddress.IsLoopback(ip)))
                { cod = 403; resp = Obj(("erro", "não autorizado")); }
                else
                {
                    string corpo; using (var r = new StreamReader(ctx.Request.InputStream, Encoding.UTF8)) corpo = await r.ReadToEndAsync();
                    var j = JsonNode.Parse(corpo);
                    var nome = j?["nome"]?.GetValue<string>() ?? "";
                    if (!Ferramentas().Any(f => f["name"].GetValue<string>() == nome)) resp = Obj(("erro", "ferramenta desconhecida: " + nome));
                    else
                    {
                        Registro.Info("🤖 IA: " + nome);
                        resp = await executar(nome, j["args"]?.DeepClone() ?? new JsonObject());
                    }
                }
            }
            catch (Exception e) { resp = Obj(("erro", e is ErroUsuario ? e.Message : "algo deu errado: " + e.Message)); }
            try
            {
                var b = Encoding.UTF8.GetBytes(resp.ToJsonString());
                ctx.Response.StatusCode = cod; ctx.Response.ContentType = "application/json; charset=utf-8";
                ctx.Response.ContentLength64 = b.Length; await ctx.Response.OutputStream.WriteAsync(b); ctx.Response.Close();
            }
            catch { }
        }

        // ------------------------------------------------------------------ "ClaraPress.exe --mcp": o repassador que o app da IA abre
        public static int Repassar()
        {
            var entrada = new StreamReader(Console.OpenStandardInput(), new UTF8Encoding(false));
            var saida = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true, NewLine = "\n" };
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            void Mandar(JsonNode id, JsonNode result = null, string erro = null, int codErro = -32603)
            {
                var o = Obj(("jsonrpc", "2.0"), ("id", id?.DeepClone()));
                if (erro != null) o["error"] = Obj(("code", codErro), ("message", erro)); else o["result"] = result ?? new JsonObject();
                lock (saida) saida.WriteLine(o.ToJsonString());
            }
            string linha;
            while ((linha = entrada.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(linha)) continue;
                JsonNode m; try { m = JsonNode.Parse(linha); } catch { Mandar(null, null, "JSON inválido", -32700); continue; }
                var metodo = m?["method"]?.GetValue<string>(); var id = m?["id"];
                if (id == null) continue;
                try
                {
                    switch (metodo)
                    {
                        case "initialize":
                            Mandar(id, Obj(("protocolVersion", m["params"]?["protocolVersion"]?.GetValue<string>() ?? Protocolo), ("capabilities", Obj(("tools", new JsonObject()))),
                                ("serverInfo", Obj(("name", "clara-press"), ("title", "Clara Press"), ("version", Program.Versao))), ("instructions", Instrucoes)));
                            break;
                        case "ping": Mandar(id, new JsonObject()); break;
                        case "tools/list": Mandar(id, Obj(("tools", Ferramentas()))); break;
                        case "tools/call":
                            Mandar(id, Chamar(http, m["params"]?["name"]?.GetValue<string>() ?? "", m["params"]?["arguments"]?.DeepClone() ?? new JsonObject()));
                            break;
                        default: Mandar(id, null, "método não suportado: " + metodo, -32601); break;
                    }
                }
                catch (Exception e) { Mandar(id, null, e.Message); }
            }
            return 0;
        }

        static JsonNode Texto(string t, bool erro = false) => Obj(("content", new JsonArray(new JsonNode[] { Obj(("type", "text"), ("text", t)) })), ("isError", erro));
        static JsonNode Chamar(HttpClient http, string nome, JsonNode args)
        {
            JsonNode porta = null;
            if (!DadosDeTeste) try { if (File.Exists(ArqPortaCasa)) porta = JsonNode.Parse(File.ReadAllText(ArqPortaCasa)); } catch { }
            if (porta == null) try { if (File.Exists(ArqPorta)) porta = JsonNode.Parse(File.ReadAllText(ArqPorta)); } catch { }
            if (porta == null) return Texto("A Clara Press não está aberta, ou o 🤖 IA está desligado (botão no alto da janela da Press). Peça à pessoa para abrir a Press, entrar e ligar o 🤖 IA.", true);
            JsonNode r;
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{porta["porta"]}/ferramenta")
                { Content = new StringContent(Obj(("nome", nome), ("args", args)).ToJsonString(), Encoding.UTF8, "application/json") };
                req.Headers.Add("X-Senha", porta["senha"]?.GetValue<string>());
                var resp = http.Send(req);
                using var rd = new StreamReader(resp.Content.ReadAsStream(), Encoding.UTF8);
                r = JsonNode.Parse(rd.ReadToEnd());
            }
            catch (Exception e) { return Texto("Não consegui falar com a Clara Press (" + e.Message + "). Ela está aberta com o 🤖 IA ligado?", true); }
            if (r?["erro"] is JsonNode er) return Texto(er.GetValue<string>(), true);
            var txt = r?["resultado"];
            return Texto(txt == null ? "feito" : txt is JsonValue v && v.TryGetValue<string>(out var s) ? s : txt.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
    }
}
