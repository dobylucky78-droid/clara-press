// Teste automático (só com PRESS_REPO_LOCAL, nunca no GitHub de verdade):
//   MiguelAngelusPress.exe --teste <foto.jpg> <animacao.mp4>
// Percorre: criar admin, criar editor, escrever, mandar para revisão, devolver, aprovar e publicar, despublicar, prévia.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    static class Teste
    {
        static int falhas;
        static void Ok(bool c, string o) { Console.WriteLine((c ? "OK   " : "FALHA ") + o); if (!c) falhas++; }

        public static async Task<int> Rodar(string foto, string video)
        {
            if (!Repos.ModoLocal) { Console.WriteLine("o teste só roda com PRESS_REPO_LOCAL"); return 2; }
            Ok(await Equipe.Vazia(), "equipe começa vazia");
            Ok(await Equipe.CriarPrimeiroAdmin("marcio", "Marcio", "curta") != null, "senha curta recusada");
            Ok(await Equipe.CriarPrimeiroAdmin("Marcio", "Marcio (PASCOM)", "senha-de-teste-1") == null, "admin criado");
            Ok(await Equipe.Salvar("ana", "Ana (voluntária)", "editor", "senha-inicial-1", true) == null, "editor criado");
            Ok(await Equipe.Salvar("marcio", "Marcio", "editor", "", true) != null, "admin não tira o próprio acesso");
            await SiteTeste();

            // editor escreve
            Ok(await Equipe.Entrar("ana", "errada") != null, "senha errada recusada");
            Ok(await Equipe.Entrar("ANA ", "senha-inicial-1") == null && Equipe.Logado.TrocarSenha, "editor entra (senha provisória)");
            Ok(await Equipe.TrocarMinhaSenha("", "senha-da-ana-1") == null, "editor troca a senha");
            var (t1, n1) = Fotos.Preparar(foto, "");
            var (t2, n2) = Fotos.Preparar(video, "");
            Ok(t1 == "foto" && t2 == "video", "mídias preparadas: " + t1 + ", " + t2);
            var e = new Entrada
            {
                Titulo = "Criação da Paróquia São José Operário", Data = "1957", Secao = "origens",
                Texto = "A paróquia foi criada em **1957**, no Jardim Guanabara, Ilha do Governador.\n\n## Os primeiros anos\n\nTexto de teste do Clara Press.\n\n> Trecho de documento de teste.",
                Fontes = "Teste automático.",
            };
            e.Fotos.Add(new Foto { Tipo = t1, Arquivo = n1, Legenda = "Imagem de teste", Credito = "Clara Studio" });
            e.Fotos.Add(new Foto { Tipo = t2, Arquivo = n2, Legenda = "Animação de teste" });
            e.Fotos.Add(new Foto { Tipo = "youtube", Url = "https://youtu.be/aaaaaaaaaaa", Legenda = "Vídeo do YouTube (teste)" });
            e = await Entradas.Salvar(e, false);
            Ok(e.Id == "1957-criacao-da-paroquia-sao-jose-operario", "id: " + e.Id);
            Ok(File.Exists(Path.Combine(Entradas.PastaFotos, e.Id, n1)), "fotos passaram para a pasta da entrada");
            var e2 = await Entradas.Salvar(new Entrada { Titulo = "Fundação dos Missionários da Sagrada Família", Data = "1895-09-28", Secao = "msf", Texto = "O Pe. João Batista Berthier fundou a congregação em Grave, na Holanda." }, true);
            var e3 = await Entradas.Salvar(new Entrada { Titulo = "Construção da igreja matriz", Data = "1960", DataAproximada = true, AConfirmar = true, Secao = "matriz", Texto = "Relato de paroquiano: a matriz teria sido construída no tempo do Pe. Ladislau." }, true);
            try { await Entradas.Publicar(e2.Id, null); Ok(false, "editor não pode publicar"); } catch (ErroUsuario) { Ok(true, "editor não pode publicar"); }
            try { await Entradas.Salvar(new Entrada { Titulo = "x", Data = "57" }, false); Ok(false, "data inválida recusada"); } catch (ErroUsuario) { Ok(true, "data inválida recusada"); }

            // revisor (admin) devolve, depois aprova
            Ok(await Equipe.Entrar("marcio", "senha-de-teste-1") == null, "admin entra");
            await Entradas.Devolver(e3.Id, "Precisa de uma fonte escrita.");
            var (pub, ras) = await Entradas.Todas();
            Ok(ras.Count == 3 && ras.First(x => x.Id == e3.Id).Observacao != "", "devolvido com recado");
            await Entradas.Salvar(await Entradas.Abrir(e.Id), true);
            foreach (var id in new[] { e.Id, e2.Id, e3.Id }) { var x = await Entradas.Abrir(id); await Entradas.Salvar(x, true); await Entradas.Publicar(id, s => { }); }
            (pub, ras) = await Entradas.Todas();
            Ok(pub.Count == 3 && ras.Count == 0, "3 publicadas, nenhum rascunho");
            var site = await Repos.Site.Listar();
            Ok(site.ContainsKey("index.html") && site.ContainsKey($"registro/{e.Id}.html") && site.ContainsKey($"fotos/{e.Id}/p-{n1}") && site.ContainsKey($"fotos/{e.Id}/{n2}"), "site gerado com páginas, miniatura e vídeo");
            Ok(site.ContainsKey("CNAME"), "CNAME do domínio");

            // alteração de uma publicada: o site continua com a antiga até aprovar
            var alt = await Entradas.Abrir(e2.Id); alt.Titulo += " (alterado)"; await Entradas.Salvar(alt, false);
            var html = System.Text.Encoding.UTF8.GetString(await Repos.Site.Ler($"registro/{e2.Id}.html"));
            Ok(!html.Contains("(alterado)"), "alteração não vai ao site antes de aprovar");
            await Entradas.ExcluirRascunho(e2.Id);
            Ok((await Entradas.Todas()).pub.Count == 3, "apagar a alteração mantém a publicada");

            await Entradas.Despublicar(e3.Id, null);
            site = await Repos.Site.Listar();
            Ok(!site.ContainsKey($"registro/{e3.Id}.html"), "despublicada sai do site");
            await Entradas.Publicar(e3.Id, null);
            var antes = File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("PRESS_REPO_LOCAL"), "site", "_historico.txt")).Split('\n').Length;
            await Gerador.PublicarSite(null, "sem mudança");
            var depois = File.ReadAllText(Path.Combine(Environment.GetEnvironmentVariable("PRESS_REPO_LOCAL"), "site", "_historico.txt")).Split('\n').Length;
            Ok(antes == depois, "publicar sem mudança não grava nada");
            // (31/12/2026) 🕘 registro de atualizações + "Site atualizado em…" no rodapé
            var histAt = await Atualizacoes.Ler();
            var rod = await Repos.Site.Ler(Gerador.ArqRodape);
            var idx = System.Text.Encoding.UTF8.GetString(await Repos.Site.Ler("index.html"));
            Ok(histAt.Count >= 3 && histAt[0].OQue.StartsWith("Publicado: ") && histAt.Any(h => h.OQue.StartsWith("Tirado do site: ")) && histAt.All(h => h.Ok)
                && !histAt.Any(h => h.OQue == "sem mudança"), "registro de atualizações: publicar e tirar entram; \"já estava igual\" não");
            Ok(rod != null && System.Text.Encoding.UTF8.GetString(rod).Contains("Site atualizado em") && idx.Contains("data-atualizado") && idx.Contains(Gerador.ArqRodape),
                "rodapé: \"Site atualizado em…\" pelo atualizado.js");
            var sAt = await Entradas.LerSite(); sAt.RodapeAtualizado = false; await Entradas.SalvarSite(sAt);
            await Gerador.PublicarSite(null, "sem o rodapé da hora");
            Ok(await Repos.Site.Ler(Gerador.ArqRodape) == null && !System.Text.Encoding.UTF8.GetString(await Repos.Site.Ler("index.html")).Contains("data-atualizado")
                && (await Atualizacoes.Ler())[0].OQue == "sem o rodapé da hora", "rodapé da hora desligado: sai das páginas e o atualizado.js é apagado");
            sAt = await Entradas.LerSite(); sAt.RodapeAtualizado = true; await Entradas.SalvarSite(sAt);

            // (31/12/2026) 📨 vigia da nuvem: a 1ª consulta só marca o ponto; depois, mudou o arquivo do Cast → "Cast"; sem mudança → nada
            {
                var arqVigia = Path.Combine(Path.GetTempPath(), "press-vigia-" + Guid.NewGuid().ToString("N") + ".json");
                File.WriteAllText(arqVigia, "{}");
                var antesVigia = Environment.GetEnvironmentVariable("PRESS_AOVIVO_TESTE");
                Environment.SetEnvironmentVariable("PRESS_AOVIVO_TESTE", arqVigia);
                try
                {
                    VigiaNuvem.Esquecer();
                    var v1 = await VigiaNuvem.Mudou(); var v2 = await VigiaNuvem.Mudou();
                    File.SetLastWriteTimeUtc(arqVigia, DateTime.UtcNow.AddMinutes(1));
                    var v3 = await VigiaNuvem.Mudou(); var v4 = await VigiaNuvem.Mudou();
                    Ok(v1 == null && v2 == null && v3 == "Cast" && v4 == null && VigiaNuvem.UltimoAviso.StartsWith("Cast às "),
                        $"vigia da nuvem: avisa só quando muda ({v1 ?? "-"}/{v2 ?? "-"}/{v3 ?? "-"}/{v4 ?? "-"})");
                }
                finally { Environment.SetEnvironmentVariable("PRESS_AOVIVO_TESTE", antesVigia); VigiaNuvem.Esquecer(); try { File.Delete(arqVigia); } catch { } }
            }

            var pg = await Gerador.Previa(null);
            Ok(File.Exists(Path.Combine(Gerador.PastaPrevia, pg)), "prévia: " + pg);

            // convite
            var cod = Segredo.NovoCodigo();
            var cv = Segredo.CriarConvite("dono", "red", "site", "token-falso", cod, "Capela de Teste");
            var ab = Segredo.AbrirConvite(cv, cod.ToLowerInvariant());
            Ok(ab?.token == "token-falso" && ab?.nome == "Capela de Teste", "convite abre com o código (e traz o nome do site)");
            Ok(Segredo.AbrirConvite(cv, "AAAA-BBBB") == null, "convite não abre com código errado");

            // aparência: tema, cor e logo enviado
            {
                var s = await Entradas.LerSite();
                var png = Path.Combine(Program.PastaDados, "logo-teste.png");
                using (var bmp = new System.Drawing.Bitmap(900, 300)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.SteelBlue); bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png); }
                var nl = await Entradas.NovoLogo(png);
                s.Tema = "azul"; s.CorDestaque = "#123456"; s.FonteTitulos = "moderna"; s.Logo2 = nl; s.Congregacao = "";
                await Entradas.SalvarSite(s);
                var arqA = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var tema = System.Text.Encoding.UTF8.GetString(arqA["tema.css"]);
                Ok(tema.Contains("--rubrica:#1f4e8c") && tema.Contains("--rubrica:#123456") && tema.Contains("Segoe UI"), "tema azul + cor + fonte no tema.css");
                Ok(arqA.ContainsKey("img/" + nl) && arqA.ContainsKey("img/brasao-paroquia.png") && !arqA.ContainsKey("img/logo-pascom.png"), "logos: o enviado e o brasão entram; o que não é usado não");
                Ok(!System.Text.Encoding.UTF8.GetString(arqA["index.html"]).Contains("secao/msf.html"), "sem congregação, a seção dela some");
                s = await Entradas.LerSite(); s.Logo = ""; s.Logo2 = ""; s.Tema = "nada"; s.CorDestaque = "vermelho"; await Entradas.SalvarSite(s);
                s = await Entradas.LerSite();
                Ok(s.Tema == "livro" && s.CorDestaque == "", "tema/cor inválidos voltam ao padrão");
                var arqB = await Gerador.Gerar(s, (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(!arqB.Keys.Any(k => k.StartsWith("img/")) && System.Text.Encoding.UTF8.GetString(arqB["index.html"]).Contains("✠"), "sem logos: cruz no lugar e nenhuma imagem de logo");
                var novo = SiteCfg.Novo("Capela Nossa Senhora");
                Ok(novo.Logo == "" && novo.Congregacao == "" && novo.Paroquia == "Capela Nossa Senhora", "site novo começa sem logos da SJO");
            }

            // (23/12/2026) wizard: site da paróquia com áreas; o Livro Tombo vira área e os links antigos continuam
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var s = await Entradas.LerSite();
                var livroAntes = await Gerador.Gerar(s, (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(!livroAntes.ContainsKey("livro-tombo.html") && T(livroAntes, "index.html").Contains("Linha do tempo"), "sem wizard: o site continua só o Livro Tombo");
                s.Modelo = "paroquia"; s.Layout = "blocos"; s.Titulo = "Bem-vindo!";   // os testes dos blocos; o portal tem o dele no fim
                s.Areas = new List<string> { "horarios", "livro", "sacramentos", "dizimo", "contato", "inventada" };
                s.Inicio = new List<string> { "horarios", "apresentacao", "livro", "dizimo", "visita", "inventado" };
                s.Secretaria = "Terça a sexta: 9h às 17h"; s.Sacramentos = ""; s.Pix = " 00.000.000/0001-00 "; s.PixNome = "Paróquia de Teste"; s.DizimoTexto = "O dízimo sustenta a vida da comunidade.";
                await Entradas.SalvarSite(s);
                s = await Entradas.LerSite();
                Ok(s.Modelo == "paroquia" && !s.Areas.Contains("inventada") && !s.Inicio.Contains("inventado") && s.Pix == "00.000.000/0001-00", "áreas/blocos que ainda não existem são recusados; PIX sem espaços");
                var a = await Gerador.Gerar(s, (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html");
                Ok(ini.Contains("Bem-vindo!") && ini.Contains("Do Livro Tombo") && ini.Contains("chavePix") && ini.Contains("Ver no mapa"), "início da paróquia com blocos (horários, livro, PIX, visita)");
                Ok(ini.IndexOf("Missas e celebrações") < ini.IndexOf("class=\"apresentacao"), "blocos na ordem escolhida");
                Ok(ini.Contains("href=\"horarios.html\"") && ini.Contains("href=\"livro-tombo.html\"") && ini.Contains("href=\"dizimo.html\"") && !ini.Contains("href=\"sacramentos.html\""), "menu com as áreas; área vazia (sacramentos) não aparece");
                Ok(a.ContainsKey("livro-tombo.html") && a.ContainsKey("linha-do-tempo.html") && a.ContainsKey("secoes.html") && a.ContainsKey("sobre.html") && a.Keys.Any(k => k.StartsWith("registro/")), "Livro Tombo vira área e os endereços antigos continuam");
                Ok(T(a, "linha-do-tempo.html").Contains("class=\"subnav\"") && T(a, "linha-do-tempo.html").Contains("aria-current=\"page\">Livro Tombo"), "páginas do Livro Tombo com submenu e o menu marcando a área");
                Ok(T(a, "dizimo.html").Contains("O site não recebe pagamentos") && T(a, "horarios.html").Contains("a sexta: 9h") && T(a, "contato.html").Contains("Rua Greg"), "páginas de dízimo, horários e contato");
                Ok(!ini.Contains("O Livro Tombo oficial é guardado") && T(a, "livro-tombo.html").Contains("O Livro Tombo oficial é guardado"), "aviso do Livro Tombo só nas páginas dele");
                var pv = await Gerador.Previa(null, new SiteCfg { Modelo = "paroquia", Paroquia = "Previa sem salvar", Areas = new List<string> { "livro" } });
                Ok(File.ReadAllText(Path.Combine(Gerador.PastaPrevia, pv)).Contains("Previa sem salvar") && (await Entradas.LerSite()).Paroquia != "Previa sem salvar", "prévia do wizard não salva nada");
                s.Modelo = "livro"; await Entradas.SalvarSite(s);
                var volta = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(!volta.ContainsKey("livro-tombo.html") && !volta.ContainsKey("dizimo.html"), "voltar para \"só o Livro Tombo\" desfaz as áreas");
            }

            // (23/12/2026) varredura das redes: lista pública do Clara Mídias → redação → área "Nas redes"
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var dir = Path.Combine(Program.PastaDados, "teste-redes"); Directory.CreateDirectory(dir);
                string Png(string nome, System.Drawing.Color cor) { var p = Path.Combine(dir, nome); using (var bmp = new System.Drawing.Bitmap(1280, 720)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(cor); bmp.Save(p, System.Drawing.Imaging.ImageFormat.Png); } return p; }
                var capaYt = Png("yt.png", System.Drawing.Color.IndianRed); var capaIg = Png("ig.png", System.Drawing.Color.MediumPurple);
                var json = Path.Combine(dir, "redes-publicas.json");
                void Lista(params object[] posts) => File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = posts }));
                var yt = new { rede = "youtube", id = "abc123", tipo = "live", data = "2026-12-22T19:30", titulo = "Missa de Natal ao vivo", link = "https://www.youtube.com/watch?v=abc123", capa = capaYt };
                var ig = new { rede = "instagram", id = "1789", tipo = "foto", data = "2026-12-21T10:00", titulo = "Ensaio do coral", link = "https://www.instagram.com/p/xyz/", capa = capaIg };
                var fb = new { rede = "facebook", id = "55_66", tipo = "texto", data = "2026-12-20T08:00", titulo = "Horários de Natal", link = "https://www.facebook.com/55/posts/66", capa = "" };
                var ruim = new { rede = "instagram", id = "x", tipo = "foto", data = "2026-12-19T08:00", titulo = "link sem https", link = "http://exemplo", capa = "" };
                Lista(yt, ig, fb, ruim);
                Environment.SetEnvironmentVariable("PRESS_REDES_TESTE", json);
                var s = await Entradas.LerSite(); s.Modelo = "paroquia"; s.Areas = new List<string> { "livro", "redes" }; s.Inicio = new List<string> { "redes", "livro" }; await Entradas.SalvarSite(s);
                Ok(await Redes.Varrer(null) && (await Redes.Ler()).Count == 3, "varredura: 3 postagens válidas (a sem https fica fora)");
                // (23/12, noite) até 10 por rede (as marcadas como destaque primeiro) e a lista só conta como vista depois de guardada
                {
                    var muitas = Enumerable.Range(1, 14).Select(i => (object)new { rede = "youtube", id = "v" + i, tipo = "video", data = $"2026-11-{i:00}T10:00", titulo = "Vídeo " + i, link = "https://www.youtube.com/watch?v=v" + i, capa = "", destaque = i == 2 }).ToArray();
                    Lista(muitas); File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(3));
                    var l10 = (await Redes.Varrer(null)) ? await Redes.Ler() : new List<PostRede>();
                    Ok(l10.Count == 10 && l10.Any(p => p.Id == "v2") && l10.Any(p => p.Id == "v14") && !l10.Any(p => p.Id == "v3"), "redes: até 10 por rede — a de destaque (engajamento) e as mais novas");
                    Lista(yt, ig, fb, ruim); File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(4));
                    Ok(l10.First(p => p.Id == "v2").Destaque && !l10.First(p => p.Id == "v14").Destaque, "redes: a marca de destaque chega ao Press");
                    Ok(await Redes.Varrer(null) && (await Redes.Ler()).Count == 3, "redes: a lista volta ao normal");
                }
                // (24/12/2026) a mesma postagem em duas redes aparece uma vez só (o Instagram e o YouTube ganham do Facebook)
                {
                    PostRede P(string r, string id, string d, string tit, bool dest = false) => new PostRede { Rede = r, Id = id, Data = d, Titulo = tit, Link = $"https://{r}.com/{id}", Destaque = dest };
                    var base1 = new List<PostRede> {
                        P("instagram", "ig1", "2026-12-20T10:00", "Natal na paróquia! Venha celebrar conosco 🎄 #natal #sjo"),
                        P("facebook", "fb1", "2026-12-20T10:03", "Natal na Paróquia! Venha celebrar conosco 🎄", true),
                        P("youtube", "yt1", "2026-12-21T19:00", "Missa do 4º Domingo do Advento"),
                        P("facebook", "fb2", "2026-12-21T19:05", "Missa do 4º Domingo do Advento - ao vivo da Matriz"),
                        P("instagram", "ig2", "2026-12-18T08:00", ""), P("facebook", "fb3", "2026-12-18T08:06", ""), P("facebook", "fb4", "2026-12-18T09:30", ""),
                        P("instagram", "ig3", "2026-12-19T10:00", "Ensaio do coral para o Natal"), P("facebook", "fb5", "2026-12-19T10:00", "Horários das missas de Natal"),
                    };
                    base1.AddRange(Enumerable.Range(1, 12).Select(i => P("facebook", "fx" + i, $"2026-11-{i:00}T12:00", "Aviso exclusivo do Facebook número " + i)));
                    var r1 = Redes.Escolher(base1);
                    var ig1 = r1.First(p => p.Id == "ig1");
                    Ok(!r1.Any(p => p.Id == "fb1") && ig1.Tambem.Count == 1 && ig1.Tambem[0].Rede == "facebook" && ig1.Tambem[0].Link == "https://facebook.com/fb1" && ig1.Destaque, "redes: mesma postagem no Instagram e no Facebook — fica a do Instagram, com 'também no Facebook' e o destaque da cópia");
                    Ok(!r1.Any(p => p.Id == "fb2") && r1.First(p => p.Id == "yt1").Tambem.Any(o => o.Rede == "facebook"), "redes: mesmo vídeo no YouTube e no Facebook — fica o do YouTube");
                    Ok(!r1.Any(p => p.Id == "fb3") && r1.Any(p => p.Id == "fb4") && r1.First(p => p.Id == "ig2").Tambem.Count == 1, "redes: sem texto, só conta como a mesma até 10 minutos de diferença");
                    Ok(r1.Any(p => p.Id == "fb5") && r1.First(p => p.Id == "ig3").Tambem.Count == 0, "redes: textos diferentes na mesma hora continuam as duas");
                    var fbs = r1.Where(p => p.Rede == "facebook").ToList();
                    Ok(fbs.Count == 10 && fbs.Any(p => p.Id == "fb4") && fbs.Any(p => p.Id == "fb5"), "redes: o Facebook fica com 10, todas exclusivas (as repetidas não ocupam vaga)");
                    var base2 = base1.Select(p => P(p.Rede, p.Id, p.Data, p.Titulo, p.Id == "fb1")).ToList();   // sem o destaque herdado
                    base2.AddRange(Enumerable.Range(1, 10).Select(i => P("instagram", "ign" + i, $"2026-12-{i + 21:00}T09:00", "Postagem nova do Instagram " + i)));
                    var r2 = Redes.Escolher(base2);
                    Ok(!r2.Any(p => p.Id == "ig1") && r2.Any(p => p.Id == "fb1") && r2.First(p => p.Id == "fb1").Tambem.Count == 0, "redes: a do Instagram saiu das 10 dela — a do Facebook volta a aparecer");
                    // (25/12/2026) TikTok: o mesmo vídeo do Reels vira "também no TikTok"; os exclusivos entram (até 10)
                    var base4 = new List<PostRede> {
                        P("instagram", "r1", "2026-12-22T18:00", "Bastidores do presépio vivo da Matriz, venha ver"),
                        P("tiktok", "t1", "2026-12-22T21:30", "Bastidores do presépio vivo da Matriz, venha ver! #natal"),
                        P("tiktok", "t2", "2026-12-23T09:00", "Desafio do coral: qual o canto de Natal?"),
                    };
                    base4.AddRange(Enumerable.Range(1, 12).Select(i => P("tiktok", "tx" + i, $"2026-11-{i:00}T12:00", "Vídeo exclusivo do TikTok número " + i)));
                    var r4 = Redes.Escolher(base4);
                    Ok(!r4.Any(p => p.Id == "t1") && r4.First(p => p.Id == "r1").Tambem.Any(o => o.Rede == "tiktok" && o.Link == "https://tiktok.com/t1") && r4.Count(p => p.Rede == "tiktok") == 10 && r4.Any(p => p.Id == "t2"), "redes: TikTok — o mesmo vídeo do Reels fica no Instagram com 'também no TikTok'; os exclusivos entram, até 10");
                    Ok(Redes.Parecido(Redes.Normal("Missa às 19h! Venha 🙏 https://x.com/a #fé"), Redes.Normal("missa as 19h venha")) && !Redes.Parecido(Redes.Normal("Missa às 19h"), Redes.Normal("Terço às 19h")), "redes: comparação de texto sem acentos, emojis, links e hashtags");
                    // (24/12) repetida na MESMA rede (publicada duas vezes): fica uma só; "1º dia" e "2º dia" continuam as duas
                    var mesma = new List<PostRede> {
                        P("facebook", "a1", "2026-12-21T10:00", "Missas de Ano-Novo | Celebre conosco! Estamos chegando ao fim de mais um ano 🙏"),
                        P("facebook", "a2", "2026-12-21T10:07", "Missas de Ano-Novo | Celebre conosco! Estamos chegando ao fim de mais um ano 🙏"),
                        P("facebook", "n1", "2026-12-16T19:00", "Novena de Natal da nossa paróquia: 1º dia, hoje às 19h na Matriz"),
                        P("facebook", "n2", "2026-12-17T19:00", "Novena de Natal da nossa paróquia: 2º dia, hoje às 19h na Matriz"),
                        P("instagram", "i1", "2026-12-10T08:00", "Bom dia! Que Deus abençoe a sua semana com muita paz e alegria"),
                        P("instagram", "i2", "2026-12-20T08:00", "Bom dia! Que Deus abençoe a sua semana com muita paz e alegria"),
                        P("youtube", "y1", "2026-12-02T10:00", "CAMPANHA AMIGOS DE SÃO JOSÉ"),
                        P("youtube", "y2", "2026-12-04T10:00", "CAMPANHA AMIGOS DE SÃO JOSÉ | JUNTOS PELA REFORMA DA NOSSA IGREJA MATRIZ"),
                    };
                    var r3 = Redes.Escolher(mesma);
                    Ok(r3.Count(p => p.Id == "a1" || p.Id == "a2") == 1 && r3.Any(p => p.Id == "a2"), "redes: a mesma postagem duas vezes na mesma rede aparece uma vez só (a mais nova)");
                    Ok(r3.Any(p => p.Id == "n1") && r3.Any(p => p.Id == "n2"), "redes: '1º dia' e '2º dia' da novena são postagens diferentes");
                    Ok(r3.Any(p => p.Id == "i1") && r3.Any(p => p.Id == "i2") && r3.Any(p => p.Id == "y1") && r3.Any(p => p.Id == "y2"), "redes: texto igual com mais de 3 dias, ou só parecido, continua");                }
                var lidas = await Redes.Ler();
                Ok(lidas.First(p => p.Rede == "youtube").Capa != "" && await Redes.Capa(lidas.First(p => p.Rede == "instagram").Capa) != null && lidas.First(p => p.Rede == "facebook").Capa == "", "capas guardadas na redação (cópia pequena)");
                Ok(!await Redes.Varrer(null), "sem mudança na lista: não grava nada");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pgr = T(a, "redes.html");
                Ok(ini.Contains("Nas redes") && ini.Contains("href=\"redes.html\"") && ini.IndexOf("Nas redes</h2>") < ini.IndexOf("Do Livro Tombo"), "início com o bloco Nas redes, na ordem");
                Ok(System.Text.RegularExpressions.Regex.Matches(pgr, "class=\"post-rede ").Count == 3 && pgr.Contains("filtro-redes") && pgr.Contains("target=\"_blank\""), "página Nas redes com as 3 postagens e o filtro por rede");
                Ok(a.Keys.Count(k => k.StartsWith("redes/")) == 2, "capas copiadas para o site");
                Lista(yt, fb);
                File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(5));
                Ok(await Redes.Varrer(null) && (await Redes.Ler()).Count == 2 && await Redes.Capa(lidas.First(p => p.Rede == "instagram").Capa) == null, "postagem que saiu da lista: sai do site e a capa é apagada");
                // (24/12) a cópia do Facebook não vira cartão: o do Instagram ganha "também no Facebook" (e o filtro por rede acha)
                Lista(ig, new { rede = "facebook", id = "77_88", tipo = "foto", data = "2026-12-21T10:04", titulo = "Ensaio do coral", link = "https://www.facebook.com/77/posts/88", capa = "" });
                File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(6));
                await Redes.Varrer(null);
                var pgt = T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "redes.html");
                Ok(System.Text.RegularExpressions.Regex.Matches(pgt, "class=\"post-rede ").Count == 1 && pgt.Contains("data-tambem=\"facebook\"") && pgt.Contains("data-href=\"https://www.facebook.com/77/posts/88\"") && pgt.Contains("também no") && pgt.Contains("data-filtro=\"facebook\""), "página Nas redes: um cartão só, com 'também no Facebook' e o filtro do Facebook");
                File.WriteAllText(Path.Combine(Program.PastaDados, "redes-tambem.html"), pgt);
                Lista(yt, fb); File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(7)); await Redes.Varrer(null);   // volta como estava (o Ao vivo usa)
                Environment.SetEnvironmentVariable("PRESS_REDES_TESTE", null);
            }

            // (23/12/2026) varredura da agenda: eventos da Secretaria na nuvem → redação → área "Agenda" (o que passou some)
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var nuvem = Path.Combine(Program.PastaDados, "teste-agenda");
                foreach (var d in new[] { "eventos", "removidos", "config" }) Directory.CreateDirectory(Path.Combine(nuvem, d));
                string cartaz;
                using (var bmp = new System.Drawing.Bitmap(1080, 1350)) using (var ms = new MemoryStream())
                { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.SteelBlue); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg); cartaz = "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray()); }
                string Dia(int n) => DateTime.Today.AddDays(n).ToString("yyyy-MM-dd");
                void Ev(string id, object item) => File.WriteAllText(Path.Combine(nuvem, "eventos", id + ".json"), System.Text.Json.JsonSerializer.Serialize(new { id, item, atualizado = 1 }));
                File.WriteAllText(Path.Combine(nuvem, "config", "agenda.json"), System.Text.Json.JsonSerializer.Serialize(new { id = "agenda", valor = new { locais = new[] { new { id = "L1", tipo = "Capela", nome = "Santa Luzia", endereco = "Rua A, 10" } } } }));
                Ev("sece-a", new { titulo = "Cantata de Natal", data = Dia(3), hora = "19:30", localId = "L1", descricao = "Com o coral", cartaz });
                Ev("sece-b", new { titulo = "Evento que passou", data = Dia(-3), hora = "10:00" });
                Ev("sece-c", new { titulo = "Novena", data = Dia(1), dataFim = Dia(9), diario = true, hora = "", localTexto = "Matriz" });
                Ev("sece-d", new { titulo = "Apagado na Secretaria", data = Dia(4) });
                File.WriteAllText(Path.Combine(nuvem, "removidos", "config__sece-d.json"), "{}");
                Environment.SetEnvironmentVariable("PRESS_AGENDA_TESTE", nuvem);
                var s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "agenda" }; s.Inicio = new List<string> { "agenda", "livro" }; await Entradas.SalvarSite(s);
                var mudou = await AgendaSite.Varrer(null); var ag = await AgendaSite.Ler();
                Ok(mudou && ag.Count == 2 && ag[0].Id == "sece-c" && ag[1].Id == "sece-a", "agenda: 2 eventos por vir (o que passou e o apagado ficam fora), na ordem da data");
                var a1 = ag.First(e => e.Id == "sece-a");
                Ok(a1.Local == "Capela Santa Luzia, Rua A, 10" && a1.Cartaz != "" && await AgendaSite.Cartaz(a1.Cartaz) != null, "local da Secretaria e cartaz guardado (cópia pequena)");
                Ok(!await AgendaSite.Varrer(null), "agenda sem mudança: não grava nada");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pga = T(a, "agenda.html"); var ics = T(a, "agenda/sece-a.ics");
                Ok(ini.Contains("Agenda</h2>") && ini.Contains("href=\"agenda.html\"") && ini.IndexOf("Agenda</h2>") < ini.IndexOf("Do Livro Tombo"), "início com o bloco Agenda, na ordem");
                Ok(pga.Contains("Cantata de Natal") && pga.Contains("Novena") && !pga.Contains("passou") && !pga.Contains("Apagado") && pga.Contains(", todos os dias"), "página Agenda com os eventos por vir");
                Ok(ics.Contains("BEGIN:VEVENT") && ics.Contains("SUMMARY:Cantata de Natal") && ics.Contains("DTSTART:" + Dia(3).Replace("-", "") + "T193000") && ics.Contains("LOCATION:Capela Santa Luzia\\, Rua A\\, 10")
                    && T(a, "agenda/sece-c.ics").Contains("RRULE:FREQ=DAILY;COUNT=9") && a.ContainsKey("agenda/" + a1.Cartaz), "\"Salvar na minha agenda\" (.ics) e cartaz no site");
                File.Delete(Path.Combine(nuvem, "eventos", "sece-a.json"));
                Ok(await AgendaSite.Varrer(null) && (await AgendaSite.Ler()).Count == 1 && await AgendaSite.Cartaz(a1.Cartaz) == null, "evento que saiu da nuvem: sai do site e o cartaz é apagado");
                Environment.SetEnvironmentVariable("PRESS_AGENDA_TESTE", null);
            }

            // (23/12/2026) varredura do Ao vivo: lives públicas do Cast na nuvem → redação → faixa, bloco e página "Ao vivo"
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var json = Path.Combine(Program.PastaDados, "teste-ao-vivo.json");
                string Hora(double h) => DateTime.Now.AddHours(h).ToString("yyyy-MM-ddTHH:mm");
                void Lista(params object[] l) { File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = l })); File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(new Random().Next(10, 999))); }
                var noAr = new { id = "abcDEF12345", titulo = "Missa da Noite de Natal", inicio = Hora(-0.2), estado = "aovivo" };
                var amanha = new { id = "xyz98765432", titulo = "Missa do Dia de Natal", inicio = Hora(20), estado = "agendada" };
                Lista(noAr, amanha, new { id = "id ruim!", titulo = "x", inicio = Hora(1), estado = "agendada" });
                Environment.SetEnvironmentVariable("PRESS_AOVIVO_TESTE", json);
                var s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "aovivo" }; s.Inicio = new List<string> { "aovivo", "livro" }; await Entradas.SalvarSite(s);
                var mudou = await AoVivo.Varrer(null); var l = await AoVivo.Ler();
                Ok(mudou && l.Count == 2 && l[0].Estado == "aovivo" && l[0].Link == "https://www.youtube.com/watch?v=abcDEF12345", "ao vivo: a live no ar e a agendada (id estranho fica fora)");
                Ok(!await AoVivo.Varrer(null), "ao vivo sem mudança: não grava nada");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pgv = T(a, "ao-vivo.html");
                Ok(ini.Contains("class=\"faixa-aovivo\"") && T(a, "livro-tombo.html").Contains("class=\"faixa-aovivo\"") && ini.Contains("data-ate=") && ini.Contains("e.remove()"), "faixa \"Ao vivo agora\" em todas as páginas, que some sozinha no navegador");
                Ok(ini.Contains("Ao vivo</h2>") && ini.Contains("Próxima transmissão") && ini.IndexOf("Ao vivo</h2>") < ini.IndexOf("Do Livro Tombo"), "início com o bloco Ao vivo, na ordem");
                Ok(pgv.Contains("youtube-nocookie.com/embed/abcDEF12345") && pgv.Contains("Próximas transmissões") && pgv.Contains("Missa do Dia de Natal") && pgv.Contains("Transmissões anteriores"), "página Ao vivo: vídeo no ar, próximas e as anteriores (do Clara Mídias)");
                Ok(pgv.Contains("<a class=\"live-capa\" href=\"https://www.youtube.com/watch?v=xyz98765432\"") && pgv.Contains("i.ytimg.com/vi/xyz98765432/hqdefault.jpg"), "próxima transmissão com a capa do vídeo (clicável)");
                Lista(amanha);
                var varreu = await AoVivo.Varrer(null);
                var aAm = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(varreu && !T(aAm, "index.html").Contains("class=\"faixa-aovivo\""), "a live acabou: a faixa sai do site");
                Ok(T(aAm, "index.html").Contains("live-capa") && T(aAm, "index.html").Contains("xyz98765432/hqdefault.jpg"), "bloco Ao vivo do início: a próxima transmissão com a capa");
                Lista(noAr); await AoVivo.Varrer(null);
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro" }; s.Inicio = new List<string> { "livro" }; await Entradas.SalvarSite(s);
                Ok(!T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("faixa-aovivo"), "site sem a área Ao vivo: sem faixa");
                Environment.SetEnvironmentVariable("PRESS_AOVIVO_TESTE", null);
            }

            // (23/12/2026) varredura da Infantil: vídeos do Studio publicados pelo Clara Mídias → redação → bloco e página "Infantil"
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var dir = Path.Combine(Program.PastaDados, "teste-infantil"); Directory.CreateDirectory(dir);
                var capa = Path.Combine(dir, "capa.png");
                using (var bmp = new System.Drawing.Bitmap(480, 360)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.Gold); bmp.Save(capa, System.Drawing.Imaging.ImageFormat.Png); }
                var json = Path.Combine(dir, "infantil.json");
                void Lista(params object[] l) { File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = l })); File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(new Random().Next(10, 999))); }
                var v1 = new { id = "kid111AAAAA", titulo = "São José carpinteiro", descricao = "Para conversar com as crianças sobre o trabalho.", data = "2026-12-20T10:00", capa };
                var v2 = new { id = "kid222BBBBB", titulo = "O presépio", descricao = "", data = "2026-12-22T10:00", capa };
                Lista(v1, v2, new { id = "<script>", titulo = "x", descricao = "", data = "2026-12-23T10:00", capa });
                Environment.SetEnvironmentVariable("PRESS_INFANTIL_TESTE", json);
                var s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "infantil" }; s.Inicio = new List<string> { "infantil", "livro" }; await Entradas.SalvarSite(s);
                var mudou = await InfantilSite.Varrer(null); var l = await InfantilSite.Ler();
                Ok(mudou && l.Count == 2 && l[0].Id == "kid222BBBBB" && l.All(v => v.Capa != "") && await InfantilSite.Capa(l[0].Capa) != null, "infantil: os 2 vídeos, o mais novo primeiro, com miniatura guardada (id estranho fica fora)");
                Ok(!await InfantilSite.Varrer(null), "infantil sem mudança: não grava nada");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pgi = T(a, "infantil.html");
                Ok(ini.Contains("Infantil</h2>") && ini.Contains("kid222BBBBB") && !ini.Contains("kid111AAAAA") && ini.Contains("href=\"infantil.html\"") && ini.IndexOf("Infantil</h2>") < ini.IndexOf("Do Livro Tombo"), "início com o bloco Infantil (o vídeo mais novo), na ordem");
                Ok(System.Net.WebUtility.HtmlDecode(pgi).Contains("São José carpinteiro") && System.Net.WebUtility.HtmlDecode(pgi).Contains("O presépio"), "página Infantil com os 2 vídeos");
                Ok(pgi.Contains("youtube-nocookie.com/embed/") && !pgi.Contains("<iframe"), "página Infantil: o YouTube só carrega no clique");
                Ok(a.ContainsKey("infantil/kid222BBBBB.jpg") && pgi.Contains("src=\"infantil/kid222BBBBB.jpg\""), "página Infantil: miniaturas guardadas no próprio site");
                Lista(v2);
                Ok(await InfantilSite.Varrer(null) && (await InfantilSite.Ler()).Count == 1 && await InfantilSite.Capa("kid111AAAAA.jpg") == null, "vídeo que saiu da lista: sai do site e a miniatura é apagada");
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro" }; s.Inicio = new List<string> { "livro" }; await Entradas.SalvarSite(s);
                Ok(!T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("Infantil</h2>"), "site sem a área Infantil: sem o bloco");
                Environment.SetEnvironmentVariable("PRESS_INFANTIL_TESTE", null);
            }

            // (23/12/2026) tirinhas do santo do dia: aprovadas no Studio → nuvem → redação → bloco e página "Infantil", no dia de cada uma
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Text.Encoding.UTF8.GetString(b) : "";
                var dir = Path.Combine(Program.PastaDados, "teste-tirinhas"); Directory.CreateDirectory(dir);
                string Dia(int n) => DateTime.Today.AddDays(n).ToString("yyyy-MM-dd");
                void Jpg(string nome) { using var bmp = new System.Drawing.Bitmap(540, 1370); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.MediumPurple); bmp.Save(Path.Combine(dir, nome), System.Drawing.Imaging.ImageFormat.Jpeg); }
                var json = Path.Combine(dir, "tirinhas.json");
                void Lista(params int[] dias)
                {
                    var l = dias.Select(n => new { data = Dia(n), santo = "Santo " + (n + 10), titulo = "Título " + n, arquivo = Dia(n) + ".jpg", alt = "Tirinha do santo do dia: Santo " + (n + 10) + ". Quadro 1: Vovô: \"Olá\"" }).ToList<object>();
                    l.Add(new { data = Dia(0), santo = "falso", titulo = "", arquivo = "../../segredo.jpg", alt = "" });
                    File.WriteAllText(json, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = l }));
                    File.SetLastWriteTimeUtc(json, DateTime.UtcNow.AddSeconds(new Random().Next(10, 999)));
                }
                foreach (var n in new[] { -1, 0, 1 }) Jpg(Dia(n) + ".jpg");
                Lista(-1, 0, 1);
                Environment.SetEnvironmentVariable("PRESS_TIRINHAS_TESTE", dir);
                var s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "infantil" }; s.Inicio = new List<string> { "infantil", "livro" }; await Entradas.SalvarSite(s);
                var mudou = await TirinhasSite.Varrer(null); var l = await TirinhasSite.Ler();
                Ok(mudou && l.Count == 2 && l[0].Data == Dia(0) && l[1].Data == Dia(-1) && await TirinhasSite.Imagem(Dia(0) + ".jpg") != null, "tirinhas: a de hoje e a de ontem (a de amanhã espera o dia; nome de arquivo estranho fica fora)");
                Ok(!await TirinhasSite.Varrer(null) && TirinhasSite.UltimoResultado.Contains("esperando o dia"), "tirinhas sem mudança: não grava nada (e avisa que há uma esperando)");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pgi = System.Net.WebUtility.HtmlDecode(T(a, "infantil.html"));
                Ok(ini.Contains("class=\"tirinha grande\"") && ini.Contains("tirinhas/" + Dia(0) + ".jpg") && !ini.Contains(Dia(-1) + ".jpg") && a.ContainsKey("tirinhas/" + Dia(0) + ".jpg"), "início: a tirinha de hoje no bloco Infantil");
                Ok(pgi.Contains("Tirinha do santo do dia") && pgi.Contains("Tirinhas anteriores") && pgi.Contains("Quadro 1: Vovô") && !pgi.Contains(Dia(1)), "página Infantil: a de hoje grande, as anteriores, texto alternativo; a de amanhã ainda não");
                TirinhasSite.Hoje = () => DateTime.Today.AddDays(1);
                Ok(await TirinhasSite.Varrer(null) && (await TirinhasSite.Ler())[0].Data == Dia(1), "virou o dia: a tirinha aprovada para amanhã entra sozinha");
                Lista(0, 1);
                Ok(await TirinhasSite.Varrer(null) && (await TirinhasSite.Ler()).Count == 2 && await TirinhasSite.Imagem(Dia(-1) + ".jpg") == null, "tirinha tirada no Studio: sai do site e a imagem é apagada");
                TirinhasSite.Hoje = () => DateTime.Today;
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro" }; s.Inicio = new List<string> { "livro" }; await Entradas.SalvarSite(s);
                Environment.SetEnvironmentVariable("PRESS_TIRINHAS_TESTE", null);
            }

            // (23/12/2026) pastorais: lista e eventos aprovados da Secretaria (site/pastorais.json) + texto da Pascom → páginas
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Net.WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(b)) : "";
                var arqP = Path.Combine(Program.PastaDados, "teste-pastorais.json");
                string Dia(int n) => DateTime.Today.AddDays(n).ToString("yyyy-MM-dd");
                object paginas = new { };
                void Sec(bool aberta, params object[] eventos)
                {
                    File.WriteAllText(arqP, System.Text.Json.JsonSerializer.Serialize(new
                    {
                        gerado = DateTime.Now, agendaAberta = aberta,
                        pastorais = new object[] { new { id = "ecc", nome = "Encontro de Casais com Cristo" }, new { id = "musica", nome = "Pastoral da Música" }, new { id = "../x", nome = "falsa" }, new { id = "vazia", nome = "Pastoral Sem Nada" } },
                        eventos, paginas,
                    }));
                    File.SetLastWriteTimeUtc(arqP, DateTime.UtcNow.AddSeconds(new Random().Next(10, 999)));
                }
                Sec(true, new { pastoral = "ecc", titulo = "Encontro de casais", ini = Dia(5), fim = "", hora = "19:30", local = "Salão paroquial" },
                          new { pastoral = "musica", titulo = "Ensaio geral", ini = Dia(-3), fim = "", hora = "20:00", local = "" },
                          new { pastoral = "intrusa", titulo = "Não deveria", ini = Dia(2), fim = "", hora = "", local = "" });
                Environment.SetEnvironmentVariable("PRESS_PASTORAIS_TESTE", arqP);
                var s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "pastorais" }; s.Inicio = new List<string> { "pastorais", "livro" }; await Entradas.SalvarSite(s);
                var ag = (await PastoraisSite.Varrer(null)) ? await PastoraisSite.Agenda() : null;
                Ok(ag != null && ag.Pastorais.Count == 3 && ag.Eventos.Count == 2 && ag.Eventos.All(e => e.Pastoral != "intrusa"), "pastorais: lista e eventos da Secretaria (id estranho e pastoral desconhecida ficam fora)");
                Ok(!await PastoraisSite.Varrer(null), "pastorais sem mudança: não grava nada");
                Ok(await PastoraisSite.Salvar(new PastoralSite { Id = "musica", Nome = "x", Sobre = "Cantamos nas Missas.", Contato = "Fale com a Maria (21) 98765-4321" }) != null, "contato com celular de pessoa: o Press recusa (LGPD)");
                Ok(await PastoraisSite.Salvar(new PastoralSite { Id = "musica", Nome = "Pastoral da Música", Icone = "🎵", Sobre = "Cantamos nas Missas.\n\nVenha ensaiar.", Encontros = "Quintas, 20h, na matriz", Contato = "WhatsApp da pastoral: (21) 99999-0000" }) == null
                   && await PastoraisSite.Salvar(new PastoralSite { Nome = "Grupo de Oração Nova Vida", Sobre = "Oramos juntos." }) == null, "texto da Pascom salvo (e pastoral criada só no Press)");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                if (Environment.GetEnvironmentVariable("PRESS_TESTE_SAIDA") is string sai && sai != "")   // para olhar as páginas no navegador
                    foreach (var kv in a) { var f = Path.Combine(sai, kv.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, kv.Value); }
                var lista = T(a, "pastorais.html"); var ecc = T(a, "pastoral-ecc.html"); var mus = T(a, "pastoral-musica.html"); var ini = T(a, "index.html");
                Ok(lista.Contains("Encontro de Casais com Cristo") && lista.Contains("Pastoral da Música") && lista.Contains("Grupo de Oração Nova Vida") && !lista.Contains("Pastoral Sem Nada") && !a.ContainsKey("pastoral-vazia.html"),
                   "página Pastorais: só as que têm texto ou evento");
                Ok(ecc.Contains("Encontro de casais") && ecc.Contains("Salão paroquial") && ecc.Contains("Procure a secretaria") && mus.Contains("Cantamos nas Missas.") && mus.Contains("Venha ensaiar.") && !mus.Contains("Ensaio geral"),
                   "página de cada pastoral: texto, encontros futuros (o que passou some) e contato padrão");
                Ok(ini.Contains("Encontro de casais") && ini.Contains("pastorais.html") && a.Keys.Any(k => k.StartsWith("agenda/p-") && k.EndsWith(".ics")), "início: próximos encontros das pastorais, com o .ics");
                // (26/12/2026) 📲 app do site
                var man = a.TryGetValue("manifest.webmanifest", out var mb) ? System.Text.Json.Nodes.JsonNode.Parse(mb) : null;
                Ok(man != null && (string)man["display"] == "standalone" && (string)man["start_url"] == "./index.html" && man["icons"]?.AsArray().Count == 3
                   && a.Keys.Count(k => k.StartsWith("app/icone-") && k.EndsWith(".png")) == 4 && new[] { "sw.js", "instalar.js" }.All(a.ContainsKey)
                   && man["icons"].AsArray().All(i => a.TryGetValue((string)i["src"], out var png) && png.Length > 1000 && png[1] == (byte)'P') && ini.Contains("apple-touch-icon\" href=\"app/icone-180-"),
                   "app do site: manifesto, ícones (PNG), sw.js e instalar.js");
                Ok(ini.Contains("rel=\"manifest\" href=\"manifest.webmanifest\"") && ini.Contains("apple-touch-icon") && ini.Contains("src=\"instalar.js\" data-raiz=\"\"")
                   && a.Where(kv => kv.Key.StartsWith("registro/") && kv.Key.EndsWith(".html")).All(kv => T(a, kv.Key).Contains("src=\"../instalar.js\" data-raiz=\"../\"")),
                   "app do site: toda página liga o manifesto e o botão (com o caminho certo nas subpastas)");
                // ícone do jubileu até uma data: antes dela muda o ícone (outro nome de arquivo); depois volta ao brasão
                var sJ = await Entradas.LerSite(); var icBrasao = (string)man["icons"][0]["src"];
                sJ.AppIcone = "jubileu"; sJ.AppIconeAte = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd"); await Entradas.SalvarSite(sJ);
                var aJ = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var icJ = (string)System.Text.Json.Nodes.JsonNode.Parse(aJ["manifest.webmanifest"])["icons"][0]["src"];
                sJ = await Entradas.LerSite(); sJ.AppIconeAte = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"); await Entradas.SalvarSite(sJ);
                var aV = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var icV = (string)System.Text.Json.Nodes.JsonNode.Parse(aV["manifest.webmanifest"])["icons"][0]["src"];
                Ok(icJ != icBrasao && aJ.ContainsKey(icJ) && icV == icBrasao, "ícone do app: o do jubileu até a data marcada, depois volta ao brasão");
                sJ = await Entradas.LerSite(); sJ.AppIcone = ""; sJ.AppIconeAte = ""; await Entradas.SalvarSite(sJ);

                // (23/12/2026) 📅 calendário: a Agenda (a Novena do teste da agenda continua na redação) + os encontros das pastorais
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "pastorais", "calendario" }; s.Inicio = new List<string> { "semana", "livro" }; await Entradas.SalvarSite(s);
                var ac = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                if (Environment.GetEnvironmentVariable("PRESS_TESTE_SAIDA") is string sai2 && sai2 != "")
                    foreach (var kv in ac) { var f = Path.Combine(sai2, kv.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, kv.Value); }
                var cal = T(ac, "calendario.html"); var feed = T(ac, "calendario.ics"); var fEcc = T(ac, "agenda/pastoral-ecc.ics"); var ic = T(ac, "index.html");
                Ok(cal.Contains("Novena") && cal.Contains("Encontro de casais") && cal.Contains("data-grupo=\"ecc\"") && cal.Contains("data-grupo=\"paroquia\"") && cal.Contains("data-dia=\"" + Dia(5) + "\"")
                   && !cal.Contains("Ensaio geral") && cal.Contains("href=\"pastoral-ecc.html\"") && cal.Contains("filtro-cal") && cal.Contains("data-fim="),
                   "calendário: agenda e pastorais juntas, mês a mês, com filtro (o que passou fica fora e o resto sai sozinho no navegador)");
                Ok(feed.Contains("X-WR-CALNAME:") && System.Text.RegularExpressions.Regex.Matches(feed, "BEGIN:VEVENT").Count == 2 && feed.Contains("RRULE:FREQ=DAILY;COUNT=9")
                   && fEcc.Contains("SUMMARY:Encontro de casais") && !fEcc.Contains("Novena") && a.Count > 0 && T(ac, "pastoral-ecc.html").Contains("Assinar os encontros desta pastoral") && cal.Contains("webcal://"),
                   "calendário para assinar no celular: um com tudo e um por pastoral");
                Ok(ic.Contains("Próximos dias</h2>") && ic.IndexOf("Novena") > 0 && ic.IndexOf("Novena") < ic.IndexOf("Encontro de casais") && ic.Contains("href=\"calendario.html\">Ver o calendário"),
                   "início: bloco Próximos dias com agenda e pastorais, na ordem");
                Ok(ic.Contains("href=\"calendario.html\"") && T(ac, "pastorais.html").Contains("📅 Todos os encontros no calendário"), "menu e página Pastorais levam ao calendário");
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "calendario" }; await Entradas.SalvarSite(s);
                ac = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao); cal = T(ac, "calendario.html");
                Ok(cal.Contains("Encontro de casais") && !cal.Contains("href=\"pastoral-ecc.html\"") && !ac.ContainsKey("pastoral-ecc.html") && ac.ContainsKey("calendario.ics"),
                   "calendário sem a área Pastorais: os encontros aparecem, mas sem link para página que não existe");
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro", "pastorais" }; s.Inicio = new List<string> { "pastorais", "livro" }; await Entradas.SalvarSite(s);
                Sec(false, new { pastoral = "ecc", titulo = "Encontro de casais", ini = Dia(5), fim = "", hora = "19:30", local = "Salão paroquial" });
                Ok(await PastoraisSite.Varrer(null) && (await PastoraisSite.Agenda()).Eventos.Count == 0, "agenda do portal fechada: nenhum evento vai para o site");

                // (portal 0.7.0) texto da coordenação pelo portal: espera a Pascom; ✅ usar = um clique
                paginas = new Dictionary<string, object>
                {
                    ["ecc"] = new { icone = "💑", sobre = "Casais que caminham juntos na fé.", encontros = "Sábados, 19h", participar = "Procure a equipe no fim da Missa.", contato = "", em = "2026-12-23T10:00:00Z" },
                    ["intrusa"] = new { sobre = "não deveria", em = "2026-12-23T10:00:00Z" },
                };
                Sec(true, new { pastoral = "ecc", titulo = "Encontro de casais", ini = Dia(5), fim = "", hora = "19:30", local = "Salão paroquial" });
                await PastoraisSite.Varrer(null);
                var a2 = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(await PastoraisSite.Pendentes() == 1 && !T(a2, "pastoral-ecc.html").Contains("Casais que caminham"), "texto da coordenação chega, mas não vai ao site antes da Pascom usar");
                Ok(await PastoraisSite.UsarProposta("ecc") == null && await PastoraisSite.Pendentes() == 0, "✅ usar no site: um clique e some da lista de espera");
                a2 = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                Ok(T(a2, "pastoral-ecc.html").Contains("Casais que caminham") && T(a2, "pastoral-ecc.html").Contains("Sábados, 19h"), "depois de usar, a página da pastoral mostra o texto da coordenação");
                paginas = new Dictionary<string, object> { ["ecc"] = new { sobre = "Texto novo.", contato = "Carla (21) 97777-1234", em = "2026-12-24T10:00:00Z" } };
                Sec(true); await PastoraisSite.Varrer(null);
                Ok(await PastoraisSite.Pendentes() == 1 && await PastoraisSite.UsarProposta("ecc") != null && await PastoraisSite.IgnorarProposta("ecc") == null && await PastoraisSite.Pendentes() == 0,
                   "texto com celular de pessoa não entra no site (LGPD); ignorar tira da espera");
                s = await Entradas.LerSite(); s.Areas = new List<string> { "livro" }; s.Inicio = new List<string> { "livro" }; await Entradas.SalvarSite(s);
                Environment.SetEnvironmentVariable("PRESS_PASTORAIS_TESTE", null);
            }

            // (23/12/2026) 📚 seções editáveis por site: renomear, reordenar, esconder, apagar vazia, criar; o endereço não muda
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Net.WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(b)) : "";
                var s = await Entradas.LerSite(); var (pub2, ras2) = await Entradas.Todas(); var uso = pub2.Concat(ras2).Select(e => e.Secao).ToHashSet();
                List<SecaoSite> Copia() => Secoes.Editaveis(s).Select(x => new SecaoSite { Id = x.Id, Nome = x.Nome, Desc = x.Desc, Oculta = x.Oculta }).ToList();
                Ok(Secoes.Arrumar(s, Copia().Where(x => x.Id != "matriz").ToList(), uso) != null && Secoes.Arrumar(s, Copia().Where(x => x.Id != Secoes.PadraoId).ToList(), uso) != null,
                   "seções: a que tem registros e a padrão não podem ser apagadas");
                var l = Copia();
                var mat = l.First(x => x.Id == "matriz"); mat.Nome = "Nossa igreja matriz"; l.Remove(mat); l.Insert(0, mat);
                l.First(x => x.Id == "msf").Oculta = true; l.RemoveAll(x => x.Id == "parocos");
                l.Add(new SecaoSite { Nome = "Música e Liturgia", Desc = "Os corais e a equipe de liturgia" }); l.Add(new SecaoSite { Id = "../segredo", Nome = "Outra seção" });
                Ok(Secoes.Arrumar(s, l, uso) == null && s.Secoes.Count == 8 && s.Secoes[0].Id == "matriz" && s.Secoes.Any(x => x.Id == "musica-e-liturgia") && s.Secoes.Any(x => x.Id == "outra-secao") && !s.Secoes.Any(x => x.Id.Contains('/')),
                   "seções: renomear, reordenar, esconder, apagar a vazia e criar (endereço pelo nome, nada de caminho estranho)");
                await Entradas.SalvarSite(s);
                var ex = await Entradas.Salvar(new Entrada { Titulo = "Registro com seção que sumiu", Data = "2000", Secao = "parocos" }, false);
                Ok(ex.Secao == Secoes.PadraoId, "registro numa seção que não existe mais vai para a seção padrão");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var sec = T(a, "secoes.html"); var reg2 = T(a, "registro/" + e2.Id + ".html"); var reg3 = T(a, "registro/" + e3.Id + ".html");
                Ok(sec.Contains("Nossa igreja matriz") && sec.IndexOf("Nossa igreja matriz") < sec.IndexOf("Origens e fundação") && sec.Contains("Música e Liturgia") && !sec.Contains("Párocos e vigários")
                   && a.ContainsKey("secao/matriz.html") && a.ContainsKey("secao/musica-e-liturgia.html") && !a.ContainsKey("secao/parocos.html") && !a.ContainsKey("secao/msf.html"),
                   "site: seções na ordem nova, com o nome novo no mesmo endereço; a apagada e a escondida sem página");
                Ok(reg3.Contains("Nossa igreja matriz") && reg2 != "" && !reg2.Contains("secao/msf.html") && reg2.Contains("<h1>Fundação dos Missionários"), "registro de seção escondida continua, sem link para página que não existe");
                (pub2, ras2) = await Entradas.Todas(); uso = pub2.Concat(ras2).Select(e => e.Secao).ToHashSet();
                Ok(Secoes.Arrumar(s, Secoes.Padrao(s), uso) == null, "voltar às seções de fábrica (as novas estavam vazias)");
                s.Secoes = new List<SecaoSite>(); await Entradas.SalvarSite(s);
            }

            // (23/12/2026, noite) 📰 portal: redes na manchete, campanhas, cartazes (N dias antes), comunidades (agenda do MA),
            // notícias da Igreja (só manchete + link), pastorais; cor litúrgica nas laterais
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Net.WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(b)) : "";
                string Dia(int n) => DateTime.Today.AddDays(n).ToString("yyyy-MM-dd");
                string Img(System.Drawing.Color cor, int w, int h) { using var bmp = new System.Drawing.Bitmap(w, h); using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(cor); using var ms = new MemoryStream(); bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg); return "data:image/jpeg;base64," + Convert.ToBase64String(ms.ToArray()); }
                var raiz = Path.Combine(Program.PastaDados, "teste-portal"); Directory.CreateDirectory(raiz);
                // redes
                var dirR = Path.Combine(raiz, "redes"); Directory.CreateDirectory(dirR);
                string Png(string nome, System.Drawing.Color cor) { var p = Path.Combine(dirR, nome); using (var bmp = new System.Drawing.Bitmap(1280, 720)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(cor); bmp.Save(p, System.Drawing.Imaging.ImageFormat.Png); } return p; }
                var jr = Path.Combine(dirR, "redes.json");
                File.WriteAllText(jr, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = new object[] {
                    new { rede = "instagram", id = "i1", tipo = "foto", data = Dia(0) + "T09:00", titulo = "Montagem do presépio da Matriz", link = "https://www.instagram.com/p/i1/", capa = Png("i1.png", System.Drawing.Color.SeaGreen) },
                    new { rede = "youtube", id = "y1", tipo = "live", data = Dia(-1) + "T19:30", titulo = "Missa do 4º Domingo do Advento", link = "https://www.youtube.com/watch?v=y1", capa = Png("y1.png", System.Drawing.Color.IndianRed) },
                    new { rede = "facebook", id = "f1", tipo = "foto", data = Dia(-1) + "T12:00", titulo = "Horários das Missas de Natal", link = "https://www.facebook.com/1/posts/2", capa = Png("f1.png", System.Drawing.Color.SteelBlue) },
                    new { rede = "instagram", id = "i2", tipo = "reel", data = Dia(-2) + "T18:00", titulo = "Ensaio do coral infantil", link = "https://www.instagram.com/p/i2/", capa = Png("i2.png", System.Drawing.Color.MediumPurple) },
                    new { rede = "facebook", id = "f2", tipo = "texto", data = Dia(-3) + "T08:00", titulo = "Campanha do quilo: obrigado!", link = "https://www.facebook.com/1/posts/3", capa = "" },
                    new { rede = "instagram", id = "i3", tipo = "foto", data = Dia(-5) + "T09:00", titulo = "Rumo aos 70 anos: começa a novena do jubileu", link = "https://www.instagram.com/p/i3/", capa = Png("i3.png", System.Drawing.Color.Maroon) },
                    new { rede = "youtube", id = "y2", tipo = "short", data = Dia(-4) + "T10:00", titulo = "O que é o Advento? (1 minuto)", link = "https://www.youtube.com/shorts/y2", capa = Png("y2.png", System.Drawing.Color.Goldenrod) },
                } }));
                File.SetLastWriteTimeUtc(jr, DateTime.UtcNow.AddSeconds(new Random().Next(10, 999)));
                Environment.SetEnvironmentVariable("PRESS_REDES_TESTE", jr);
                // agenda (eventos com cartaz) + agenda do MiguelAngelus (comunidades e horários)
                var nuvem = Path.Combine(raiz, "agenda");
                foreach (var d in new[] { "eventos", "removidos", "config" }) Directory.CreateDirectory(Path.Combine(nuvem, d));
                void Ev(string id, object item) => File.WriteAllText(Path.Combine(nuvem, "eventos", id + ".json"), System.Text.Json.JsonSerializer.Serialize(new { id, item, atualizado = 1 }));
                Ev("sece-perto", new { titulo = "Cantata de Natal", data = Dia(2), hora = "19:30", localId = "M", cartaz = Img(System.Drawing.Color.DarkRed, 1080, 1350) });
                Ev("sece-longe", new { titulo = "Retiro de Carnaval", data = Dia(40), hora = "08:00", localId = "M", cartaz = Img(System.Drawing.Color.Teal, 1080, 1350) });
                Ev("sece-jub", new { titulo = "Missa em ação de graças pelo Jubileu", data = Dia(12), hora = "10:00", localId = "M" });
                Ev("sece-sem", new { titulo = "Reunião do conselho", data = Dia(5), hora = "20:00", localTexto = "Salão paroquial" });
                var dom = (int)DateTime.Today.DayOfWeek;
                File.WriteAllText(Path.Combine(nuvem, "config", "agenda.json"), System.Text.Json.JsonSerializer.Serialize(new { id = "agenda", valor = new {
                    paroquia = "Paróquia de Teste",
                    locais = new object[] {
                        new { id = "M", tipo = "Matriz", nome = "São José Operário", sigla = "SJO", endereco = "Rua Gregório de Castro Morais, 1058 - Jardim Guanabara", cor = "#8b1e1e", padroeiro = new { nome = "São José Operário", dia = "05-01", cor = "branco" } },
                        new { id = "C1", tipo = "Capela", nome = "Santa Luzia", sigla = "SL", endereco = "Rua A, 10", cor = "#1e5b8b" } },
                    regras = new object[] {
                        new { id = "r1", tipo = "Missa", dia = 0, semana = "todas", hora = "08:00", localId = "M", descricao = "", ativa = true },
                        new { id = "r2", tipo = "Missa", dia = 0, semana = "todas", hora = "18:00", localId = "M", descricao = "", ativa = true },
                        new { id = "r3", tipo = "Missa", dia = dom, semana = "todas", hora = "19:00", localId = "C1", descricao = "intenção da família Silva", ativa = true },
                        new { id = "r4", tipo = "Batizado", dia = 6, semana = "todas", hora = "10:00", localId = "M", descricao = "", ativa = true },
                        new { id = "r5", tipo = "Confissões", dia = (dom + 1) % 7, semana = "todas", hora = "09:00", localId = "M", descricao = "", ativa = true } },
                    excecoes = new Dictionary<string, object> { [Dia(0) + "|r3"] = new { cancelada = true } },
                    avulsos = new object[] { new { id = "a1", data = Dia(1), hora = "15:00", tipo = "Terço", localId = "C1", descricao = "" } } } }));
                Environment.SetEnvironmentVariable("PRESS_AGENDA_TESTE", nuvem);
                // campanhas
                var dirC = Path.Combine(raiz, "campanhas"); Directory.CreateDirectory(dirC);
                File.WriteAllText(Path.Combine(dirC, "secc-telhado.json"), System.Text.Json.JsonSerializer.Serialize(new { id = "secc-telhado", item = new { titulo = "Reforma do telhado da Matriz", descricao = "Ajude a trocar as telhas antes das chuvas.", meta = 30000, obtido = 12450, mostrarValores = true, status = "ativa", chave = "campanha@paroquia.org.br", arte = Img(System.Drawing.Color.DarkOrange, 1200, 1200), qr = Img(System.Drawing.Color.White, 600, 600) } }));
                File.WriteAllText(Path.Combine(dirC, "secc-pausada.json"), System.Text.Json.JsonSerializer.Serialize(new { id = "secc-pausada", item = new { titulo = "Campanha pausada", status = "pausada" } }));
                Environment.SetEnvironmentVariable("PRESS_CAMPANHAS_TESTE", dirC);
                // notícias (RSS de exemplo)
                var dirN = Path.Combine(raiz, "noticias"); Directory.CreateDirectory(dirN);
                string Rss(string site, params (string t, string l, int h)[] itens) => "<?xml version=\"1.0\"?><rss version=\"2.0\"><channel><title>x</title>" + string.Concat(itens.Select(i => $"<item><title><![CDATA[{i.t}]]></title><link>{i.l}</link><pubDate>{DateTime.UtcNow.AddHours(-i.h):R}</pubDate></item>")) + "</channel></rss>";
                File.WriteAllText(Path.Combine(dirN, "vaticannews.xml"), Rss("vaticannews.va", ("Papa: o Natal é a festa da esperança", "https://www.vaticannews.va/pt/papa/news/2026-12/natal.html", 2), ("Link de fora não entra", "https://golpe.exemplo/x", 1)));
                File.WriteAllText(Path.Combine(dirN, "cnbb.xml"), Rss("cnbb.org.br", ("CNBB divulga mensagem de Natal", "https://www.cnbb.org.br/mensagem-natal/", 5)));
                Environment.SetEnvironmentVariable("PRESS_NOTICIAS_TESTE", dirN);
                // pastorais, com a "permanência" (dias dos avisos) da Secretaria
                var arqP = Path.Combine(raiz, "pastorais.json");
                File.WriteAllText(arqP, System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, agendaAberta = true, diasAvisos = 21,
                    pastorais = new object[] { new { id = "ecc", nome = "Encontro de Casais com Cristo" }, new { id = "musica", nome = "Pastoral da Música" } },
                    eventos = new object[] { new { pastoral = "ecc", titulo = "Encontro de casais", ini = Dia(6), fim = "", hora = "19:30", local = "Salão paroquial" } }, paginas = new { } }));
                Environment.SetEnvironmentVariable("PRESS_PASTORAIS_TESTE", arqP);

                var s = await Entradas.LerSite(); s.Modelo = "paroquia"; s.Layout = ""; s.Noticias = null; s.LivroDestaque = true; s.FundoLiturgico = true;
                s.Areas = new List<string> { "jubileu", "livro", "redes", "agenda", "comunidades", "pastorais", "dizimo", "calendario" };
                s.JubileuData = Dia(130); s.JubileuTexto = "## Como participar\nA paróquia prepara uma **novena** e a Missa solene."; await Entradas.SalvarSite(s);
                s = await Entradas.LerSite();
                Ok(s.Portal && s.FontesNoticias.SequenceEqual(Noticias.Padrao) && s.Areas.Contains("comunidades"), "portal é o padrão do site da paróquia; notícias de fábrica; área Comunidades aceita");
                await Redes.Varrer(null, true); var agMudou = await AgendaSite.Varrer(null, true); await PastoraisSite.Varrer(null, true);
                var camMudou = await CampanhasSite.Varrer(null, true); var notMudou = await Noticias.Varrer(s.FontesNoticias, null);
                var com = await Comunidades.Ler();
                Ok(agMudou && com.Locais.Count == 2 && com.Semana.Count == 4 && !com.Semana.Any(x => x.Tipo == "Batizado"), "comunidades: Matriz e capela, horários públicos (batizado fica fora)");
                Ok(com.Proximas.Any(o => o.Data == Dia(0) && o.LocalId == "C1" && o.Cancelada) && com.Proximas.Any(o => o.Data == Dia(1) && o.Tipo == "Terço"), "próximas celebrações: exceção (cancelada) e avulso público");
                Ok(!System.Text.Encoding.UTF8.GetString(Comunidades.Bytes(com)).Contains("Silva"), "comunidades: descrição (intenção) não vai ao site (LGPD)");
                var camps = await CampanhasSite.Ler();
                Ok(camMudou && camps.Count == 1 && camps[0].Valores.Contains("12.450") && camps[0].Arte != "" && camps[0].Qr != "" && await CampanhasSite.Imagem(camps[0].Arte) != null, "campanhas: só a ativa, com valores, arte e QR guardados");
                var semMeta = CampanhasSite.DoArquivo(System.Text.Encoding.UTF8.GetBytes("{\"id\":\"secc-x\",\"item\":{\"titulo\":\"Reforma\",\"status\":\"ativa\",\"meta\":10000,\"obtido\":4000,\"mostrarValores\":true,\"mostrador\":\"nenhum\",\"chave\":\"pix@x\"}}"), out _, out _);
                Ok(semMeta != null && semMeta.Pct == 0 && semMeta.Valores == "" && semMeta.Chave == "pix@x", "campanha \"não mostrar a meta\": sem percentual nem valores no site, Pix continua");
                var nots = await Noticias.Ler();
                Ok(notMudou && nots.Count == 2 && nots.All(n => n.Link.StartsWith("https://www.vaticannews.va/") || n.Link.StartsWith("https://www.cnbb.org.br/")), "notícias: só manchetes com link do próprio site de origem");
                var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                var ini = T(a, "index.html"); var pc = T(a, "comunidades.html");
                Ok(ini.Contains("class=\"portal\"") && ini.Contains("pt-manchetes") && ini.Contains("pt-card pt-grande") && ini.IndexOf("Montagem do presépio") < ini.IndexOf("pt-colunas"), "início em portal: a postagem mais nova na manchete");
                Ok(ini.Contains("Nas redes da paróquia") && ini.Contains("pt-rede rede-youtube") && ini.Contains("pt-rede rede-facebook"), "portal: colunas por rede");
                Ok(ini.Contains("Reforma do telhado da Matriz") && ini.Contains("campanha@paroquia.org.br") && !ini.Contains("Campanha pausada") && a.ContainsKey("campanhas/" + camps[0].Arte), "portal: campanha aberta com arte, Pix e QR (a pausada não)");
                Ok(ini.Contains("Vem aí na paróquia") && ini.Contains("Cantata de Natal") && !ini.Contains("Retiro de Carnaval</h3>"), "portal: cartaz do evento que está perto; o de daqui a 40 dias ainda não (21 dias da Secretaria)");
                Ok(ini.Contains("Próximas celebrações") && ini.Contains("(não haverá)") && ini.Contains("Nossas comunidades") && ini.Contains("Rua A, 10"), "portal: próximas celebrações (com a cancelada) e comunidades");
                Ok(ini.Contains("Notícias da Igreja") && ini.Contains("Papa: o Natal é a festa da esperança") && ini.Contains("Vatican News") && !ini.Contains("golpe.exemplo"), "portal: notícias da Igreja com a fonte");
                Ok(ini.Contains("Encontro de Casais com Cristo") && ini.Contains("Livro Tombo · a história da paróquia") && ini.Contains("Reunião do conselho"), "portal: pastorais, Livro Tombo em destaque e agenda na lateral");
                Ok(ini.Contains("src=\"liturgia.js\"") && ini.Contains("tempo-liturgico.js") && a.ContainsKey("liturgia.js") && ini.Contains("class=\"portal-site\""), "cor litúrgica: o calendário do MiguelAngelus vai junto com o site");
                Ok(pc.Contains("Comunidades e horários") && pc.Contains("Santa Luzia") && pc.Contains("Padroeiro: São José Operário") && pc.Contains("pt-horarios") && pc.Contains("Ver no mapa"), "página Comunidades e horários");
                // (25/12/2026) textos: padroeira/padroeiro, "1ª quinta-feira do mês", horas sem zero, dois dias seguidos
                Ok(Comunidades.TituloPadroeiro("Nossa Senhora de Fátima") == "Padroeira" && Comunidades.TituloPadroeiro("Santa Luzia") == "Padroeira" && Comunidades.TituloPadroeiro("São Jorge") == "Padroeiro", "padroeira × padroeiro pelo nome");
                Ok(Comunidades.NoMes("1", 4) == "1ª quinta-feira do mês" && Comunidades.NoMes("ultima", 6) == "último sábado do mês" && Comunidades.NoMes("2", 0) == "2º domingo do mês", "semana do mês no feminino e no masculino");
                // (31/12/2026) "todo dia X do mês" (MiguelAngelus 1.9.40): diaMes no lugar de dia/semana
                var hojeM = new DateTime(2027, 1, 5);
                var comM = Comunidades.Montar(System.Text.Encoding.UTF8.GetBytes("{\"locais\":[{\"id\":\"M\",\"tipo\":\"Matriz\",\"nome\":\"São José\"}],\"regras\":["
                    + "{\"id\":\"f\",\"diaMes\":13,\"hora\":\"19:30\",\"tipo\":\"Missa\",\"localId\":\"M\",\"ativa\":true},"
                    + "{\"id\":\"d\",\"dia\":0,\"semana\":\"todas\",\"hora\":\"07:00\",\"tipo\":\"Missa\",\"localId\":\"M\",\"ativa\":true}]}"), hojeM);
                var mensal = comM.Semana.FirstOrDefault(x => x.DiaMes == 13);
                Ok(comM.Semana.Count == 2 && mensal != null && mensal.Dia == Comunidades.DiaMensal && comM.Semana.Last() == mensal
                    && Comunidades.NomeDia(mensal.Dia) == "Todo mês" && Comunidades.Complemento(mensal) == "todo dia 13"
                    && comM.Proximas.Count(o => o.Hora == "19:30") == 1 && comM.Proximas.Any(o => o.Hora == "19:30" && o.Data == "2027-01-13")
                    && comM.Proximas.Count(o => o.Hora == "07:00") == 2, "celebração de todo dia 13: linha \"Todo mês\" e só o dia 13 nas próximas");
                var ev2 = Gerador.QuandoEvento(new EventoSite { Data = "2026-12-24", DataFim = "2026-12-25", Diario = true, Hora = "18:00", HoraFim = "19:30" });
                var ev9 = Gerador.QuandoEvento(new EventoSite { Data = "2026-12-01", DataFim = "2026-12-09", Diario = true, Hora = "07:30" });
                Ok(ev2 == "24 e 25 de dezembro · 18h às 19h30" && ev9 == "De 1 a 9 de dezembro, todos os dias · 7h30", "evento de vários dias: " + ev2 + " | " + ev9);                var arqP2 = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(arqP)); arqP2["diasAvisos"] = 60; File.WriteAllText(arqP, arqP2.ToJsonString()); File.SetLastWriteTimeUtc(arqP, DateTime.UtcNow.AddSeconds(new Random().Next(1000, 9999)));
                await PastoraisSite.Varrer(null, true);
                Ok(T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("Retiro de Carnaval</h3>"), "permanência de 60 dias na Secretaria: o cartaz do retiro entra");
                var pj = T(a, "jubileu.html");
                Ok(ini.Contains("class=\"jub-faixa\"") && ini.Contains("img/jubileu-70-anos.png") && ini.Contains("Faltam <b>130</b> dias") && ini.Contains("Próximo: <b>Missa em ação de graças pelo Jubileu") && a.ContainsKey("img/jubileu-70-anos.png"), "portal: faixa do jubileu com o selo, a contagem e o próximo evento");
                Ok(ini.Contains("img/sao-jose-operario.png") && ini.Contains("São José Operário, rogai por nós!") && ini.Contains("Festa em 1º de maio") && !pc.Contains("pt-comunidade-img") && !pc.Contains("img/sao-jose-operario.png"), "padroeiro: imagem, nome e festa (da Matriz na agenda do MA) só no início; a página das comunidades fica sem a imagem");
                Ok(pj.Contains("Os preparativos") && pj.Contains("<strong>novena</strong>") && pj.Contains("Missa em ação de graças pelo Jubileu") && !pj.Contains("Reunião do conselho</h3>") && pj.Contains("Rumo aos 70 anos") && pj.Contains("70 anos de história") && ini.Contains("href=\"jubileu.html\""), "página do Jubileu: texto, programação e postagens (só as do jubileu), história e menu");
                var saida = Path.Combine(Program.PastaDados, "site-portal");
                foreach (var kv in a) { var f = Path.Combine(saida, kv.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, kv.Value); }

                // (24/12/2026) 🏠 Estúdio do site, fase 1: lugar e ordem dos blocos, e o menu
                async Task<Dictionary<string, byte[]>> GerarCom(Action<SiteCfg> mudar)
                {
                    var sx = await Entradas.LerSite(); mudar(sx); await Entradas.SalvarSite(sx);
                    return await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                }
                var fabrica = T(await GerarCom(x => x.PortalBlocos = new List<BlocoLugar>()), "index.html");
                var lugares0 = Gerador.LugaresPortal(await Entradas.LerSite());
                Ok(lugares0.Select(l => l.Id).SequenceEqual(Gerador.BlocosPortal.Select(b => b.id)) && lugares0.All(l => !l.Oculto), "estúdio: sem nada guardado, os blocos ficam no lugar de fábrica");
                Ok(T(await GerarCom(x => x.PortalBlocos = Gerador.BlocosPortal.Select(b => new BlocoLugar { Id = b.id, Zona = b.zona }).ToList()), "index.html") == fabrica, "estúdio: o layout de fábrica guardado sai igual ao portal de hoje");
                var mexido = Gerador.BlocosPortal.Select(b => new BlocoLugar { Id = b.id, Zona = b.zona }).ToList();
                mexido.First(b => b.Id == "noticias").Zona = "baixo"; mexido.First(b => b.Id == "padroeiro").Oculto = true;
                var agenda = mexido.First(b => b.Id == "agenda"); mexido.Remove(agenda); agenda.Zona = "principal"; mexido.Insert(0, agenda);
                mexido.Add(new BlocoLugar { Id = "inventado", Zona = "lado" }); mexido.First(b => b.Id == "celebracoes").Zona = "nenhures";
                var im = T(await GerarCom(x => x.PortalBlocos = mexido), "index.html");
                File.WriteAllText(Path.Combine(saida, "estudio-mexido.html"), im);   // para ver a tela do estúdio com a prévia de verdade
                Ok(im.IndexOf("Notícias da Igreja") > im.IndexOf("</aside>") && im.IndexOf("Notícias da Igreja") > 0, "estúdio: Notícias na faixa de baixo, depois das colunas");
                Ok(!im.Contains("rogai por nós") && im.IndexOf("🗓 Agenda") < im.IndexOf("Nas redes da paróquia") && im.IndexOf("🗓 Agenda") < im.IndexOf("class=\"pt-lateral\""), "estúdio: padroeiro escondido; a Agenda subiu para o alto da coluna principal");
                Ok(im.Contains("Próximas celebrações") && im.IndexOf("Próximas celebrações") > im.IndexOf("class=\"pt-lateral\"") && Gerador.LugaresPortal(await Entradas.LerSite()).Count == Gerador.BlocosPortal.Length, "estúdio: bloco inventado sai; zona errada volta ao lugar de fábrica");
                var semLado = T(await GerarCom(x => x.PortalBlocos = Gerador.BlocosPortal.Select(b => new BlocoLugar { Id = b.id, Zona = b.zona == "lado" ? "principal" : b.zona }).ToList()), "index.html");
                Ok(semLado.Contains("pt-colunas sem-lado") && !semLado.Contains("class=\"pt-lateral\"") && semLado.Contains("Secretaria paroquial"), "estúdio: tudo na coluna principal = sem coluna do lado");
                var am = await GerarCom(x => { x.PortalBlocos = new List<BlocoLugar>(); x.MenuNomes = new Dictionary<string, string> { ["jubileu"] = "Jubileu 70 anos", ["inicio"] = " " }; x.MenuMais = new List<string> { "calendario", "pastorais" }; x.MenuFora = new List<string> { "livro" }; });
                var im2 = T(am, "index.html"); File.WriteAllText(Path.Combine(saida, "estudio-menu.html"), im2); var nav = im2.Substring(im2.IndexOf("<nav class=\"menu\">"), im2.IndexOf("</nav>", im2.IndexOf("<nav class=\"menu\">")) - im2.IndexOf("<nav class=\"menu\">"));
                Ok(nav.Contains(">Jubileu 70 anos</a>") && nav.Contains(">Início</a>") && nav.IndexOf("jubileu.html") < nav.IndexOf("redes.html"), "menu: nome trocado (e o vazio volta ao de fábrica)");
                Ok(nav.Contains("<details class=\"menu-mais\">") && nav.IndexOf("calendario.html") > nav.IndexOf("menu-mais") && nav.IndexOf("pastorais.html") > nav.IndexOf("menu-mais") && nav.IndexOf("redes.html") < nav.IndexOf("menu-mais"), "menu: Calendário e Pastorais dentro do \"Mais ▾\"");
                Ok(!nav.Contains("livro-tombo.html") && am.ContainsKey("livro-tombo.html"), "menu: Livro Tombo fora do menu, mas a página continua no site");
                Ok(T(am, "calendario.html").Contains("<summary aria-current=\"page\">Mais ▾</summary>"), "menu: na página que está no \"Mais\", o \"Mais\" fica marcado");
                await GerarCom(x => { x.MenuNomes = new Dictionary<string, string>(); x.MenuMais = new List<string>(); x.MenuFora = new List<string>(); });
                // (24/12/2026) 🗂 perfis do site + pedidos do pároco (A Paróquia, Comunidades × Horário de missas, Pastorais…, Serviço Social)
                {
                    var arPerfil = (await Entradas.LerSite()).Areas.ToList(); var indexAntes = T(await GerarCom(x => { }), "index.html");
                    Ok(!Gerador.AreasPadrao.Contains("missas") && !Gerador.AreasPadrao.Contains("paroquia") && !Gerador.AreasPadrao.Contains("social"), "perfis: as áreas novas do pároco não vêm ligadas num site novo");
                    var rp = (dynamic)await Entradas.Perfis("criar", "", "", PerfisSite.ParocoId, "");
                    string idp = rp.novo; var sp = await Entradas.LerSite(); var pp = PerfisSite.Achar(sp, idp);
                    Ok(idp == "portal-do-paroco" && pp != null && pp.Nome == "Portal do pároco" && sp.Areas.SequenceEqual(arPerfil) && PerfisSite.IdAtivo(sp) == "basico", "perfis: \"Portal do pároco\" criado fora do ar (o site continua no Básico)");
                    var ea = pp.Estrutura.Areas;
                    Ok(ea.Take(6).SequenceEqual(new[] { "jubileu", "paroquia", "comunidades", "missas", "pastorais", "social" }) && ea.Contains("calendario") && pp.Estrutura.MenuMais.Contains("calendario") && pp.Estrutura.MenuMais.Contains("dizimo") && pp.Estrutura.MenuNomes["pastorais"] == "Pastorais, movimentos e serviços", "perfil do pároco: menu na ordem do pedido; o resto no \"Mais\"; Pastorais, movimentos e serviços");
                    Ok(T(await GerarCom(x => { }), "index.html") == indexAntes, "perfis: criar um perfil não muda o site no ar");
                    // o site como ficaria com o perfil (sem os textos ainda): Horário de missas e Comunidades separados; A Paróquia e Serviço Social não aparecem vazios
                    var comT = await Comunidades.Ler(); var matrizId = comT.Locais.First(l => l.Tipo == "Matriz").Id;
                    var apf = await Gerador.Gerar(PerfisSite.Com(await Entradas.LerSite(), idp), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                    var mi = T(apf, "horario-de-missas.html"); var cm = T(apf, "comunidades.html"); var navp = T(apf, "index.html");
                    navp = navp.Substring(navp.IndexOf("<nav class=\"menu\">"), navp.IndexOf("</nav>", navp.IndexOf("<nav class=\"menu\">")) - navp.IndexOf("<nav class=\"menu\">"));
                    File.WriteAllText(Path.Combine(saida, "perfil-missas.html"), mi); File.WriteAllText(Path.Combine(saida, "perfil-comunidades.html"), cm);
                    Ok(mi.Contains("<h1>Horário de missas</h1>") && mi.Contains("pt-missas-matriz") && mi.IndexOf("pt-missas-matriz") < mi.IndexOf("Missas nas comunidades") && mi.Contains("Santa Luzia") && mi.Contains($"id=\"c-{matrizId}\""), "Horário de missas: a Matriz primeiro, depois as comunidades");
                    Ok(mi.Contains("Mudanças nos próximos dias") && mi.Contains("(não haverá)"), "Horário de missas: as mudanças dos próximos dias (a cancelada)");
                    Ok(cm.Contains("<h1>Comunidades</h1>") && !cm.Contains("pt-horarios") && cm.Contains($"horario-de-missas.html#c-{matrizId}") && cm.Contains("Ver no mapa"), "Comunidades (perfil do pároco): sem a tabela de horários, com o link para o Horário de missas");
                    Ok(!apf.ContainsKey("paroquia.html") && !apf.ContainsKey("servico-social.html") && !navp.Contains("paroquia.html") && navp.Contains("horario-de-missas.html") && navp.Contains(">Pastorais, movimentos e serviços</a>") && T(apf, "pastorais.html").Contains("<h1>Pastorais, movimentos e serviços</h1>"), "perfil do pároco: área sem texto não aparece; menu com os nomes novos");
                    await Gerador.Previa(null, PerfisSite.Com(await Entradas.LerSite(), idp), "", null);
                    Ok(File.Exists(Path.Combine(Gerador.PastaPrevia, "paroquia.html")) && File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "paroquia.html")).Contains("dica-previa"), "prévia do Estúdio: A Paróquia aparece com o aviso do que falta escrever");
                    // os textos (valem para todos os perfis)
                    await GerarCom(x => { x.Congregacao = "Missionários da Sagrada Família"; x.HistoriaParoquia = "A paróquia foi criada em **1957**."; x.TextoCongregacao = "Fundada pelo Pe. Berthier."; x.NossosPadres = "Pe. A, MSF — pároco\nPe. B, MSF — vigário"; x.SocialTexto = "O serviço social atende as famílias."; x.SocialAtendimento = "Terças, 14h às 17h"; x.HistoriaComunidades = new Dictionary<string, string> { [matrizId] = "A Matriz foi a primeira igreja do bairro.", ["../x"] = "não entra" }; });
                    var sx2 = await Entradas.LerSite();
                    Ok(sx2.HistoriaComunidades.Count == 1 && sx2.Perfis.Count == 1, "textos do pároco guardados (id esquisito não entra); o perfil continua guardado");
                    var apf2 = await Gerador.Gerar(PerfisSite.Com(sx2, idp), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                    var pq = T(apf2, "paroquia.html"); var ss = T(apf2, "servico-social.html");
                    Ok(pq.Contains("<strong>1957</strong>") && pq.Contains("<h2>Missionários da Sagrada Família</h2>") && pq.Contains("Pe. B, MSF — vigário") && pq.Contains("livro-tombo.html") && !pq.Contains("dica-previa"), "A Paróquia: história, congregação, padres e o link para o Livro Tombo");
                    Ok(ss.Contains("atende as famílias") && ss.Contains("Terças, 14h às 17h") && T(apf2, "comunidades.html").Contains("primeira igreja do bairro"), "Serviço Social e a história da comunidade");
                    Ok(!T(await GerarCom(x => { }), "index.html").Contains("paroquia.html"), "Básico no ar: com os textos escritos, o menu dele continua igual");
                    // o Estúdio salva no perfil fora do ar
                    var ed = PerfisSite.Com(await Entradas.LerSite(), idp); ed.MenuNomes["social"] = "Ação social";
                    await Entradas.SalvarEstudio(ed, "teste", idp);
                    var sx3 = await Entradas.LerSite();
                    Ok(PerfisSite.Achar(sx3, idp).Estrutura.MenuNomes["social"] == "Ação social" && !(sx3.MenuNomes ?? new Dictionary<string, string>()).ContainsKey("social") && sx3.Areas.SequenceEqual(arPerfil), "Estúdio: salvar no perfil fora do ar não mexe no site");
                    // usar no site e voltar
                    await Entradas.Perfis("ativar", idp, "", "", "");
                    var sx4 = await Entradas.LerSite();
                    Ok(PerfisSite.IdAtivo(sx4) == idp && sx4.Areas.Contains("missas") && sx4.Perfis.Count == 1 && sx4.Perfis[0].Id == "basico" && sx4.Perfis[0].Estrutura.Areas.SequenceEqual(arPerfil), "perfis: Portal do pároco no site; o Básico fica guardado");
                    var ia = T(await GerarCom(x => { }), "index.html");
                    Ok(ia.Contains("servico-social.html\">Ação social</a>") && ia.Contains("paroquia.html"), "perfis: o site sai com o menu do pároco");
                    var erro = ""; try { await Entradas.Perfis("apagar", idp, "", "", ""); } catch (ErroUsuario ex1) { erro = ex1.Message; }
                    Ok(erro.Contains("está no site"), "perfis: não apaga o que está no site");
                    await Entradas.Perfis("ativar", "basico", "", "", "");
                    var sx5 = await Entradas.LerSite();
                    Ok(PerfisSite.IdAtivo(sx5) == "basico" && sx5.PerfilId == "" && sx5.Areas.SequenceEqual(arPerfil) && T(await GerarCom(x => { }), "index.html") == indexAntes, "perfis: de volta ao Básico, o site sai igual ao de antes");
                    await Entradas.Perfis("renomear", idp, "Portal novo", "", ""); await Entradas.Perfis("apagar", idp, "", "", "");
                    Ok((await Entradas.LerSite()).Perfis.Count == 0, "perfis: renomear e apagar o guardado");
                    await GerarCom(x => { x.HistoriaParoquia = ""; x.TextoCongregacao = ""; x.NossosPadres = ""; x.SocialTexto = ""; x.SocialAtendimento = ""; x.HistoriaComunidades = new Dictionary<string, string>(); });
                }

                // (24/12/2026) 🏠 Estúdio do site, fase 2: linhas com moldes de colunas, ajustes de cada bloco, prévia marcada
                var lin0 = Gerador.LinhasPortal(await Entradas.LerSite());
                Ok(lin0.Count == 2 && lin0[0].Molde == "1" && lin0[1].Molde == "2-1" && lin0[1].Colunas[1].Any(b => b.Id == "padroeiro"), "estúdio F2: sem linhas guardadas, a página vem da fase 1 (largura toda + 2/3 e 1/3)");
                Ok(T(await GerarCom(x => x.PortalLinhas = lin0), "index.html") == fabrica, "estúdio F2: as linhas de fábrica guardadas saem iguais ao portal de hoje");
                BlocoCfg B(string id) => new BlocoCfg { Id = id };
                var ontem = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"); var amanha = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd");
                var linhas2 = new List<LinhaPortal>
                {
                    new LinhaPortal { Molde = "1-1-1", Colunas = { new List<BlocoCfg> { B("noticias") }, new List<BlocoCfg> { B("agenda") }, new List<BlocoCfg> { B("celebracoes") } } },
                    new LinhaPortal { Molde = "1", Colunas = { new List<BlocoCfg> { new BlocoCfg { Id = "redes", Variante = "misturado", Qtd = 1 }, B("noticias") } } },
                    new LinhaPortal { Molde = "2-1", Colunas = { new List<BlocoCfg> { new BlocoCfg { Id = "eventos", Titulo = "Programe-se", Variante = "faixa", Qtd = 99 }, new BlocoCfg { Id = "campanhas", Ate = ontem } },
                        new List<BlocoCfg> { new BlocoCfg { Id = "padroeiro", Aparelho = "pc" }, new BlocoCfg { Id = "pastorais", De = amanha } }, new List<BlocoCfg> { B("comunidades") } } },
                    new LinhaPortal { Molde = "9-9", Colunas = { new List<BlocoCfg> { B("inventado"), new BlocoCfg { Id = "agenda", Variante = "xyz" } } } },
                };
                var i2 = T(await GerarCom(x => x.PortalLinhas = linhas2), "index.html");
                var lin2 = Gerador.LinhasPortal(await Entradas.LerSite());
                Ok(i2.Contains("pt-colunas m-1-1-1") && i2.IndexOf("Notícias da Igreja") < i2.IndexOf("🗓 Agenda") && i2.IndexOf("🗓 Agenda") < i2.IndexOf("Próximas celebrações"), "estúdio F2: linha de 3 colunas (Notícias | Agenda | Celebrações)");
                Ok(i2.Contains("rede-todas") && !i2.Contains("pt-rede rede-youtube") && !i2.Contains("pt-manchetes") && lin2.SelectMany(l => l.Colunas).SelectMany(c => c).Count(b => b.Id == "noticias") == 1, "estúdio F2: redes misturadas numa faixa; manchetes fora da página; bloco repetido sai");
                Ok(i2.Contains("<h2 class=\"pt-faixa\">Programe-se</h2>") && i2.Contains("pt-cartazes pt-deslizar") && lin2[2].Colunas[0][0].Qtd == 12, "estúdio F2: título trocado, faixa que desliza e quantidade limitada ao máximo");
                Ok(!i2.Contains("id=\"campanhas\"") && i2.Contains("<div class=\"pt-so-pc\"><section class=\"pt-caixa padroeiro\">"), "estúdio F2: campanha que passou da data some; padroeiro só no computador");
                Ok(i2.Contains($"<div class=\"pt-quando\" data-mostrar-de=\"{amanha}\" hidden>") && i2.Contains("dataset.mostrarDe"), "estúdio F2: pastorais só a partir de amanhã (escondido, o navegador mostra no dia)");
                Ok(lin2[2].Colunas.Count == 2 && lin2[2].Colunas[1].Any(b => b.Id == "comunidades") && lin2[3].Molde == "1" && lin2[3].Colunas[0].Count == 0, "estúdio F2: coluna a mais vai para a última; molde e bloco inventados saem");
                Ok(!i2.Contains("data-bloco="), "estúdio F2: o site publicado não leva as marcas do estúdio");
                await Gerador.Previa(null, await Entradas.LerSite());
                var pv = File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "index.html"));
                Ok(pv.Contains("data-bloco=\"eventos\"") && pv.Contains("estudio:'bloco'") && pv.Contains("data-mostrar-de") && !pv.Contains($"data-mostrar-de=\"{amanha}\" hidden>"), "estúdio F2: a prévia marca os blocos para clicar e mostra o que ainda vai aparecer");
                Ok(!T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("data-bloco="), "estúdio F2: depois da prévia, o site continua sem as marcas");
                File.WriteAllText(Path.Combine(saida, "estudio-f2.html"), i2); File.WriteAllText(Path.Combine(saida, "estudio-f2-previa.html"), pv);
                await GerarCom(x => x.PortalLinhas = new List<LinhaPortal>());
                await Gerador.Previa(null, await Entradas.LerSite());
                File.Copy(Path.Combine(Gerador.PastaPrevia, "index.html"), Path.Combine(saida, "estudio-previa-fabrica.html"), true);

                // (24/12/2026) 🏠 Estúdio, fase 3: tempo litúrgico, aparência, blocos novos e "subir no celular"
                string TL(string d) => Gerador.TempoLiturgico(DateTime.ParseExact(d, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                Ok(TL("2026-11-28") == "comum" && TL("2026-11-29") == "advento" && TL("2026-12-24") == "advento" && TL("2026-12-25") == "natal" && TL("2027-01-10") == "natal" && TL("2027-01-11") == "comum"
                    && TL("2027-02-09") == "comum" && TL("2027-02-10") == "quaresma" && TL("2027-03-28") == "pascoa" && TL("2027-05-16") == "pascoa" && TL("2027-05-17") == "comum", "tempo litúrgico: Advento, Natal até o Batismo, Quaresma (Cinzas), Páscoa até Pentecostes");
                var areasAntes = (await Entradas.LerSite()).Areas.ToList();
                var ap = await GerarCom(x => x.Aparencia = new AparenciaCfg { CorApoio = "#123456", CorFundo = "azul", Cantos = 4, Largura = 5000, Sombra = "forte", FonteTexto = "moderna", Css = ".topo{color:red}</style><script>x</script>" });
                var tc = T(ap, "tema.css"); var apS = (await Entradas.LerSite()).Aparencia;
                Ok(tc.Contains("--ouro:#123456") && !tc.Contains("--papel:azul") && tc.Contains("border-radius:4px") && tc.Contains("max-width:1800px") && tc.Contains("--sombra:0 2px 6px") && tc.Contains("--serifa:\"Segoe UI\""), "aparência: tokens no tema.css (cor inválida sai, largura limitada)");
                Ok(tc.Contains(".topo{color:red}") && !tc.Contains("</style>") && tc.IndexOf("CSS avançado") > tc.IndexOf("border-radius") && apS.CorFundo == "" && apS.Largura == 1800, "aparência: CSS avançado por último e sem fechar a tag");
                await GerarCom(x => x.Aparencia = new AparenciaCfg());
                var amanha3 = DateTime.Today.AddDays(1).ToString("yyyy-MM-dd"); var ontem3 = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd");
                var novos = new List<LinhaPortal> { new LinhaPortal { Molde = "1-1", Colunas = {
                    new List<BlocoCfg> { new BlocoCfg { Id = "texto-a1", Titulo = "Aviso", Texto = "Olá **comunidade**" }, new BlocoCfg { Id = "banner-b1", Imagem = "embutido:brasao-paroquia.png", Link = "javascript:alert(1)" },
                        new BlocoCfg { Id = "botao-c1", Texto = "Inscreva-se", Link = "pastorais.html" }, new BlocoCfg { Id = "botao-c2", Texto = "Sem link", Link = "javascript:x" } },
                    new List<BlocoCfg> { new BlocoCfg { Id = "video-d1", Link = "https://youtu.be/dQw4w9WgXcQ", Celular = "topo" }, new BlocoCfg { Id = "contagem-e1", Titulo = "Festa", Data = amanha3 }, new BlocoCfg { Id = "contagem-e2", Data = ontem3 },
                        new BlocoCfg { Id = "texto-MAIUSC", Texto = "x" }, new BlocoCfg { Id = "padroeiro" } } } } };
                var i3 = T(await GerarCom(x => x.PortalLinhas = novos), "index.html");
                Ok(i3.Contains("pt-texto") && i3.Contains("<h2 class=\"pt-faixa\">Aviso</h2>") && i3.Contains("<strong>comunidade</strong>"), "bloco novo: texto livre com título e negrito");
                Ok(i3.Contains("class=\"pt-banner\"") && i3.Contains("img/brasao-paroquia.png") && !i3.Contains("javascript:"), "bloco novo: banner com a imagem (link perigoso cai)");
                Ok(i3.Contains("href=\"pastorais.html\">Inscreva-se</a>") && !i3.Contains("Sem link"), "bloco novo: botão (sem link válido não aparece)");
                Ok(i3.Contains("youtube-nocookie.com/embed/dQw4w9WgXcQ") && i3.Contains("class=\"portal cel-ordem\"") && i3.Contains("<div class=\"pt-cel-topo\"><section class=\"pt-secao pt-video\">"), "bloco novo: vídeo do YouTube, subindo no celular");
                Ok(i3.Contains("Faltam <b>1</b> dia") && i3.Contains($"data-alvo=\"{amanha3}\"") && !i3.Contains($"data-alvo=\"{ontem3}\"") && !i3.Contains("texto-MAIUSC"), "bloco novo: contagem regressiva (a que passou some; id inválido sai)");
                File.WriteAllText(Path.Combine(saida, "estudio-f3-novos.html"), i3);
                // fase 4: página montada com blocos, no menu
                var pagT = new List<PaginaLivre> { new PaginaLivre { Id = "catequese", Titulo = "Catequese", Resumo = "Para crianças e adultos", Linhas = { new LinhaPortal { Molde = "1", Colunas = { new List<BlocoCfg> { new BlocoCfg { Id = "texto-p1", Texto = "Inscrições abertas" }, new BlocoCfg { Id = "agenda" } } } } } },
                    new PaginaLivre { Id = "../fora", Titulo = "Inválida" }, new PaginaLivre { Id = "semtitulo", Titulo = " " } };
                var a4 = await GerarCom(x => { x.PortalLinhas = new List<LinhaPortal>(); x.Paginas = pagT; x.Areas = x.Areas.Prepend("pg-catequese").Append("pg-nao-existe").ToList(); });
                var s4 = await Entradas.LerSite();
                Ok(s4.Paginas.Count == 1 && s4.Areas[0] == "pg-catequese" && !s4.Areas.Contains("pg-nao-existe"), "página nova: id inválido e sem título saem; no menu como pg-catequese");
                Ok(a4.ContainsKey("pagina-catequese.html") && T(a4, "pagina-catequese.html").Contains("<h1>Catequese</h1>") && T(a4, "pagina-catequese.html").Contains("Inscrições abertas") && T(a4, "pagina-catequese.html").Contains("🗓 Agenda")
                    && T(a4, "index.html").Contains("<a href=\"pagina-catequese.html\">Catequese</a>") && T(a4, "pagina-catequese.html").Contains("<a href=\"pagina-catequese.html\" aria-current=\"page\">Catequese</a>"), "página nova: gerada com os blocos e no menu (marcada quando aberta)");
                Ok(await Gerador.Previa(null, s4, "catequese") == "pagina-catequese.html" && File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "pagina-catequese.html")).Contains("data-bloco=\"texto-p1\""), "página nova: prévia da própria página, com os blocos marcados");
                File.Copy(Path.Combine(Gerador.PastaPrevia, "pagina-catequese.html"), Path.Combine(saida, "estudio-pagina-previa.html"), true);
                // layouts por época
                var md = DateTime.Today.ToString("MM-dd");
                LinhaPortal Um(string id, string txt) => new LinhaPortal { Molde = "1", Colunas = { new List<BlocoCfg> { new BlocoCfg { Id = id, Texto = txt } } } };
                var eps = new List<EpocaPortal> { new EpocaPortal { Id = "festa", Nome = "Festa", De = md, Ate = md, Linhas = { Um("texto-f1", "Hoje é dia de festa") } },
                    new EpocaPortal { Id = "natal", Nome = "Natal", Tempo = "natal", Linhas = { Um("texto-n1", "Feliz Natal a todos") } },
                    new EpocaPortal { Id = "virada", Nome = "Virada", De = "12-31", Ate = "01-02", Ligada = false, Linhas = { Um("texto-v1", "x") } } };
                var a5 = await GerarCom(x => x.Epocas = eps); var s5 = await Entradas.LerSite();
                Ok(T(a5, "index.html").Contains("Hoje é dia de festa") && !T(a5, "index.html").Contains("Feliz Natal"), "época: o layout da época que vale hoje (pelas datas) entra no lugar do normal");
                Ok(Gerador.EpocaDaVez(s5, new DateTime(2026, 12, 26))?.Id == "natal" && Gerador.EpocaDaVez(s5, new DateTime(2027, 1, 1))?.Id == "natal" && Gerador.EpocaDaVez(s5, new DateTime(2027, 6, 1)) == null, "época: pelo tempo litúrgico; desligada não vale");
                s5.Epocas[2].Ligada = true; s5.Epocas[1].Ligada = false; Ok(Gerador.EpocaDaVez(s5, new DateTime(2027, 1, 1))?.Id == "virada" && Gerador.EpocaDaVez(s5, new DateTime(2026, 12, 31))?.Id == "virada", "época: datas que viram o ano (31/12 a 02/01)");
                await Gerador.Previa(null, s5, null, "natal"); var pvN = File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "index.html"));
                await Gerador.Previa(null, s5, null, ""); var pvZ = File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "index.html"));
                Ok(pvN.Contains("Feliz Natal") && !pvZ.Contains("dia de festa") && !pvZ.Contains("Feliz Natal") && T(await Gerador.Gerar(s5, (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("dia de festa"), "época: a prévia mostra a época escolhida (ou a normal) sem mudar o site");
                // papéis: o designer mexe no layout, mas não nos dados do site nem nas áreas ligadas
                Ok(await Equipe.Salvar("dani", "Dani (designer)", "designer", "senha-inicial-2", true) == null, "designer criado");
                Ok(await Equipe.Entrar("dani", "senha-inicial-2") == null && Equipe.Logado.Designer && !Equipe.Logado.Admin && !Equipe.Logado.PodePublicar, "designer entra (sem publicar)");
                var sd = await Entradas.LerSite(); var nome0 = sd.Paroquia; sd.Paroquia = "Mudou"; sd.Epocas = new List<EpocaPortal>(); sd.Areas = sd.Areas.Where(a => a != "pg-catequese").Append("pg-catequese").Append("sacramentos").ToList();
                string erroD = null; try { await Entradas.SalvarSite(sd); } catch (Exception ex) { erroD = ex.Message; }
                Ok(erroD != null && erroD.Contains("administrador"), "designer não salva os dados do site");
                await Entradas.SalvarEstudio(sd, "tirou as épocas");
                var sd2 = await Entradas.LerSite(); var hist = await Entradas.HistoricoEstudio();
                Ok(sd2.Paroquia == nome0 && sd2.Epocas.Count == 0 && sd2.Areas.Last() == "pg-catequese" && sd2.Areas.Contains("sacramentos") == areasAntes.Contains("sacramentos"), "designer salva só o Estúdio (o nome da paróquia e as áreas ligadas não mudam)");
                Ok(hist.Count >= 1 && hist[0].Resumo == "tirou as épocas" && hist[0].Quem.StartsWith("Dani") && hist[0].Antes.Epocas.Count == 3, "histórico: o estado anterior fica guardado para desfazer");
                Ok(await Equipe.Entrar("marcio", "senha-de-teste-1") == null, "admin volta");
                // (24/12/2026) 📰 matéria da paróquia: manchete por alguns dias (na frente das redes), página própria e Livro Tombo
                var hoje6 = DateTime.Today.ToString("yyyy-MM-dd"); var antes10 = DateTime.Today.AddDays(-10).ToString("yyyy-MM-dd");
                var linM = new List<LinhaPortal> { new LinhaPortal { Molde = "2-1", Colunas = {
                    new List<BlocoCfg> { new BlocoCfg { Id = "manchetes" }, new BlocoCfg { Id = "materia-m1", Titulo = "Natal na Matriz", Texto = "A Missa **foi linda**.\n\nObrigado a todos.", Data = hoje6, Manchete = true, Dias = 3, Imagem = "embutido:brasao-paroquia.png", Livro = true } },
                    new List<BlocoCfg> { new BlocoCfg { Id = "materia-m2", Titulo = "Festa antiga", Texto = "Já passou", Data = antes10, Manchete = true, Dias = 3 }, new BlocoCfg { Id = "materia-m3", Titulo = "Bazar da paróquia", Texto = "Sábado no salão", Data = hoje6, Dias = 99 } } } } };
                var sm = await Entradas.LerSite(); sm.PortalLinhas = linM; sm.Epocas = new List<EpocaPortal>();
                var nLivro = await Entradas.SalvarEstudio(sm, "matérias");
                var smS = await Entradas.LerSite(); var m1 = smS.PortalLinhas[0].Colunas[0][1]; var m3 = smS.PortalLinhas[0].Colunas[1][1];
                var rasM = (await Entradas.Todas()).ras.Where(e => e.Titulo == "Natal na Matriz").ToList();
                Ok(nLivro == 1 && m1.Registro != "" && rasM.Count == 1 && rasM[0].Id == m1.Registro && rasM[0].Estado == "revisao" && rasM[0].Fotos.Count == 1 && rasM[0].Data == hoje6 && rasM[0].Texto.Contains("foi linda"), "matéria: \"Gravar no Livro Tombo\" vira um registro com a imagem, na revisão");
                Ok(m3.Dias == 60 && m1.Dias == 3 && !m3.Manchete, "matéria: dias limitados (1 a 60)");
                Ok(await Entradas.SalvarEstudio(await Entradas.LerSite(), "de novo") == 0 && (await Entradas.Todas()).ras.Count(e => e.Titulo == "Natal na Matriz") == 1, "matéria: salvar de novo não grava outra vez no Livro Tombo");
                var aM = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao); var iM = T(aM, "index.html");
                var secM = iM.Substring(iM.IndexOf("<section class=\"pt-manchetes\">")); secM = secM.Substring(0, secM.IndexOf("</section>"));
                // (os dados de teste têm uma Missa no ar: ela fica na frente de tudo e a matéria vem logo depois, antes das redes)
                var noArM = secM.Contains("pt-noar"); var depoisM = noArM ? secM.Substring(secM.IndexOf("<div class=\"pt-lado\">") + 21) : secM.Substring(30);
                Ok(depoisM.StartsWith($"<a class=\"pt-card {(noArM ? "pt-medio" : "pt-grande")} pt-materia\" href=\"materia-m1.html\">") && secM.Contains("img/brasao-paroquia.png") && !secM.Contains("materia-m2") && !secM.Contains("materia-m3"), "matéria: manchete no lugar da postagem mais nova das redes (a vencida não entra; a Missa no ar continua na frente)");
                Ok(!iM.Contains("pt-materia-caixa\"><a class=\"pt-materia-img\" href=\"materia-m1.html\"") && iM.Contains("href=\"materia-m2.html\">Festa antiga</a>") && iM.Contains("href=\"materia-m3.html\">Bazar da paróquia</a>") && iM.Contains("Ler a matéria →"), "matéria: na manchete sai do lugar dela; as outras ficam como cartão");
                Ok(aM.ContainsKey("materia-m1.html") && T(aM, "materia-m1.html").Contains("<h1>Natal na Matriz</h1>") && T(aM, "materia-m1.html").Contains("<strong>foi linda</strong>") && T(aM, "materia-m1.html").Contains("class=\"materia-img\"") && aM.ContainsKey("materia-m3.html"), "matéria: página própria com a imagem e o texto");
                Ok(Gerador.ChaveManchetes(await Entradas.LerSite()) == "materia-m1", "matéria: a chave das manchetes de hoje (para atualizar sozinho quando muda)");
                await Gerador.Previa(null, await Entradas.LerSite()); var pvM = File.ReadAllText(Path.Combine(Gerador.PastaPrevia, "index.html"));
                Ok(pvM.Contains("<span class=\"est-bloco\" data-bloco=\"materia-m1\"><a class=\"pt-card pt-") && pvM.Contains("pt-materia\" href=\"materia-m1.html\""), "matéria: na prévia, clicar na manchete escolhe a matéria");
                // duas matérias: a mais nova grande, a outra ao lado, e só uma postagem das redes sobra ao lado
                var sm2 = await Entradas.LerSite(); sm2.PortalLinhas[0].Colunas[1][0].Data = DateTime.Today.AddDays(-1).ToString("yyyy-MM-dd"); await Entradas.SalvarEstudio(sm2, "duas");
                var iM2 = T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html");
                var sec2 = iM2.Substring(iM2.IndexOf("<section class=\"pt-manchetes\">")); sec2 = sec2.Substring(0, sec2.IndexOf("</section>"));
                var lado2 = sec2.Substring(sec2.IndexOf("<div class=\"pt-lado\">"));
                var i1 = sec2.IndexOf("href=\"materia-m1.html\""); var i2m = sec2.IndexOf("href=\"materia-m2.html\""); var iRede = sec2.IndexOf("rede-");
                Ok(i1 > 0 && i2m > i1 && (iRede < 0 || iRede > i2m) && System.Text.RegularExpressions.Regex.Matches(lado2, "class=\"pt-card pt-medio").Count <= 3, "matéria: as manuais vão primeiro (a mais nova antes), as redes ficam para trás");
                File.WriteAllText(Path.Combine(saida, "estudio-materia.html"), iM2); File.WriteAllText(Path.Combine(saida, "materia-m1.html"), T(aM, "materia-m1.html"));
                await Entradas.ExcluirRascunho(m1.Registro);
                // tudo de volta: sem nada do Estúdio, o portal de fábrica de novo
                Ok(T(await GerarCom(x => { x.PortalLinhas = new List<LinhaPortal>(); x.Paginas = new List<PaginaLivre>(); x.Epocas = new List<EpocaPortal>(); x.Aparencia = new AparenciaCfg(); x.Areas = areasAntes; }), "index.html") == fabrica, "estúdio F3/F4: sem nada guardado, o portal de fábrica continua igual");
                s = await Entradas.LerSite(); s.Layout = "blocos"; await Entradas.SalvarSite(s);
                Ok(!T(await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao), "index.html").Contains("class=\"portal\""), "layout em blocos continua possível");
                foreach (var v in new[] { "PRESS_REDES_TESTE", "PRESS_AGENDA_TESTE", "PRESS_CAMPANHAS_TESTE", "PRESS_NOTICIAS_TESTE", "PRESS_PASTORAIS_TESTE" }) Environment.SetEnvironmentVariable(v, null);
            }

            // (30/12/2026) 🧭 tipos de site, fase 1: Pessoal e Projeto não falam de paróquia
            {
                string T(Dictionary<string, byte[]> a, string k) => a.TryGetValue(k, out var b) ? System.Net.WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(b)) : "";
                var guardado = System.Text.Json.JsonSerializer.Serialize(await Entradas.LerSite());
                async Task<Dictionary<string, byte[]>> ComTipo(string tipo, Action<SiteCfg> mais = null)
                {
                    var x = await Entradas.LerSite(); x.Tipo = tipo; x.Secoes = new List<SecaoSite>(); x.Logo = ""; x.Logo2 = ""; mais?.Invoke(x);
                    await Entradas.SalvarSite(x);
                    return await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
                }
                var aP = await ComTipo("pessoal", x => { x.Sobre = "Eu sou **eu**."; x.Apresentacao = ""; x.Modelo = "paroquia"; x.FundoLiturgico = true; x.Contato = "eu@exemplo.org"; });
                var sP = await Entradas.LerSite();
                Ok(sP.Tipo == "pessoal" && sP.Modelo == "livro" && !sP.FundoLiturgico && !sP.ModeloParoquia, "tipo pessoal: grava como Diário (sem áreas de paróquia nem liturgia)");
                var iP = T(aP, "index.html"); var tudoP = string.Join("\n", aP.Where(k => k.Key.EndsWith(".html")).Select(k => System.Net.WebUtility.HtmlDecode(System.Text.Encoding.UTF8.GetString(k.Value))));
                Ok(!tudoP.Contains("Livro Tombo") && !tudoP.Contains("✠") && !tudoP.Contains("liturgia.js") && !tudoP.Contains("paroquial"), "tipo pessoal: nenhuma página fala de Livro Tombo, cruz, liturgia ou secretaria paroquial");
                Ok(T(aP, "secoes.html").Contains("<h1>Categorias</h1>") && T(aP, "secoes.html").Contains("Dia a dia") && T(aP, "secoes.html").Contains("Viagens") && iP.Contains(">Sobre mim</a>"), "tipo pessoal: categorias de fábrica e menu com Sobre mim");
                Ok(T(aP, "sobre.html").Contains("<h1>Sobre mim</h1>") && T(aP, "sobre.html").Contains("<strong>eu</strong>") && T(aP, "sobre.html").Contains("eu@exemplo.org"), "tipo pessoal: página Sobre mim com o texto e o contato");
                var aJ = await ComTipo("projeto", x => x.Sobre = "Um programa livre.");
                Ok(T(aJ, "secoes.html").Contains("Lançamentos") && T(aJ, "secoes.html").Contains("Bastidores") && T(aJ, "sobre.html").Contains("<h1>Sobre o projeto</h1>") && T(aJ, "linha-do-tempo.html").Contains("A história do projeto"), "tipo projeto: categorias, Sobre o projeto e linha do tempo do projeto");
                // fase 2: a página inicial dos tipos novos é montada com blocos
                Ok(iP.Contains("pt-sobre-capa") && iP.Contains("<h1>") && aP.ContainsKey("diario.html") && iP.Contains("href=\"diario.html\">Diário</a>") && !iP.Contains("pt-manchetes")
                    && (sP.Tipo == "pessoal") && T(aP, "diario.html").Contains("<h1>Diário</h1>"), "fase 2 pessoal: início com 👤 Sobre mim em capa, o Diário numa página própria e no menu");
                var pubN = (await Entradas.Todas()).pub.Count;
                Ok(pubN == 0 || iP.Contains("pt-blog"), "fase 2 pessoal: 📝 Blog com os posts mais novos");
                var linP = new List<LinhaPortal> { new LinhaPortal { Molde = "1-1", Colunas = {
                    new List<BlocoCfg> { new BlocoCfg { Id = "sobre", Variante = "caixa" }, new BlocoCfg { Id = "redes" }, new BlocoCfg { Id = "produto-x1", Titulo = "Não pode", Link = "https://github.com/a/b" } },
                    new List<BlocoCfg> { new BlocoCfg { Id = "contato" }, new BlocoCfg { Id = "texto-t1", Texto = "Olá **mundo**" } } } } };
                var iP2 = T(await ComTipo("pessoal", x => { x.PortalLinhas = linP; x.Contato = "eu@exemplo.org"; }), "index.html");
                Ok(iP2.Contains("pt-sobre pt-caixa") || iP2.Contains("pt-caixa pt-sobre"), "fase 2: 👤 Sobre mim numa caixa");
                Ok(iP2.Contains("mailto:eu@exemplo.org") && iP2.Contains("<strong>mundo</strong>") && !iP2.Contains("Não pode") && !iP2.Contains("Nas redes"), "fase 2: ✉ Contato e ✍ Texto entram; 📦 (só Projeto) e as redes da paróquia não");
                var linJ = new List<LinhaPortal> { new LinhaPortal { Molde = "1", Colunas = {
                    new List<BlocoCfg> { new BlocoCfg { Id = "produto-p1", Titulo = "MiguelAngelus", Texto = "Telão da missa", Link = "https://github.com/dono/miguelangelus" },
                                         new BlocoCfg { Id = "produto-p2", Titulo = "Outro", Link = "https://exemplo.org/x" },
                                         new BlocoCfg { Id = "parceiros-q1", Texto = "Paróquia A | https://a.org\nEstúdio B\nRuim | javascript:alert(1)" } } } } };
                var iJ2 = T(await ComTipo("projeto", x => x.PortalLinhas = linJ), "index.html");
                Ok(iJ2.Contains("data-repo=\"dono/miguelangelus\"") && iJ2.Contains("https://github.com/dono/miguelangelus/releases/latest") && iJ2.Contains("api.github.com/repos/") && iJ2.Contains("Conhecer →"), "fase 2 projeto: 📦 com GitHub baixa a última versão; outro link vira Conhecer");
                Ok(iJ2.Contains("href=\"https://a.org\"") && iJ2.Contains("<li>Estúdio B</li>") && !iJ2.Contains("javascript:") && iJ2.Contains("<li>Ruim</li>"), "fase 2 projeto: 🤝 parceiros com link seguro");
                var cP = Gerador.BlocosDe(new SiteCfg { Tipo = "pessoal" }); var cJ = Gerador.NovosDe(new SiteCfg { Tipo = "projeto" }); var cPar = Gerador.NovosDe(new SiteCfg());
                Ok(cP.Any(b => b.id == "blog" && b.nome.Contains("Blog")) && cP.Any(b => b.id == "redes" && b.nome == "📱 Nas redes" && b.zona == "") && cJ.Any(n => n.id == "produto") && !cJ.Any(n => n.id == "materia") && cPar.Any(n => n.id == "materia") && !cPar.Any(n => n.id == "produto"),
                    "fase 2: o catálogo do Estúdio é o do tipo (paróquia sem 📦, tipos novos sem 📰 matéria)");
                // fase 3: 📱 Nas redes pela vitrine de uma conta do Clara Mídias (nunca a nuvem da paróquia)
                {
                    const string codV = "1AbCdEfGhIjKlMnOpQrStUvWxYz_-0123";
                    Ok(TiposSite.CodigoVitrine("https://drive.google.com/file/d/" + codV + "/view?usp=sharing") == codV && TiposSite.CodigoVitrine("https://drive.usercontent.google.com/download?id=" + codV) == codV
                        && TiposSite.CodigoVitrine(" " + codV + " ") == codV && TiposSite.CodigoVitrine("curto") == "" && TiposSite.CodigoVitrine("<script>alert(1)</script>xxxxxxxxxxxxxxxxxxxxxxx") == "", "fase 3: código da vitrine aceita o código ou o link do Drive e recusa o resto");
                    var vdir = Path.Combine(Program.PastaDados, "teste-vitrine"); Directory.CreateDirectory(vdir);
                    var capa = Path.Combine(vdir, "capa.png");
                    using (var bmp = new System.Drawing.Bitmap(640, 360)) { using (var g = System.Drawing.Graphics.FromImage(bmp)) g.Clear(System.Drawing.Color.SteelBlue); bmp.Save(capa, System.Drawing.Imaging.ImageFormat.Png); }
                    void Vitrine(string texto) => File.WriteAllText(Path.Combine(vdir, codV + ".json"), texto);
                    Vitrine(System.Text.Json.JsonSerializer.Serialize(new { gerado = DateTime.Now, lista = new object[] {
                        new { rede = "youtube", id = "vlogABC1234", tipo = "video", data = "2026-12-29T18:00", titulo = "Meu vlog da semana", link = "https://www.youtube.com/watch?v=vlogABC1234", capa },
                        new { rede = "instagram", id = "9911", tipo = "foto", data = "2026-12-28T10:00", titulo = "Pôr do sol na praia", link = "https://www.instagram.com/p/abc/", capa = "" } } }));
                    Environment.SetEnvironmentVariable("PRESS_VITRINE_PASTA", vdir);
                    var linR = new List<LinhaPortal> { new LinhaPortal { Molde = "1", Colunas = { new List<BlocoCfg> { new BlocoCfg { Id = "redes" }, new BlocoCfg { Id = "videos" } } } } };
                    var semCod = T(await ComTipo("pessoal", x => { x.PortalLinhas = linR; x.VitrineMidias = ""; x.Paroquia = "Marina Souza"; }), "index.html");
                    Ok(!semCod.Contains("nas redes") && !semCod.Contains("redes/"), "fase 3: sem código da vitrine o site pessoal não mostra redes (nem as da paróquia guardadas na redação)");
                    Redes.Esquecer();
                    Ok(await Redes.Varrer(null, true, codV) && (await Redes.Ler()).Count == 2 && (await Redes.Ler()).Any(p => p.Rede == "youtube" && p.Capa != ""), "fase 3: a varredura lê a vitrine pelo código e guarda as capas");
                    Ok(!await Redes.Varrer(null, false, codV) && Redes.UltimoErro == "", "fase 3: vitrine sem mudança não grava nada");
                    var comCod = await ComTipo("pessoal", x => { x.PortalLinhas = linR; x.VitrineMidias = "https://drive.google.com/file/d/" + codV + "/view"; x.Paroquia = "Marina Souza"; });
                    var iR = T(comCod, "index.html");
                    Ok((await Entradas.LerSite()).VitrineMidias == codV && iR.Contains("📱 Marina Souza nas redes") && iR.Contains("Pôr do sol na praia") && !iR.Contains("Nas redes da paróquia") && !iR.Contains("redes.html") && !comCod.ContainsKey("redes.html"), "fase 3: 📱 Nas redes com o nome do site e as postagens da vitrine");
                    Ok(iR.Contains("href=\"https://www.youtube.com/watch?v=vlogABC1234\"") && iR.Contains("pt-video-card") && comCod.Keys.Any(k => k.StartsWith("redes/youtube-vlogABC1234")), "fase 3: o 🎬 Vlog junta os vídeos do YouTube da vitrine (com a capa guardada)");
                    Ok(!await Redes.Varrer(null, true, "codigo-errado!") && Redes.UltimoErro.Contains("código da vitrine"), "fase 3: código errado avisa e não trava");
                    Vitrine("<!DOCTYPE html><html>login</html>");
                    Ok(!await Redes.Varrer(null, true, codV) && Redes.UltimoErro.Contains("não abriu") && (await Redes.Ler()).Count == 2, "fase 3: vitrine fechada (página do Google no lugar do arquivo) avisa e não apaga o que o site já tem");
                    Environment.SetEnvironmentVariable("PRESS_VITRINE_PASTA", null); Redes.Esquecer();
                }
                var xs = await Entradas.LerSite(); xs.Tipo = "inventado"; await Entradas.SalvarSite(xs);
                Ok((await Entradas.LerSite()).Tipo == "paroquia", "tipo desconhecido vira paróquia");
                var aV = await ComTipo("paroquia");
                Ok(T(aV, "secoes.html").Contains("<h1>Seções</h1>") && T(aV, "secoes.html").Contains("Origens e fundação"), "de volta a paróquia: as seções de fábrica voltam");
                await Entradas.SalvarSite(System.Text.Json.JsonSerializer.Deserialize<SiteCfg>(guardado));
            }

            Console.WriteLine(falhas == 0 ? "TUDO CERTO" : falhas + " FALHA(S)");
            return falhas == 0 ? 0 : 1;
        }

        // (23/12/2026) ClaraPress.exe --endereco <arquivo.txt>: troca só o "Endereco" do site.json da redação do site atual
        // (mexe no JSON como está, para não perder nada que a versão instalada guarde). Guarda a cópia de antes ao lado.
        public static async Task<int> AjustarEndereco(string arquivo)
        {
            try
            {
                if (Repos.ModoLocal) { Console.WriteLine("ERRO: só no site de verdade (sem PRESS_REPO_LOCAL)"); return 2; }
                var texto = File.ReadAllText(arquivo, System.Text.Encoding.UTF8).Replace("\r\n", "\n").Trim();
                if (texto.Length < 10) { Console.WriteLine("ERRO: endereço vazio"); return 2; }
                Console.WriteLine("site: " + Sites.Atual + " · redação: " + Repos.Redacao.Nome);
                var b = await Repos.Redacao.Ler("site.json");
                if (b == null) { Console.WriteLine("ERRO: a redação não tem site.json"); return 3; }
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(arquivo)), "site-antes.json"), b);
                var no = System.Text.Json.Nodes.JsonNode.Parse(b).AsObject();
                Console.WriteLine("Endereco antes: " + (no["Endereco"]?.GetValue<string>() ?? "(vazio)"));
                no["Endereco"] = texto;
                var novo = System.Text.Encoding.UTF8.GetBytes(no.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
                var mudou = await Repos.Redacao.Gravar(new Dictionary<string, byte[]> { ["site.json"] = novo }, "Endereço da Matriz", "Clara Press");
                var conf = System.Text.Json.Nodes.JsonNode.Parse(await Repos.Redacao.Ler("site.json"))["Endereco"]?.GetValue<string>();
                Console.WriteLine("gravado: " + mudou + " · conferido: " + (conf == texto));
                Console.WriteLine("Endereco agora: " + conf);
                Console.WriteLine("FIM 0");
                return conf == texto ? 0 : 4;
            }
            catch (Exception e) { Console.WriteLine("ERRO: " + e.Message); Console.WriteLine("FIM 1"); return 1; }
        }

        // (23/12/2026) teste com a nuvem DE VERDADE, só lendo: MiguelAngelusPress.exe --ler-nuvem <pasta de saída>
        // Lê do Drive da paróquia (pelo acesso da Secretaria/MiguelAngelus deste computador) o que os outros programas mandaram
        // e monta o site numa pasta. Nada é gravado no Drive nem publicado (só com PRESS_REPO_LOCAL).
        public static async Task<int> LerNuvem(string saida)
        {
            if (!Repos.ModoLocal) { Console.WriteLine("só roda com PRESS_REPO_LOCAL (nunca publica no site de verdade)"); return 2; }
            foreach (var v in new[] { "PRESS_REDES_TESTE", "PRESS_AGENDA_TESTE", "PRESS_AOVIVO_TESTE", "PRESS_INFANTIL_TESTE", "PRESS_TIRINHAS_TESTE", "PRESS_PASTORAIS_TESTE", "PRESS_CAMPANHAS_TESTE", "PRESS_NOTICIAS_TESTE" })
                // (24/12) PRESS_MANTER_TESTE=PRESS_TIRINHAS_TESTE,… mantém essas pastas de teste (prévia com dados reais + um item de mentira)
                if (!(Environment.GetEnvironmentVariable("PRESS_MANTER_TESTE") ?? "").Split(',').Contains(v)) Environment.SetEnvironmentVariable(v, null);
            if (await Equipe.Vazia()) await Equipe.CriarPrimeiroAdmin("teste", "Teste da nuvem", "ler-nuvem-" + Guid.NewGuid().ToString("N")[..12]);
            else Console.WriteLine("(usando a equipe que já está nesta pasta de teste)");
            var s = await Entradas.LerSite(); s.Modelo = "paroquia";
            s.Areas = Gerador.AreasPadrao; s.Inicio = Gerador.BlocosPadrao; s.PublicarSozinho = false;
            await Entradas.SalvarSite(s);
            var leituras = new (string nome, Func<Task<bool>> ler, Func<object> info)[]
            {
                ("Nas redes (Clara Mídias)", () => Redes.Varrer(Console.WriteLine, true), Redes.Info),
                ("Agenda (Secretaria)", () => AgendaSite.Varrer(Console.WriteLine, true), AgendaSite.Info),
                ("Pastorais (Secretaria)", () => PastoraisSite.Varrer(Console.WriteLine, true), PastoraisSite.Info),
                ("Ao vivo (Cast)", () => AoVivo.Varrer(Console.WriteLine, true), AoVivo.Info),
                ("Infantil (Studio → Mídias)", () => InfantilSite.Varrer(Console.WriteLine, true), InfantilSite.Info),
                ("Tirinhas (Studio)", () => TirinhasSite.Varrer(Console.WriteLine, true), TirinhasSite.Info),
                ("Campanhas (Secretaria)", () => CampanhasSite.Varrer(Console.WriteLine, true), CampanhasSite.Info),
                ("Notícias da Igreja", () => Noticias.Varrer(s.FontesNoticias, Console.WriteLine), Noticias.Info),
            };
            foreach (var (nome, ler, info) in leituras)
            {
                bool mudou; try { mudou = await ler(); } catch (Exception e) { Console.WriteLine($"## {nome}: ERRO {e.Message}"); continue; }
                Console.WriteLine($"## {nome}: {(mudou ? "trouxe" : "não trouxe")} · {System.Text.Json.JsonSerializer.Serialize(info())}");
            }
            Console.WriteLine($"   agenda: {(await AgendaSite.Ler()).Count} evento(s) · redes: {(await Redes.Ler()).Count} · ao vivo: {(await AoVivo.Ler()).Count} · infantil: {(await InfantilSite.Ler()).Count} · tirinhas: {(await TirinhasSite.Ler()).Count} · pastorais com página: {(await PastoraisSite.DoSite()).Count}");
            var a = await Gerador.Gerar(await Entradas.LerSite(), (await Entradas.Todas()).pub, Gerador.MidiaPadrao);
            foreach (var kv in a) { var f = Path.Combine(saida, kv.Key.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, kv.Value); }
            Console.WriteLine($"site montado em {saida}: {a.Count} arquivo(s); páginas: " + string.Join(", ", a.Keys.Where(k => k.EndsWith(".html") && !k.Contains('/')).OrderBy(k => k)));
            return 0;
        }

        static async Task SiteTeste()
        {
            var s = await Entradas.LerSite();
            s.Dominio = "https://Teste.Exemplo.org.br/";
            s.Endereco = "Rua Gregório de Castro Morais, 1058\nJardim Guanabara · Ilha do Governador\nRio de Janeiro – RJ"; s.Horarios = "(horários de exemplo do teste)\nDomingo: 8h e 10h30"; s.Apresentacao = "Bem-vindo ao **Livro Tombo** digital da Paróquia São José Operário.\n\nAqui contamos, aos poucos, a história da nossa comunidade e dos Missionários da Sagrada Família que a servem.";
            await Entradas.SalvarSite(s);
            Ok((await Entradas.LerSite()).Dominio == "teste.exemplo.org.br", "domínio normalizado");
        }
    }
}
