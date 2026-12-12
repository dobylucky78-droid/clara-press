// Teste automático (só com PRESS_REPO_LOCAL, nunca no GitHub de verdade):
//   MiguelAngelusPress.exe --teste <foto.jpg> <animacao.mp4>
// Percorre: criar admin, criar editor, escrever, mandar para revisão, devolver, aprovar e publicar, despublicar, prévia.
using System;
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

            Console.WriteLine(falhas == 0 ? "TUDO CERTO" : falhas + " FALHA(S)");
            return falhas == 0 ? 0 : 1;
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
