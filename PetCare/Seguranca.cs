using System.Security.Cryptography;
using System.Text;
using MySqlConnector;

namespace PetCare;

public static class Seguranca
{
    private const string SaltSenha = "petcare_2026_";

    public static string GerarHashSenha(string senha) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(SaltSenha + senha)))
               .ToLowerInvariant();

    public static bool ConferirSenha(string senhaInformada, string hashSalvo)
    {
        var hashInformado = GerarHashSenha(senhaInformada);
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hashSalvo),
            Encoding.UTF8.GetBytes(hashInformado));
    }

    public static string GerarToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    public static async Task<(string? Token, IResult? Erro)> ExigirTokenAsync(HttpContext ctx)
    {
        var header = ctx.Request.Headers.Authorization.ToString();
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return (null, ApiHelper.Erro(401, "Token não informado"));
        }

        var token = header["Bearer ".Length..].Trim();
        if (string.IsNullOrEmpty(token))
            return (null, ApiHelper.Erro(401, "Token não informado"));

        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            "SELECT id FROM tokens WHERE token = @token AND expira_em > NOW()", conn);
        cmd.Parameters.AddWithValue("@token", token);

        if (await cmd.ExecuteScalarAsync() is null)
            return (null, ApiHelper.Erro(401, "Token inválido ou expirado"));

        return (token, null);
    }
}