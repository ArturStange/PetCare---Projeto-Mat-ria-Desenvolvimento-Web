using MySqlConnector;
using PetCare.Models;

namespace PetCare.Routes;

public static class PetRoutes
{
    public static void MapPetRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/pets", ListarAsync);
        api.MapGet("/pets/{id:int}", BuscarPorIdAsync);
        api.MapPost("/pets", (Delegate) CriarAsync);
        api.MapPut("/pets/{id:int}", AtualizarAsync);
        api.MapDelete("/pets/{id:int}", ExcluirAsync);
    }

    private static async Task<IResult> ListarAsync(string? especie)
    {
        await using var conn = await Banco.AbrirConexaoAsync();

        var sql = @"SELECT p.id, p.nome, p.especie, p.raca, p.data_nascimento, p.peso_kg, p.tutor_id,
                           t.nome AS tutor_nome
                    FROM pets p
                    INNER JOIN tutores t ON t.id = p.tutor_id";

        if (!string.IsNullOrWhiteSpace(especie))
            sql += " WHERE p.especie = @especie";

        sql += " ORDER BY p.id";

        await using var cmd = new MySqlCommand(sql, conn);
        if (!string.IsNullOrWhiteSpace(especie))
            cmd.Parameters.AddWithValue("@especie", especie.Trim().ToLowerInvariant());

        await using var reader = await cmd.ExecuteReaderAsync();
        var pets = new List<object>();
        while (await reader.ReadAsync())
            pets.Add(MapearPetComTutor(reader));

        return Results.Ok(new { total = pets.Count, pets });
    }

    private static async Task<IResult> BuscarPorIdAsync(int id)
    {
        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            @"SELECT p.id, p.nome, p.especie, p.raca, p.data_nascimento, p.peso_kg, p.tutor_id,
                     t.nome AS tutor_nome
              FROM pets p
              INNER JOIN tutores t ON t.id = p.tutor_id
              WHERE p.id = @id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return ApiHelper.Erro(404, "Pet não encontrado");

        return Results.Ok(MapearPetComTutor(reader));
    }

    private static async Task<IResult> CriarAsync(HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        var (dados, erroJson) = await ApiHelper.LerJsonAsync<PetInput>(ctx);
        if (erroJson is not null) return erroJson;

        var erros = await Validador.ValidarPetAsync(dados!);
        if (erros.Count > 0) return ApiHelper.ErroValidacao(erros);

        var raca = string.IsNullOrWhiteSpace(dados!.Raca) ? null : dados.Raca.Trim();
        var especieNorm = dados.Especie!.Trim().ToLowerInvariant();

        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            @"INSERT INTO pets (nome, especie, raca, data_nascimento, peso_kg, tutor_id)
              VALUES (@nome, @especie, @raca, @nasc, @peso, @tutorId)", conn);
        cmd.Parameters.AddWithValue("@nome", dados.Nome!.Trim());
        cmd.Parameters.AddWithValue("@especie", especieNorm);
        cmd.Parameters.AddWithValue("@raca", (object?)raca ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@nasc", dados.DataNascimento);
        cmd.Parameters.AddWithValue("@peso", dados.PesoKg!.Value);
        cmd.Parameters.AddWithValue("@tutorId", dados.TutorId!.Value);
        await cmd.ExecuteNonQueryAsync();

        return Results.Json(new
        {
            id = cmd.LastInsertedId,
            nome = dados.Nome.Trim(),
            especie = especieNorm,
            raca,
            data_nascimento = dados.DataNascimento,
            peso_kg = dados.PesoKg.Value,
            tutor_id = dados.TutorId.Value
        }, statusCode: 201);
    }

    private static async Task<IResult> AtualizarAsync(int id, HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        var (dados, erroJson) = await ApiHelper.LerJsonAsync<PetInput>(ctx);
        if (erroJson is not null) return erroJson;

        await using var conn = await Banco.AbrirConexaoAsync();
        if (!await Banco.ExisteRegistroAsync(conn, "pets", id))
            return ApiHelper.Erro(404, "Pet não encontrado");

        var erros = await Validador.ValidarPetAsync(dados!);
        if (erros.Count > 0) return ApiHelper.ErroValidacao(erros);

        var raca = string.IsNullOrWhiteSpace(dados!.Raca) ? null : dados.Raca.Trim();
        var especieNorm = dados.Especie!.Trim().ToLowerInvariant();

        await using var cmd = new MySqlCommand(
            @"UPDATE pets
              SET nome = @nome, especie = @especie, raca = @raca,
                  data_nascimento = @nasc, peso_kg = @peso, tutor_id = @tutorId
              WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@nome", dados.Nome!.Trim());
        cmd.Parameters.AddWithValue("@especie", especieNorm);
        cmd.Parameters.AddWithValue("@raca", (object?)raca ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@nasc", dados.DataNascimento);
        cmd.Parameters.AddWithValue("@peso", dados.PesoKg!.Value);
        cmd.Parameters.AddWithValue("@tutorId", dados.TutorId!.Value);
        cmd.Parameters.AddWithValue("@id", id);
        await cmd.ExecuteNonQueryAsync();

        return Results.Ok(new
        {
            id,
            nome = dados.Nome.Trim(),
            especie = especieNorm,
            raca,
            data_nascimento = dados.DataNascimento,
            peso_kg = dados.PesoKg.Value,
            tutor_id = dados.TutorId.Value
        });
    }

    private static async Task<IResult> ExcluirAsync(int id, HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand("DELETE FROM pets WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        var linhas = await cmd.ExecuteNonQueryAsync();

        if (linhas == 0)
            return ApiHelper.Erro(404, "Pet não encontrado");

        return Results.NoContent();
    }

    public static object MapearPet(MySqlDataReader r) => new
    {
        id = r.GetInt32("id"),
        nome = r.GetString("nome"),
        especie = r.GetString("especie"),
        raca = r.IsDBNull(r.GetOrdinal("raca")) ? null : r.GetString("raca"),
        data_nascimento = r.GetDateTime("data_nascimento").ToString("yyyy-MM-dd"),
        peso_kg = r.GetDecimal("peso_kg"),
        tutor_id = r.GetInt32("tutor_id")
    };

    private static object MapearPetComTutor(MySqlDataReader r) => new
    {
        id = r.GetInt32("id"),
        nome = r.GetString("nome"),
        especie = r.GetString("especie"),
        raca = r.IsDBNull(r.GetOrdinal("raca")) ? null : r.GetString("raca"),
        data_nascimento = r.GetDateTime("data_nascimento").ToString("yyyy-MM-dd"),
        peso_kg = r.GetDecimal("peso_kg"),
        tutor_id = r.GetInt32("tutor_id"),
        tutor_nome = r.GetString("tutor_nome")
    };
}