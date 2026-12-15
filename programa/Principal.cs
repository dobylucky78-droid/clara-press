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
            Load += async (s, e) => await Iniciar();
            FormClosing += (s, e) =>
            {
                if (ocupado && MessageBox.Show(this, "Ainda está enviando para o site. Fechar assim mesmo?", "Clara Press", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    e.Cancel = true;
            };
        }

        async Task Iniciar()
        {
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
                    Sites.Escolher(S(m, "id")); MapearPastas(); return null;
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
                        await Entradas.IniciarSite(nome);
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
                    return null;
                case "sair": Equipe.Logado = null; return null;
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
                case "secoes": PrecisaLogin(); return Secoes.Do(await Entradas.LerSite()).Select(s => new { s.id, s.nome, s.desc }).ToList();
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
