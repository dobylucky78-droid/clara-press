// A equipe (logins do Press), guardada no repositório privado "redação" em equipe.json — só o resumo da senha (PBKDF2), nunca a senha.
// Papéis: editor (escreve e manda para revisão), revisor (aprova e publica), admin (tudo + equipe, convites e ajustes do site).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace MiguelAngelusPress
{
    sealed class Pessoa
    {
        public string Usuario { get; set; } = "";
        public string Nome { get; set; } = "";
        public string Papel { get; set; } = "editor";   // editor (redator) | designer (layout, menu e aparência) | revisor | admin
        public string Sal { get; set; } = "";
        public string Resumo { get; set; } = "";
        public bool Ativo { get; set; } = true;
        public bool TrocarSenha { get; set; }
        public bool PodePublicar => Papel == "revisor" || Papel == "admin";
        public bool Admin => Papel == "admin";
        public bool Designer => Papel == "designer" || Papel == "admin";   // (24/12/2026) 🏠 Estúdio do site
    }

    static class Equipe
    {
        const string Arquivo = "equipe.json";
        public static Pessoa Logado;
        static readonly JsonSerializerOptions js = new JsonSerializerOptions { WriteIndented = true };

        public static async Task<List<Pessoa>> Ler()
        {
            var b = await Repos.Redacao.Ler(Arquivo);
            return b == null ? new List<Pessoa>() : JsonSerializer.Deserialize<List<Pessoa>>(b) ?? new List<Pessoa>();
        }
        static Task Gravar(List<Pessoa> l, string msg) =>
            Repos.Redacao.Gravar(new Dictionary<string, byte[]> { [Arquivo] = JsonSerializer.SerializeToUtf8Bytes(l, js) }, msg, Logado?.Nome ?? "Clara Press");

        static string Resumir(string senha, string sal) =>
            Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(senha, Convert.FromBase64String(sal), 200_000, HashAlgorithmName.SHA256, 32));
        static void PorSenha(Pessoa p, string senha)
        {
            p.Sal = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            p.Resumo = Resumir(senha, p.Sal);
        }
        public static string Normal(string u) => (u ?? "").Trim().ToLowerInvariant();
        public static string SenhaFraca(string s) => (s ?? "").Length < 8 ? "a senha precisa ter pelo menos 8 caracteres" : null;

        // primeiro uso: a equipe está vazia → quem entra cria o administrador
        public static async Task<bool> Vazia() => (await Ler()).Count == 0;
        public static async Task<string> CriarPrimeiroAdmin(string usuario, string nome, string senha)
        {
            var l = await Ler();
            if (l.Count > 0) return "a equipe já existe — entre com o seu usuário";
            if (SenhaFraca(senha) is string f) return f;
            var p = new Pessoa { Usuario = Normal(usuario), Nome = nome.Trim(), Papel = "admin" };
            if (p.Usuario == "" || p.Nome == "") return "preencha usuário e nome";
            PorSenha(p, senha); l.Add(p);
            Logado = p;
            await Gravar(l, "Equipe: administrador criado (" + p.Nome + ")");
            return null;
        }

        // Só para testar: com as pastas locais de teste (PRESS_REPO_LOCAL) e PRESS_TESTE_ENTRAR=usuario,
        // entra direto, sem senha. Nunca vale ligado ao GitHub/Drive de verdade.
        public static async Task EntrarTeste()
        {
            var u = Environment.GetEnvironmentVariable("PRESS_TESTE_ENTRAR");
            if (Logado != null || string.IsNullOrWhiteSpace(u) || !Repos.ModoLocal) return;
            var p = (await Ler()).FirstOrDefault(x => x.Usuario == Normal(u) && x.Ativo);
            if (p != null) { Logado = p; Registro.Info("entrou sem senha (modo de teste): " + p.Usuario); }
        }

        public static async Task<string> Entrar(string usuario, string senha)
        {
            var p = (await Ler()).FirstOrDefault(x => x.Usuario == Normal(usuario));
            if (p == null || !p.Ativo || p.Sal == "") return "usuário ou senha não conferem";
            var r = Resumir(senha ?? "", p.Sal);
            if (!CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(r), Convert.FromBase64String(p.Resumo))) return "usuário ou senha não conferem";
            Logado = p; Registro.Info("entrou: " + p.Usuario);
            return null;
        }

        public static async Task<string> TrocarMinhaSenha(string atual, string nova)
        {
            if (Logado == null) return "entre primeiro";
            if (SenhaFraca(nova) is string f) return f;
            var l = await Ler(); var p = l.FirstOrDefault(x => x.Usuario == Logado.Usuario);
            if (p == null) return "seu usuário não está mais na equipe";
            if (!p.TrocarSenha && Resumir(atual ?? "", p.Sal) != p.Resumo) return "a senha atual não confere";
            PorSenha(p, nova); p.TrocarSenha = false; Logado = p;
            await Gravar(l, "Equipe: " + p.Nome + " trocou a senha");
            return null;
        }

        // ---------------------------------------------------------------- administração
        public static async Task<string> Salvar(string usuario, string nome, string papel, string senhaInicial, bool ativo)
        {
            if (Logado?.Admin != true) return "só o administrador mexe na equipe";
            usuario = Normal(usuario);
            if (usuario == "" || string.IsNullOrWhiteSpace(nome)) return "preencha usuário e nome";
            if (!new[] { "editor", "designer", "revisor", "admin" }.Contains(papel)) papel = "editor";
            var l = await Ler(); var p = l.FirstOrDefault(x => x.Usuario == usuario);
            bool novo = p == null;
            if (novo)
            {
                if (SenhaFraca(senhaInicial) is string f) return f;
                p = new Pessoa { Usuario = usuario }; l.Add(p);
            }
            if (p.Usuario == Logado.Usuario && (papel != "admin" || !ativo)) return "você não pode tirar o seu próprio acesso de administrador";
            p.Nome = nome.Trim(); p.Papel = papel; p.Ativo = ativo;
            if (!string.IsNullOrEmpty(senhaInicial)) { if (SenhaFraca(senhaInicial) is string f2) return f2; PorSenha(p, senhaInicial); p.TrocarSenha = true; }
            await Gravar(l, "Equipe: " + (novo ? "entrou " : "alterado ") + p.Nome + " (" + p.Papel + (p.Ativo ? "" : ", desativado") + ")");
            return null;
        }
    }
}
