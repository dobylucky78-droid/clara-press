// Janela principal: a tela é HTML (pasta web\) num WebView2, como nos outros programas MiguelAngelus.
// A tela pede {tipo, pid, ...}; o programa responde {tipo:"resp", pid, ok, dados, erro} (pid = número do pedido). Andamento de publicação: {tipo:"andamento", texto}.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace MiguelAngelusPress
{
    sealed class Principal : Form
    {
        readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(22, 18, 14) };
        bool ocupado;
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

        string conviteInicial;
        public Principal(string convite = null)
        {
            conviteInicial = convite;
            Text = "Clara Press " + Program.Versao;
            BackColor = Color.FromArgb(22, 18, 14);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ClientSize = new Size(1360, 880); MinimumSize = new Size(1000, 680);
            WindowState = FormWindowState.Maximized;
            Controls.Add(web);
            Load += async (s, e) => { await Iniciar(); if (ConectorIA.Permitido) try { LigarIA(); } catch (Exception ex) { Registro.Erro("🤖 ligar a IA", ex); } };
            FormClosed += (s, e) => ConectorIA.Desligar();
            // (23/12/2026) varredura com o programa aberto: confere de minuto em minuto se já é hora (1 min depois de entrar, depois a cada hora)
            relogio.Tick += async (s, e) =>
            {
                if (Equipe.Logado == null || ocupado || tique || varrendo) return;   // (31/12) um minuto lento não empilha outro
                tique = true;
                try {
                if (DateTime.Now >= proximaVarredura) { proximaVarredura = DateTime.Now.AddMinutes(IntervaloVarredura); proximaAoVivo = DateTime.Now.AddMinutes(2); await Varrer(false); }
                // (31/12/2026) 📨 atualização empurrada: no minuto em que o Mídias, a Secretaria, o Cast ou o Studio mudam algo do site na nuvem
                else if (VigiaLigado && await VigiaNuvem.Mudou() is string de && Equipe.Logado != null && !ocupado)
                {
                    recebidoDe = $"recebido do {de} às {DateTime.Now:HH}h{DateTime.Now:mm}";
                    proximaAoVivo = DateTime.Now.AddMinutes(2);
                    try { await Varrer(false); } finally { recebidoDe = null; }
                }
                // (23/12/2026) o Ao vivo (Cast) é conferido a cada 2 minutos: missa no ar não pode esperar uma hora
                else if (DateTime.Now >= proximaAoVivo) { proximaAoVivo = DateTime.Now.AddMinutes(2); await Varrer(false, soAoVivo: true); }
                } finally { tique = false; }
            };
            relogio.Start();
            FormClosing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(this, "Ainda está enviando para o site. Fechar assim mesmo?", "Clara Press", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        readonly System.Windows.Forms.Timer relogio = new System.Windows.Forms.Timer { Interval = 60_000 };
        DateTime proximaVarredura = DateTime.MaxValue;   // marcada ao entrar
        DateTime proximaAoVivo = DateTime.MaxValue;
        static readonly int IntervaloVarredura = int.TryParse(Environment.GetEnvironmentVariable("PRESS_VARREDURA_MIN"), out var v) && v > 0 && Repos.ModoLocal ? v : 60;
        DateTime? publicouSozinho;
        bool tique;
        string recebidoDe;   // (31/12/2026) 📨 de onde veio o aviso da nuvem (vai para o registro de atualizações)
        static bool VigiaLigado => Environment.GetEnvironmentVariable("PRESS_SEM_VIGIA") != "1";

        // lê o que os outros programas mandaram (as redes, do Clara Mídias; a agenda, da Secretaria) e, se mudou e o site usa,
        // atualiza o site sozinho — só se estiver ligado no wizard e quem estiver logado puder publicar
        bool varrendo;
        async Task<object> Varrer(bool manual, bool soAoVivo = false)
        {
            if (soAoVivo) return await VarrerUmaVez(manual, true);
            varrendo = true;
            try { return await VarrerUmaVez(manual, false); } finally { varrendo = false; }
        }
        async Task<object> VarrerUmaVez(bool manual, bool soAoVivo)
        {
            // só lê o que este site usa (evita trazer as redes ou a agenda de uma paróquia para o site de outra no mesmo
            // computador); o "Ler agora" do wizard lê sempre
            SiteCfg s; try { s = await Entradas.LerSite(); } catch (Exception e) { Registro.Erro("varredura: ler o site", e); return InfoVarredura(); }
            // (23/12, noite) no portal a página inicial usa tudo o que tiver conteúdo
            bool Usa(string id) => s.ModeloParoquia && (s.Portal || (s.Areas?.Contains(id) ?? false) || (s.Inicio?.Contains(id) ?? false));
            var oQue = new List<string>();
            // (30/12/2026, fase 3) 🧭 os tipos novos nunca leem a nuvem da paróquia: só a vitrine da conta do Clara Mídias (se tiver)
            if (!TiposSite.Paroquia(s))
            {
                if (soAoVivo || s.VitrineMidias == "") return InfoVarredura();
                if (await Redes.Varrer(manual ? Andamento : null, manual, s.VitrineMidias)) oQue.Add("Nas redes");
            }
            else
            {
            if (soAoVivo && !Usa("aovivo")) return InfoVarredura();
            if (!soAoVivo && (Usa("redes") || manual) && await Redes.Varrer(manual ? Andamento : null, manual) && Usa("redes")) oQue.Add("Nas redes");
            // (23/12/2026) o 📅 Calendário e o bloco "Próximos dias" juntam a agenda e os encontros das pastorais
            bool cal = Usa("calendario") || Usa("semana") || Usa("comunidades");
            if (!soAoVivo && (Usa("agenda") || cal || manual) && await AgendaSite.Varrer(manual ? Andamento : null, manual) && (Usa("agenda") || cal)) oQue.Add("Agenda");
            if (!soAoVivo && (Usa("pastorais") || cal || manual) && await PastoraisSite.Varrer(manual ? Andamento : null, manual) && (Usa("pastorais") || cal)) oQue.Add("Pastorais");
            if (!soAoVivo && (Usa("infantil") || manual) && await TirinhasSite.Varrer(manual ? Andamento : null, manual) && Usa("infantil")) oQue.Add("Tirinhas");
            if (!soAoVivo && (Usa("infantil") || manual) && await InfantilSite.Varrer(manual ? Andamento : null, manual) && Usa("infantil")) oQue.Add("Infantil");
            if (!soAoVivo && (s.Portal || manual) && await CampanhasSite.Varrer(manual ? Andamento : null, manual) && s.Portal) oQue.Add("Campanhas");
            if (!soAoVivo && (s.Portal || manual) && s.FontesNoticias.Count > 0 && await Noticias.Varrer(s.FontesNoticias, manual ? Andamento : null) && s.Portal) oQue.Add("Notícias da Igreja");
            if ((Usa("aovivo") || manual) && await AoVivo.Varrer(manual ? Andamento : null, manual) && Usa("aovivo")) oQue.Add("Ao vivo");
            // (24/12/2026) 📰 com a virada do dia, uma matéria entrou ou saiu das Manchetes
            if (!soAoVivo && s.Portal)
                try { var ch = Gerador.ChaveManchetes(s); var antes = File.Exists(Gerador.ArqManchetes) ? File.ReadAllText(Gerador.ArqManchetes) : null; if (antes != null && antes != ch) oQue.Add("Manchetes"); } catch { }
            }
            if (oQue.Count > 0)
                try
                {
                    if (s.PublicarSozinho && Equipe.Logado?.PodePublicar == true && !ocupado)
                    {
                        ocupado = true;
                        try { await Gerador.PublicarSite(manual ? Andamento : null, string.Join(" e ", oQue) + (recebidoDe != null ? $" ({recebidoDe})" : "") + ": atualizado sozinho", true); publicouSozinho = DateTime.Now; }
                        finally { ocupado = false; }
                    }
                }
                catch (Exception e) { Registro.Erro("varredura: publicar", e); }
            var info = InfoVarredura();
            Enviar(new { tipo = "varredura", info });
            return info;
        }
        object InfoVarredura() => new { redes = Redes.Info(), agenda = AgendaSite.Info(), aovivo = AoVivo.Info(), infantil = InfantilSite.Info(), tirinhas = TirinhasSite.Info(), pastorais = PastoraisSite.Info(), campanhas = CampanhasSite.Info(), noticias = Noticias.Info(), publicou = publicouSozinho, vigia = new { aviso = VigiaNuvem.UltimoAviso, consulta = VigiaNuvem.UltimaConsulta, erro = VigiaNuvem.UltimoErro }, proxima = proximaVarredura == DateTime.MaxValue ? (DateTime?)null : proximaVarredura };

        async Task Iniciar()
        {
            // (23/12) instalação pela metade (a atualização sem pedir parou depois de apagar a tela antiga): avisa o que fazer,
            // em vez do erro do WebView2
            var falta = new[] { Path.Combine("web", "index.html"), Path.Combine("modelo-site", "estilo.css") }
                .Where(a => !File.Exists(Path.Combine(Program.Pasta, a))).Select(a => a.Split(Path.DirectorySeparatorChar)[0]).ToList();
            if (falta.Count > 0)
            {
                Registro.Erro("instalação incompleta", new FileNotFoundException("falta: " + string.Join(", ", falta)));
                MessageBox.Show(this, "A instalação do Clara Press ficou incompleta (falta a pasta \"" + string.Join("\" e \"", falta) + "\" em " + Program.Pasta + ").\n\n" +
                    "Os textos e as fotos do site estão a salvo. Feche esta janela e rode de novo o instalador do Clara Press (o \"Instalar Clara Press\" baixado do GitHub), " +
                    "aceitando a permissão do Windows se ela aparecer." +
                    (File.Exists(Atualizacao.ArqLog) ? "\n\nO registro da última atualização ficou em:\n" + Atualizacao.ArqLog : ""),
                    "Clara Press", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Program.PastaDados, "WebView2"));
                await web.EnsureCoreWebView2Async(env);
                var cw = web.CoreWebView2;
                cw.Settings.AreDefaultContextMenusEnabled = true;     // copiar/colar no texto
                cw.Settings.IsZoomControlEnabled = true;
                cw.Settings.AreDevToolsEnabled = Environment.GetEnvironmentVariable("PRESS_DEVTOOLS") == "1";
                cw.SetVirtualHostNameToFolderMapping("press.local", Path.Combine(Program.Pasta, "web"), CoreWebView2HostResourceAccessKind.Allow);
                cw.SetVirtualHostNameToFolderMapping("modelo.local", Path.Combine(Program.Pasta, "modelo-site"), CoreWebView2HostResourceAccessKind.Allow);
                MapearPastas();
                // links de fora (YouTube, site publicado) abrem no navegador do computador
                cw.NewWindowRequested += (s, e) => { e.Handled = true; Abrir(e.Uri); };
                cw.WebMessageReceived += async (s, e) => await Mensagem(e.WebMessageAsJson);
                // a tela de abertura (marrom, como a do Clara Studio) está no próprio index.html e sai quando a sincronização termina
                cw.Navigate("https://press.local/index.html");
            }
            catch (Exception e)
            {
                Registro.Erro("iniciar a tela", e);
                MessageBox.Show(this, "Não foi possível abrir a tela do Clara Press.\n\nVerifique se o \"Microsoft Edge WebView2\" está instalado.\n\n" + e.Message, "Clara Press", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        // fotos e prévia são do site escolhido: refaz o mapeamento ao trocar de site
        void MapearPastas()
        {
            var cw = web.CoreWebView2; if (cw == null) return;
            Directory.CreateDirectory(Entradas.PastaFotos); Directory.CreateDirectory(Gerador.PastaPrevia);
            try { cw.ClearVirtualHostNameToFolderMapping("fotos.local"); cw.ClearVirtualHostNameToFolderMapping("previa.local"); } catch { }
            cw.SetVirtualHostNameToFolderMapping("fotos.local", Entradas.PastaFotos, CoreWebView2HostResourceAccessKind.Allow);
            cw.SetVirtualHostNameToFolderMapping("previa.local", Gerador.PastaPrevia, CoreWebView2HostResourceAccessKind.Allow);
        }

        static void Abrir(string url)
        {
            if (url.StartsWith("https://") || url.StartsWith("http://") || url.StartsWith("mailto:")) try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
        void Enviar(object o) { if (web.CoreWebView2 != null && !IsDisposed) web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(o, js)); }
        // ---------------------------------------------------------------- (1.1.11) 🤖 IA: ler registros e escrever rascunhos (publicar fica com a pessoa)
        Task<JsonNode> NaTela(Func<Task<JsonNode>> f)
        {
            var tcs = new TaskCompletionSource<JsonNode>(TaskCreationOptions.RunContinuationsAsynchronously);
            BeginInvoke(new Action(async () => { try { tcs.SetResult(await f()); } catch (Exception e) { tcs.SetException(e); } }));
            return tcs.Task;
        }
        static JsonNode Nó(object o) => JsonSerializer.SerializeToNode(o, js);
        static string A(JsonNode a, string k) => a?[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
        static bool? AB(JsonNode a, string k) => a?[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

        void LigarIA() => ConectorIA.Ligar((nome, args) => NaTela(() => ExecutarIA(nome, args)));

        async Task<JsonNode> ExecutarIA(string nome, JsonNode a)
        {
            JsonNode Res(object o) => new JsonObject { ["resultado"] = o is JsonNode n ? n : o is string s ? JsonValue.Create(s) : Nó(o) };
            if (!Config.Configurado) throw new ErroUsuario("a Clara Press ainda não está ligada a um site neste computador");
            if (Equipe.Logado == null) throw new ErroUsuario("ninguém entrou na Clara Press: peça à pessoa para entrar com o usuário dela (o rascunho sai no nome de quem está logado)");
            switch (nome)
            {
                case "ver_site":
                    {
                        var s = await Entradas.LerSite(); var (pub, ras) = await Entradas.Todas();
                        var url = !string.IsNullOrWhiteSpace(s.Dominio) ? "https://" + s.Dominio : Repos.ModoLocal ? "(pastas de teste)"
                                : Config.Atual.RepoSite.EndsWith(".github.io") ? "https://" + Config.Atual.RepoSite : $"https://{Config.Atual.Dono.ToLowerInvariant()}.github.io/{Config.Atual.RepoSite}/";
                        return Res(new
                        {
                            paroquia = s.Paroquia, titulo = s.Titulo, subtitulo = s.Subtitulo, endereco = url,
                            logado = new { Equipe.Logado.Nome, Equipe.Logado.Papel, podePublicar = Equipe.Logado.PodePublicar },
                            secoes = Secoes.Editaveis(s).Select(x => new { x.Id, x.Nome, x.Desc, x.Oculta }).ToList(),
                            registros = new { noSite = pub.Count, rascunhos = ras.Count(r => r.Estado == "rascunho"), paraRevisar = ras.Count(r => r.Estado == "revisao") },
                            lembrete = "você só escreve rascunhos; publicar é com um revisor, na Press",
                        });
                    }
                case "listar_registros":
                    {
                        var l = Nó(await Tratar("lista", new JsonObject())).AsArray();
                        var q = (A(a, "busca") ?? "").Trim().ToLowerInvariant(); var est = (A(a, "estado") ?? "").Trim();
                        var f = new JsonArray();
                        foreach (var r in l)
                        {
                            var txt = ((string)r["titulo"] + " " + (string)r["data"] + " " + (string)r["autor"]).ToLowerInvariant();
                            if (q != "" && !txt.Contains(q)) continue;
                            if (est != "" && (string)r["estado"] != est) continue;
                            r.AsObject().Remove("capa"); f.Add(r.DeepClone());
                        }
                        return Res(f);
                    }
                case "ler_registro":
                    return Res(Nó(await Tratar("abrir", new JsonObject { ["id"] = A(a, "id") ?? "" })));
                case "escrever_rascunho":
                    {
                        var id = (A(a, "id") ?? "").Trim();
                        var e = id == "" ? new Entrada { Secao = Secoes.PadraoId } : await Entradas.Abrir(id) ?? throw new ErroUsuario("não achei o registro " + id);
                        if (A(a, "titulo") is string t) e.Titulo = t;
                        if (A(a, "data") is string d) e.Data = d;
                        if (AB(a, "data_aproximada") is bool da) e.DataAproximada = da;
                        if (A(a, "secao") is string sc) e.Secao = sc;
                        if (A(a, "texto") is string tx) e.Texto = tx.Replace("\r\n", "\n");
                        if (A(a, "fontes") is string fo) e.Fontes = fo;
                        if (AB(a, "a_confirmar") is bool ac) e.AConfirmar = ac;
                        var revisao = AB(a, "para_revisao") ?? e.Estado == "revisao";
                        var antes = e.Estado;
                        e = await Entradas.Salvar(e, revisao);
                        Enviar(new { tipo = "iaMudou", id = e.Id, novo = id == "" });
                        return Res(new { e.Id, e.Estado, mensagem = (id == "" ? "registro novo guardado" : antes == "publicada" ? "alteração guardada (o site só muda quando um revisor aprovar)" : "rascunho guardado") + (revisao ? ", na fila Para revisar" : " como rascunho") });
                    }
                case "adicionar_fotos":
                    {
                        var id = (A(a, "id") ?? "").Trim();
                        var e = await Entradas.Abrir(id) ?? throw new ErroUsuario("não achei o registro " + id);
                        var cams = a?["caminhos"]?.AsArray().Select(x => (string)x).Where(x => !string.IsNullOrWhiteSpace(x)).ToList() ?? new List<string>();
                        var legs = a?["legendas"]?.AsArray().Select(x => (string)x ?? "").ToList() ?? new List<string>();
                        var credito = A(a, "credito") ?? "";
                        if (cams.Count == 0) throw new ErroUsuario("mande pelo menos um caminho de arquivo");
                        var ok = new List<string>(); var erros = new List<string>();
                        for (int i = 0; i < cams.Count; i++)
                        {
                            var c = cams[i];
                            if (!File.Exists(c)) { erros.Add(c + ": não achei o arquivo"); continue; }
                            try { var (tp, n) = Fotos.Preparar(c, e.Id); e.Fotos.Add(new Foto { Tipo = tp, Arquivo = n, Legenda = i < legs.Count ? legs[i] : "", Credito = credito }); ok.Add(Path.GetFileName(c)); }
                            catch (ErroUsuario eu) { erros.Add(Path.GetFileName(c) + ": " + eu.Message); }
                        }
                        if (ok.Count > 0) { e = await Entradas.Salvar(e, e.Estado == "revisao"); Enviar(new { tipo = "iaMudou", id = e.Id, novo = false }); }
                        return Res(new { entraram = ok, erros, e.Estado });
                    }
                case "mostrar_registro":
                    Enviar(new { tipo = "iaMostrar", id = A(a, "id") ?? "" });
                    return Res("aberto na tela da Clara Press (se a pessoa não tinha mudanças sem salvar)");
            }
            throw new ErroUsuario("ferramenta desconhecida: " + nome);
        }

        void Andamento(string t) { if (InvokeRequired) BeginInvoke(new Action(() => Enviar(new { tipo = "andamento", texto = t }))); else Enviar(new { tipo = "andamento", texto = t }); }

        async Task Mensagem(string json)
        {
            JsonNode m; try { m = JsonNode.Parse(json); } catch { return; }
            int pid = 0; try { pid = m["pid"]?.GetValue<int>() ?? 0; } catch { }
            var tipo = m["tipo"]?.GetValue<string>() ?? "";
            try
            {
                var r = await Tratar(tipo, m);
                Enviar(new { tipo = "resp", pid, ok = true, dados = r });
            }
            catch (Exception e)
            {
                var msg = e is ErroUsuario ? e.Message
                        : e is ErroGoogle eg ? eg.Message
                        : e is ErroGitHub g ? (g.Codigo == System.Net.HttpStatusCode.Unauthorized ? "o GitHub não aceitou a chave deste computador (vencida ou apagada) — peça um convite novo ao administrador" : "o GitHub recusou: " + g.Message)
                        : e is System.Net.Http.HttpRequestException ? "sem conexão com a internet (ou o GitHub está fora do ar) — tente de novo"
                        : "algo deu errado: " + e.Message;
                if (!(e is ErroUsuario)) Registro.Erro(tipo, e);
                Enviar(new { tipo = "resp", pid, ok = false, erro = msg });
            }
        }

        static string S(JsonNode m, string k) => m[k]?.GetValue<string>() ?? "";
        static bool B(JsonNode m, string k) => m[k]?.GetValue<bool>() ?? false;
        static T De<T>(JsonNode m, string k) => JsonSerializer.Deserialize<T>(m[k].ToJsonString(), js);
        static void PrecisaLogin() { if (Equipe.Logado == null) throw new ErroUsuario("entre com o seu usuário primeiro"); }

        async Task<object> Tratar(string tipo, JsonNode m)
        {
            switch (tipo)
            {
                // ---------------------------------------------------------------- configuração deste computador
                case "estado":
                    {
                        if (Config.Configurado) await Equipe.EntrarTeste();
                        bool vazia = false;
                        if (Config.Configurado && Equipe.Logado == null) vazia = await Equipe.Vazia();
                        return new
                        {
                            versao = Program.Versao,
                            configurado = Config.Configurado,
                            modoLocal = Repos.ModoLocal,
                            equipeVazia = vazia,
                            ultimoUsuario = Config.Atual.UltimoUsuario,
                            logado = Equipe.Logado == null ? null : new { Equipe.Logado.Usuario, Equipe.Logado.Nome, Equipe.Logado.Papel, Equipe.Logado.TrocarSenha },
                            repos = Repos.ModoLocal ? "pastas de teste" : (Config.Atual.NoDrive ? $"redação no Google Drive ({Config.Atual.DriveConta})" : $"{Config.Atual.Dono}/{Config.Atual.RepoRedacao}") + $" · site {Config.Atual.Dono}/{Config.Atual.RepoSite}",
                            sites = Repos.ModoLocal ? new List<object> { new { id = "teste", nome = "Pastas de teste" } } : Sites.Todos.Select(i => (object)new { i.Id, i.Nome }).ToList(),
                            siteAtual = Repos.ModoLocal ? "teste" : Sites.Atual,
                            podeDesistir = !Repos.ModoLocal && Sites.PodeDesistir,
                            conviteInicial = Config.Configurado ? null : conviteInicial,
                        };
                    }
                case "trocarSite":
                    if (Repos.ModoLocal) throw new ErroUsuario("no modo de teste há um site só");
                    if (ocupado) throw new ErroUsuario("espere terminar o envio para o site");
                    Sites.Escolher(S(m, "id")); MapearPastas(); Redes.Esquecer(); AgendaSite.Esquecer(); AoVivo.Esquecer(); InfantilSite.Esquecer(); TirinhasSite.Esquecer(); PastoraisSite.Esquecer(); CampanhasSite.Esquecer(); Noticias.Esquecer(); VigiaNuvem.Esquecer(); Atualizacoes.Esquecer(); return null;
                case "novoSite":
                    if (Repos.ModoLocal) throw new ErroUsuario("no modo de teste há um site só");
                    if (ocupado) throw new ErroUsuario("espere terminar o envio para o site");
                    Sites.ComecarNovo(); MapearPastas(); return null;
                case "desistirNovo": Sites.Desistir(); MapearPastas(); return null;
                case "configurarAdmin":
                    {
                        var dono = S(m, "dono").Trim(); var red = S(m, "redacao").Trim(); var site = S(m, "site").Trim(); var token = S(m, "token").Trim(); var nome = S(m, "nome").Trim();
                        if (dono == "" || red == "" || site == "" || token == "" || nome == "") throw new ErroUsuario("preencha todos os campos");
                        if (red.Equals(site, StringComparison.OrdinalIgnoreCase)) throw new ErroUsuario("a redação e o site precisam ser dois repositórios diferentes");
                        var gr = new GitHubRepo(dono, red, token); var gs = new GitHubRepo(dono, site, token);
                        if (await gr.Testar() is string e1 && e1 != "") throw new ErroUsuario("Redação: " + e1);
                        if (await gs.Testar() is string e2 && e2 != "") throw new ErroUsuario("Site: " + e2);
                        if (!await gr.Privado()) throw new ErroUsuario($"o repositório {dono}/{red} está público — a redação (rascunhos e equipe) precisa ser PRIVADA");
                        if (!Repos.ModoLocal) Sites.Adicionar(dono, site, nome);
                        Config.Atual.Dono = dono; Config.Atual.RepoRedacao = red; Config.Atual.RepoSite = site; Config.Salvar();
                        Segredo.GuardarToken(token); Repos.Esquecer(); MapearPastas();
                        await Entradas.IniciarSite(nome, S(m, "tipo"));
                        return null;
                    }
                case "abrirConvite":
                    {
                        var c = Segredo.AbrirConvite(S(m, "convite"), S(m, "codigo")) ?? throw new ErroUsuario("o convite e o código não combinam (confira se copiou o convite inteiro)");
                        var t = await new GitHubRepo(c.dono, c.site, c.token).Testar();
                        if (t != "") throw new ErroUsuario("o convite abriu, mas: " + t);
                        if (!Repos.ModoLocal) Sites.Adicionar(c.dono, c.site, c.nome);
                        Config.Atual.Dono = c.dono; Config.Atual.RepoRedacao = c.redacao; Config.Atual.RepoSite = c.site;
                        if (c.nuvem == "drive")
                        {
                            GoogleConta.Atual.DefinirTudo(c.gCliente, c.gSegredo, c.gRefresh);
                            Config.Atual.Nuvem = "drive"; Config.Atual.DrivePasta = c.drivePasta;
                            try { Config.Atual.DriveConta = await GoogleConta.Atual.Email(); } catch (Exception ex) { if (!Repos.ModoLocal) Sites.RemoverAtual(); throw new ErroUsuario("o convite abriu, mas o Google Drive não aceitou: " + ex.Message); }
                        }
                        Config.Salvar();
                        Segredo.GuardarToken(c.token); Repos.Esquecer(); MapearPastas();
                        return null;
                    }
                case "desconfigurar":
                    if (MessageBox.Show(this, $"Tirar o site \"{Sites.NomeAtual}\" deste computador?\n\nA chave do GitHub e as cópias locais vão para a Lixeira. Nada muda no site nem na redação: dá para ligar de novo com um convite.", "Clara Press", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return false;
                    if (Repos.ModoLocal) { Segredo.ApagarToken(); Config.Atual = new Config(); Config.Salvar(); Repos.Esquecer(); Equipe.Logado = null; }
                    else { Sites.RemoverAtual(); MapearPastas(); }
                    return true;

                // ---------------------------------------------------------------- login
                case "criarAdmin":
                    if (await Equipe.CriarPrimeiroAdmin(S(m, "usuario"), S(m, "nome"), S(m, "senha")) is string ea) throw new ErroUsuario(ea);
                    Config.Atual.UltimoUsuario = Equipe.Logado.Usuario; Config.Salvar();
                    return null;
                case "entrar":
                    if (await Equipe.Entrar(S(m, "usuario"), S(m, "senha")) is string ee) throw new ErroUsuario(ee);
                    Config.Atual.UltimoUsuario = Equipe.Logado.Usuario; Config.Salvar();
                    proximaVarredura = DateTime.Now.AddMinutes(1);
                    return null;
                case "sair": Equipe.Logado = null; proximaVarredura = DateTime.MaxValue; return null;
                case "varredura": return InfoVarredura();
                case "atualizacoes": PrecisaLogin(); return await Atualizacoes.Ler(m?["forcar"] is JsonValue fz && fz.TryGetValue<bool>(out var fzb) && fzb);   // (31/12/2026) 🕘 registro de atualizações
                case "varrerAgora":
                    PrecisaLogin();
                    if (ocupado) throw new ErroUsuario("espere terminar o envio para o site");
                    proximaVarredura = DateTime.Now.AddMinutes(IntervaloVarredura);
                    return await Varrer(true);
                case "trocarSenha":
                    if (await Equipe.TrocarMinhaSenha(S(m, "atual"), S(m, "nova")) is string et) throw new ErroUsuario(et);
                    return null;

                // ---------------------------------------------------------------- entradas
                case "lista":
                    {
                        PrecisaLogin();
                        var (pub, ras) = await Entradas.Todas();
                        var cfg = await Entradas.LerSite();
                        var ids = pub.Select(e => e.Id).Union(ras.Select(e => e.Id));
                        return ids.Select(i =>
                        {
                            var p = pub.FirstOrDefault(e => e.Id == i); var r = ras.FirstOrDefault(e => e.Id == i); var e = r ?? p;
                            return new
                            {
                                e.Id, e.Titulo, e.Data, dataTexto = Gerador.DataExtenso(e), e.Secao, secaoNome = Secoes.Nome(cfg, e.Secao),
                                estado = r == null ? "publicada" : r.Estado, publicada = p != null, temRascunho = r != null,
                                e.Autor, e.Atualizada, e.Observacao, e.AConfirmar,
                                capa = e.Fotos.FirstOrDefault(f => f.Tipo == "foto" || f.Tipo == "gif")?.Arquivo,
                            };
                        }).OrderBy(x => x.Data).ToList();
                    }
                // (23/12/2026) as seções deste site (com as escondidas, para o registro que já está numa delas)
                case "secoes": PrecisaLogin(); return Secoes.Editaveis(await Entradas.LerSite()).Select(s => new { id = s.Id, nome = s.Nome, desc = s.Desc, oculta = s.Oculta }).ToList();
                case "secoesEditar":
                    {
                        PrecisaLogin(); var s = await Entradas.LerSite(); var (pub, ras) = await Entradas.Todas();
                        var conta = pub.Concat(ras).GroupBy(e => e.Id).Select(g => g.First()).GroupBy(e => e.Secao ?? "").ToDictionary(g => g.Key, g => g.Count());
                        return new
                        {
                            personalizadas = s.Secoes?.Count > 0, padrao = Secoes.PadraoId,
                            lista = Secoes.Editaveis(s).Select(x => new { id = x.Id, nome = x.Nome, desc = x.Desc, oculta = x.Oculta, registros = conta.TryGetValue(x.Id, out var n) ? n : 0 }).ToList(),
                        };
                    }
                case "salvarSecoes":
                    {
                        PrecisaLogin();
                        if (Equipe.Logado?.Admin != true) throw new ErroUsuario("só o administrador muda as seções");
                        var s = await Entradas.LerSite(); var (pub, ras) = await Entradas.Todas();
                        var voltar = m["voltarPadrao"]?.GetValue<bool>() == true;
                        var nova = voltar ? Secoes.Padrao(s) : De<List<SecaoSite>>(m, "secoes");
                        var erro = Secoes.Arrumar(s, nova, pub.Concat(ras).Select(e => e.Secao ?? "").ToHashSet());
                        if (erro != null) throw new ErroUsuario(erro);
                        if (voltar) s.Secoes = new List<SecaoSite>();
                        await Entradas.SalvarSite(s); return null;
                    }
                case "abrir":
                    {
                        PrecisaLogin();
                        var e = await Entradas.Abrir(S(m, "id")) ?? throw new ErroUsuario("não achei este registro (alguém pode ter apagado)");
                        return e;
                    }
                case "addMidia":
                    {
                        PrecisaLogin();
                        using var d = new OpenFileDialog
                        {
                            Title = "Escolha fotos, GIFs ou vídeos curtos", Multiselect = true,
                            Filter = "Fotos e animações|*.jpg;*.jpeg;*.png;*.bmp;*.webp;*.tif;*.tiff;*.gif;*.mp4;*.webm|Todos os arquivos|*.*",
                        };
                        if (d.ShowDialog(this) != DialogResult.OK) return new List<object>();
                        var r = new List<object>(); var erros = new List<string>();
                        foreach (var f in d.FileNames)
                        {
                            try { var (t, n) = Fotos.Preparar(f, S(m, "id")); r.Add(new Foto { Tipo = t, Arquivo = n }); }
                            catch (ErroUsuario eu) { erros.Add(Path.GetFileName(f) + ": " + eu.Message); }
                            catch (Exception ex) { Registro.Erro("preparar mídia", ex); erros.Add(Path.GetFileName(f) + ": não consegui abrir este arquivo"); }
                        }
                        return new { midias = r, erros };
                    }
                case "youtube":
                    {
                        var url = S(m, "url").Trim();
                        if (Fotos.IdYoutube(url) == null) throw new ErroUsuario("este endereço não é de um vídeo do YouTube");
                        return new Foto { Tipo = "youtube", Url = url };
                    }
                case "salvar":
                    {
                        PrecisaLogin();
                        var e = De<Entrada>(m, "entrada");
                        e = await Entradas.Salvar(e, B(m, "revisao"));
                        return e;
                    }
                case "previa":
                    {
                        PrecisaLogin();
                        var e = m["entrada"] == null ? null : De<Entrada>(m, "entrada");
                        var pagina = await Gerador.Previa(e);
                        return "https://previa.local/" + pagina;
                    }
                case "publicar":
                    PrecisaLogin(); ocupado = true;
                    try { await Entradas.Publicar(S(m, "id"), Andamento); } finally { ocupado = false; }
                    return null;
                case "devolver": PrecisaLogin(); await Entradas.Devolver(S(m, "id"), S(m, "obs")); return null;
                case "despublicar":
                    PrecisaLogin(); ocupado = true;
                    try { await Entradas.Despublicar(S(m, "id"), Andamento); } finally { ocupado = false; }
                    return null;
                case "excluir": PrecisaLogin(); await Entradas.ExcluirRascunho(S(m, "id")); return null;
                case "publicarSite":
                    PrecisaLogin();
                    if (!Equipe.Logado.PodePublicar) throw new ErroUsuario("só revisores publicam");
                    // (23/12, noite) se a leitura automática estiver no meio (redes, agenda…), espera terminar: senão o site sai sem o que ela traz
                    for (var i = 0; varrendo && i < 600; i++) { if (i == 0) Andamento("esperando terminar a leitura da nuvem (redes, agenda…)"); await Task.Delay(1000); }
                    ocupado = true;
                    try { await Gerador.PublicarSite(Andamento, "Site atualizado"); } finally { ocupado = false; }
                    return null;
                case "verSite":
                    {
                        var s = await Entradas.LerSite();
                        var url = !string.IsNullOrWhiteSpace(s.Dominio) ? "https://" + s.Dominio
                                : Repos.ModoLocal ? null
                                : Config.Atual.RepoSite.EndsWith(".github.io") ? "https://" + Config.Atual.RepoSite
                                : $"https://{Config.Atual.Dono.ToLowerInvariant()}.github.io/{Config.Atual.RepoSite}/";
                        if (url != null) Abrir(url);
                        return url;
                    }

                // ---------------------------------------------------------------- administração
                case "equipe":
                    PrecisaLogin();
                    return (await Equipe.Ler()).Select(p => new { p.Usuario, p.Nome, p.Papel, p.Ativo, p.TrocarSenha }).ToList();
                case "salvarPessoa":
                    PrecisaLogin();
                    if (await Equipe.Salvar(S(m, "usuario"), S(m, "nome"), S(m, "papel"), S(m, "senha"), B(m, "ativo")) is string es) throw new ErroUsuario(es);
                    return null;
                case "site": PrecisaLogin(); return await Entradas.LerSite();
                case "temas": return Gerador.Temas.Select(x => new { x.id, x.nome }).ToList();
                // (23/12/2026) wizard "Montar o site": catálogo de áreas/blocos e prévia sem salvar
                case "catalogo":
                    {
                    // (30/12/2026) 🧭 o catálogo do Estúdio depende do tipo do site (Paróquia, Pessoal, Projeto)
                    SiteCfg sc; try { sc = await Entradas.LerSite(); } catch { sc = new SiteCfg(); }
                    return new
                    {
                        tipo = TiposSite.De(sc),
                        areas = Gerador.AreasCatalogo.Select(a => new { a.id, a.nome, a.desc, a.pronta, a.fonte }).ToList(),
                        blocos = Gerador.BlocosCatalogo.Select(b => new { b.id, b.nome, b.desc, b.pronto }).ToList(),
                        areasPadrao = Gerador.AreasPadrao, blocosPadrao = Gerador.BlocosPadrao,
                        noticias = Noticias.Fontes.Select(f => new { f.id, f.nome }).ToList(), noticiasPadrao = Noticias.Padrao,
                        // (24/12/2026) 🏠 Estúdio do site
                        blocosPortal = Gerador.BlocosDe(sc).Select(b => new { b.id, b.nome, b.zona, b.desc }).ToList(),
                        zonasPortal = Gerador.ZonasPortal.Select(z => new { z.id, z.nome }).ToList(),
                        moldesPortal = Gerador.MoldesPortal.Select(z => new { z.id, z.nome }).ToList(),
                        opcoesBloco = Gerador.OpcoesBloco.ToDictionary(kv => kv.Key, kv => new { titulo = kv.Value.titulo, qtd = kv.Value.qtd, max = kv.Value.max, conta = kv.Value.conta,
                            variantes = kv.Value.variantes.Select(v => new { id = v.Split('=')[0], nome = v.Split('=')[1] }).ToList() }),
                        nomesMenu = Gerador.AreasCatalogo.Select(a => a.id).Append("inicio").ToDictionary(id => id, Gerador.NomeMenuPadrao),
                        // (F3/F4) blocos novos, temas prontos, tempos litúrgicos (e o de hoje) para os layouts por época
                        blocosNovos = Gerador.NovosDe(sc).Select(b => new { b.id, b.nome, b.desc }).ToList(),
                        temas = Gerador.Temas.Select(x => new { x.id, x.nome }).ToList(),
                        tempos = TiposSite.Paroquia(sc) ? Gerador.TemposLiturgicos.Select(x => new { x.id, x.nome }).ToList() : Enumerable.Empty<(string id, string nome)>().Select(x => new { x.id, x.nome }).ToList(),
                        tempoHoje = Gerador.TempoLiturgico(DateTime.Today),
                    };
                    }
case "previaSite":
                    {
                        PrecisaLogin();
                        var s = De<SiteCfg>(m, "site");
                        Gerador.ArrumarEstudio(s);
                        return "https://previa.local/" + await Gerador.Previa(null, s, S(m, "pagina"), m["epoca"] is JsonNode ep ? ep.GetValue<string>() : null);
                    }
                // (24/12/2026, F4) o 🏠 Estúdio salva só o que é dele (o designer também pode); o histórico guarda o estado anterior
                case "salvarEstudio": PrecisaLogin(); return new { noLivro = await Entradas.SalvarEstudio(De<SiteCfg>(m, "site"), S(m, "resumo"), S(m, "perfil")) };
                // (24/12/2026) 🗂 perfis do site
                case "perfis": PrecisaLogin(); return await Entradas.Perfis(S(m, "acao"), S(m, "id"), S(m, "nome"), S(m, "modelo"), S(m, "de"));
                case "comunidadesLocais": PrecisaLogin(); return (await Comunidades.Ler()).Locais.Select(l => new { l.Id, l.Nome, l.Tipo }).ToList();
                case "sitePerfil": PrecisaLogin(); return PerfisSite.Com(await Entradas.LerSite(), S(m, "id"));
                case "historicoEstudio": PrecisaLogin(); return (await Entradas.HistoricoEstudio()).Select(h => new { h.Quando, h.Quem, h.Resumo, h.Antes }).ToList();
                case "escolherImagem":
                    {
                        PrecisaLogin();
                        using var d = new OpenFileDialog { Title = "Escolha a imagem do banner", Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
                        if (d.ShowDialog(this) != DialogResult.OK) return null;
                        return await Entradas.NovoLogo(d.FileName, 1600);
                    }
                case "escolherLogo":
                    {
                        PrecisaLogin();
                        using var d = new OpenFileDialog { Title = "Escolha o logo (PNG com fundo transparente fica melhor)", Filter = "Imagens|*.png;*.jpg;*.jpeg;*.bmp;*.gif" };
                        if (d.ShowDialog(this) != DialogResult.OK) return null;
                        return await Entradas.NovoLogo(d.FileName);
                    }
                case "urlLogo":
                    {
                        var n = S(m, "nome"); if (n == "") return null;
                        if (n.StartsWith("embutido:")) return "https://modelo.local/img/" + n.Substring(9);
                        await Entradas.LerLogo(n); return "https://fotos.local/_layout/" + n;
                    }
                case "salvarSite": PrecisaLogin(); await Entradas.SalvarSite(De<SiteCfg>(m, "site")); return null;
                // (23/12/2026) ⛪ páginas das pastorais
                case "pastorais": PrecisaLogin(); return await PastoraisSite.ParaEditor();
                case "salvarPastoral":
                    {
                        PrecisaLogin();
                        var p = De<PastoralSite>(m, "pastoral");
                        var erro = await PastoraisSite.Salvar(p);
                        if (erro != null) throw new InvalidOperationException(erro);
                        return p.Id;
                    }
                case "excluirPastoral": PrecisaLogin(); await PastoraisSite.Excluir(S(m, "id")); return null;
                case "usarProposta": { PrecisaLogin(); var erro = await PastoraisSite.UsarProposta(S(m, "id")); if (erro != null) throw new InvalidOperationException(erro); return null; }
                case "ignorarProposta": { PrecisaLogin(); var erro = await PastoraisSite.IgnorarProposta(S(m, "id")); if (erro != null) throw new InvalidOperationException(erro); return null; }
                case "propostasPendentes": PrecisaLogin(); return await PastoraisSite.Pendentes();
                case "convite":
                    {
                        PrecisaLogin();
                        if (!Equipe.Logado.Admin) throw new ErroUsuario("só o administrador cria convites");
                        if (Repos.ModoLocal) throw new ErroUsuario("no modo de teste não há convites");
                        var token = B(m, "mesmaChave") ? Segredo.LerToken() : S(m, "token").Trim();
                        if (token == "") throw new ErroUsuario("cole a chave do GitHub criada para o computador novo");
                        var t = await new GitHubRepo(Config.Atual.Dono, Config.Atual.RepoRedacao, token).Testar();
                        if (t != "") throw new ErroUsuario("esta chave não serve: " + t);
                        var codigo = Segredo.NovoCodigo();
                        var nomeSite = (await Entradas.LerSite()).Paroquia;
                        return new { convite = Segredo.CriarConvite(Config.Atual.Dono, Config.Atual.RepoRedacao, Config.Atual.RepoSite, token, codigo, nomeSite, Config.Atual.NoDrive ? GoogleConta.Atual : null, Config.Atual.DrivePasta), codigo, nome = nomeSite };
                    }
                case "salvarConvite":
                    {
                        var nome = Entradas.Slug(S(m, "nome")); if (nome == "") nome = "site";
                        using var d = new SaveFileDialog { Title = "Salvar o arquivo do site", FileName = nome + ".clarapress", Filter = "Arquivo do Clara Press|*.clarapress", DefaultExt = "clarapress" };
                        if (d.ShowDialog(this) != DialogResult.OK) return null;
                        File.WriteAllText(d.FileName, S(m, "convite") + Environment.NewLine);
                        return d.FileName;
                    }
                case "abrirArquivoConvite":
                    {
                        using var d = new OpenFileDialog { Title = "Abrir o arquivo do site", Filter = "Arquivo do Clara Press|*.clarapress;*.txt|Todos os arquivos|*.*" };
                        if (d.ShowDialog(this) != DialogResult.OK) return null;
                        var tx = File.ReadAllText(d.FileName).Trim();
                        if (!tx.StartsWith("PRESS1:")) throw new ErroUsuario("este arquivo não é um convite do Clara Press");
                        return tx;
                    }
                // ---------------------------------------------------------------- nuvem (redação no Google Drive da paróquia)
                case "nuvem":
                    PrecisaLogin();
                    return new { noDrive = Config.Atual.NoDrive, conta = Config.Atual.DriveConta, temCliente = GoogleConta.Atual.TemCliente, conectada = GoogleConta.Atual.Conectada,
                                 github = $"{Config.Atual.Dono}/{Config.Atual.RepoRedacao}", modoLocal = Repos.ModoLocal };
                case "nuvemCliente":
                    {
                        PrecisaLogin(); if (!Equipe.Logado.Admin) throw new ErroUsuario("só o administrador liga a nuvem");
                        using var d = new OpenFileDialog { Title = "Arquivo do ID do cliente (JSON baixado do Google Cloud)", Filter = "JSON|*.json" };
                        if (d.ShowDialog(this) != DialogResult.OK) return false;
                        GoogleConta.Atual.DefinirCliente(File.ReadAllText(d.FileName)); return true;
                    }
                case "nuvemConectar":
                    PrecisaLogin(); if (!Equipe.Logado.Admin) throw new ErroUsuario("só o administrador liga a nuvem");
                    if (Config.Atual.NoDrive)
                    {
                        // religar a mesma conta (a pasta da redação só abre com ela); se entrar com outra, volta a ligação antiga
                        var g = GoogleConta.Atual; var (cl, se, rf) = (g.Cliente, g.Segredo, g.Refresh);
                        await g.Conectar(); Activate();
                        var em = await g.Email();
                        if (!string.Equals(em, Config.Atual.DriveConta, StringComparison.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrEmpty(rf)) g.DefinirTudo(cl, se, rf);
                            throw new ErroUsuario($"a redação está no Drive de {Config.Atual.DriveConta} — entre com essa conta (você entrou com {em})");
                        }
                        return em;
                    }
                    await GoogleConta.Atual.Conectar(); Activate();
                    return await GoogleConta.Atual.Email();
                case "nuvemMudar":
                    PrecisaLogin();
                    if (MessageBox.Show(this, "Copiar a redação (rascunhos, registros, fotos originais e a equipe) para o Google Drive da paróquia e passar a usar o Drive?\n\nO repositório da redação no GitHub fica como está, guardado como cópia. Os computadores que já estão ligados precisarão de um arquivo do site (convite) novo.", "Clara Press", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return null;
                    ocupado = true;
                    try { return await Nuvem.MudarParaDrive(Andamento); } finally { ocupado = false; }

                // ---------------------------------------------------------------- atualização (versões novas no GitHub)
                // (1.1.11) 🤖 IA
                case "iaEstado": return new { ligado = ConectorIA.Ligado, porta = ConectorIA.Porta };
                case "iaLigar":
                    if (B(m, "ligado")) { LigarIA(); ConectorIA.Permitido = true; } else { ConectorIA.Desligar(); ConectorIA.Permitido = false; }
                    return new { ligado = ConectorIA.Ligado };
                case "iaExtensao":
                    {
                        var arq = ConectorIA.GerarExtensao(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Clara Press"));
                        try { Process.Start("explorer.exe", "/select,\"" + arq + "\""); } catch { }
                        return arq;
                    }
                case "atualizacao": return await Atualizacao.Verificar();
                case "atualizar":
                    {
                        var url = S(m, "url");
                        var arq = await Atualizacao.BaixarEConferir(url, (feito, total) => { if (total > 0) Andamento($"baixando a versão nova… {feito * 100 / total}%"); });
                        Atualizacao.Instalar(arq);
                        BeginInvoke(new Action(Close));
                        return true;
                    }

                case "copiar": Clipboard.SetText(S(m, "texto")); return null;
                case "link": Abrir(S(m, "url")); return null;
            }
            throw new ErroUsuario("pedido desconhecido: " + tipo);
        }
    }
}
