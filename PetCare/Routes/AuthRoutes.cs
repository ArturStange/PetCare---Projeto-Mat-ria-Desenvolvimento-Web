using MySqlConnector;
using PetCare.Models;

namespace PetCare.Routes;

public static class AuthRoutes
{
    public static void MapAuthRoutes(this RouteGroupBuilder api)
    {
        api.MapPost("/login", (Delegate) LoginAsync);
        api.MapPost("/logout", (Delegate) LogoutAsync);
    }

    private static async Task<IResult> LoginAsync(HttpContext ctx)
    {
        var (dados, erroJson) = await ApiHelper.LerJsonAsync<LoginInput>(ctx);
        if (erroJson is not null) return erroJson;

        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(dados!.Email)) erros.Add("E-mail é obrigatório");
        if (string.IsNullOrWhiteSpace(dados.Senha)) erros.Add("Senha é obrigatória");
        if (erros.Count > 0) return ApiHelper.ErroValidacao(erros);

        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            "SELECT id, senha_hash FROM usuarios WHERE email = @email", conn);
        cmd.Parameters.AddWithValue("@email", dados.Email!.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
            return ApiHelper.Erro(401, "E-mail ou senha inválidos");

        var usuarioId = reader.GetInt32("id");
        var hashSalvo = reader.GetString("senha_hash");
        await reader.CloseAsync();

        if (!Seguranca.ConferirSenha(dados.Senha!, hashSalvo))
            return ApiHelper.Erro(401, "E-mail ou senha inválidos");

        var token = Seguranca.GerarToken();
        var expiraEm = DateTime.Now.AddHours(2);

        await using var cmdToken = new MySqlCommand(
            "INSERT INTO tokens (usuario_id, token, expira_em) VALUES (@uid, @token, @expira)", conn);
        cmdToken.Parameters.AddWithValue("@uid", usuarioId);
        cmdToken.Parameters.AddWithValue("@token", token);
        cmdToken.Parameters.AddWithValue("@expira", expiraEm);
        await cmdToken.ExecuteNonQueryAsync();

        return Results.Ok(new
        {
            token,
            tipo = "Bearer",
            expira_em = expiraEm.ToString("yyyy-MM-dd HH:mm:ss")
        });
    }

    private static async Task<IResult> LogoutAsync(HttpContext ctx)
    {
        var (token, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand("DELETE FROM tokens WHERE token = @token", conn);
        cmd.Parameters.AddWithValue("@token", token);
        await cmd.ExecuteNonQueryAsync();

        return Results.NoContent();
    }
}