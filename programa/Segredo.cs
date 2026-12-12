// A chave do GitHub deste computador (cifrada pelo Windows, só esta conta do Windows abre)
// e os convites (a chave + os repositórios, cifrados com um código que o administrador passa à parte).
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace MiguelAngelusPress
{
    static class Segredo
    {
        static string Arquivo => Path.Combine(Program.PastaSite, "chave.bin");
        public static bool TemToken => File.Exists(Arquivo);
        public static void GuardarToken(string token)
        {
            var b = ProtectedData.Protect(Encoding.UTF8.GetBytes(token.Trim()), Encoding.UTF8.GetBytes("ClaraPress"), DataProtectionScope.CurrentUser);
            Directory.CreateDirectory(Program.PastaSite); File.WriteAllBytes(Arquivo, b);
        }
        public static string LerToken()
        {
            if (!TemToken) return "";
            try { return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(Arquivo), Encoding.UTF8.GetBytes("ClaraPress"), DataProtectionScope.CurrentUser)); }
            catch (Exception e) { Registro.Erro("abrir a chave", e); return ""; }
        }
        public static void ApagarToken() { try { File.Delete(Arquivo); } catch { } }

        // ---------------------------------------------------------------- convites
        sealed class Pacote { public string Dono { get; set; } public string Redacao { get; set; } public string Site { get; set; } public string Token { get; set; } public string Nome { get; set; }
            public string Nuvem { get; set; } public string DrivePasta { get; set; } public string GCliente { get; set; } public string GSegredo { get; set; } public string GRefresh { get; set; } }
        public sealed record Convite(string dono, string redacao, string site, string token, string nome, string nuvem, string drivePasta, string gCliente, string gSegredo, string gRefresh);
        const string Letras = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";   // sem 0/O, 1/I
        public static string NovoCodigo()
        {
            var b = RandomNumberGenerator.GetBytes(8); var s = new StringBuilder();
            for (int i = 0; i < 8; i++) { if (i == 4) s.Append('-'); s.Append(Letras[b[i] % Letras.Length]); }
            return s.ToString();
        }
        static byte[] Chave(string codigo, byte[] sal) =>
            Rfc2898DeriveBytes.Pbkdf2(codigo.Trim().ToUpperInvariant().Replace(" ", ""), sal, 300_000, HashAlgorithmName.SHA256, 32);

        public static string CriarConvite(string dono, string redacao, string site, string token, string codigo, string nome, GoogleConta conta = null, string drivePasta = null)
        {
            var p = new Pacote { Dono = dono, Redacao = redacao, Site = site, Token = token.Trim(), Nome = nome, Nuvem = "github" };
            if (conta != null && conta.Conectada && !string.IsNullOrEmpty(drivePasta)) { p.Nuvem = "drive"; p.DrivePasta = drivePasta; p.GCliente = conta.Cliente; p.GSegredo = conta.Segredo; p.GRefresh = conta.Refresh; }
            var dados = JsonSerializer.SerializeToUtf8Bytes(p);
            var sal = RandomNumberGenerator.GetBytes(16); var nonce = RandomNumberGenerator.GetBytes(12);
            var cif = new byte[dados.Length]; var tag = new byte[16];
            using (var g = new AesGcm(Chave(codigo, sal), 16)) g.Encrypt(nonce, dados, cif, tag);
            var tudo = new byte[16 + 12 + 16 + cif.Length];
            Buffer.BlockCopy(sal, 0, tudo, 0, 16); Buffer.BlockCopy(nonce, 0, tudo, 16, 12); Buffer.BlockCopy(tag, 0, tudo, 28, 16); Buffer.BlockCopy(cif, 0, tudo, 44, cif.Length);
            return "PRESS1:" + Convert.ToBase64String(tudo);
        }

        // devolve null se o código não abre o convite
        public static Convite AbrirConvite(string convite, string codigo)
        {
            try
            {
                convite = convite.Trim().Replace("\r", "").Replace("\n", "").Replace(" ", "");
                if (!convite.StartsWith("PRESS1:")) return null;
                var tudo = Convert.FromBase64String(convite.Substring(7));
                var sal = tudo[..16]; var nonce = tudo[16..28]; var tag = tudo[28..44]; var cif = tudo[44..];
                var dados = new byte[cif.Length];
                using (var g = new AesGcm(Chave(codigo, sal), 16)) g.Decrypt(nonce, cif, tag, dados);
                var p = JsonSerializer.Deserialize<Pacote>(dados);
                return new Convite(p.Dono, p.Redacao, p.Site, p.Token, p.Nome ?? p.Site, p.Nuvem ?? "github", p.DrivePasta, p.GCliente, p.GSegredo, p.GRefresh);
            }
            catch { return null; }
        }
    }
}
