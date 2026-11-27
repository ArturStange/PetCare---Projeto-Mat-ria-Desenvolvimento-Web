using MySqlConnector;
using PetCare.Models;

namespace PetCare.Routes;

public static class TutorRoutes
{
    public static void MapTutorRoutes(this RouteGroupBuilder api)
    {
        api.MapGet("/tutores", ListarAsync);
        api.MapGet("/tutores/{id:int}", BuscarPorIdAsync);
        api.MapGet("/tutores/{id:int}/pets", ListarPetsDoTutorAsync);
        api.MapPost("/tutores", (Delegate) CriarAsync);
        api.MapPut("/tutores/{id:int}", AtualizarAsync);
        api.MapDelete("/tutores/{id:int}", ExcluirAsync);
    }

    private static async Task<IResult> ListarAsync()
    {
        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            "SELECT id, nome, telefone, email FROM tutores ORDER BY id", conn);
        await using var reader = await cmd.ExecuteReaderAsync();

        var tutores = new List<object>();
        while (await reader.ReadAsync())
        {
            tutores.Add(new
            {
                id = reader.GetInt32("id"),
                nome = reader.GetString("nome"),
                telefone = reader.GetString("telefone"),
                email = reader.GetString("email")
            });
        }

        return Results.Ok(new { total = tutores.Count, tutores });
    }

    private static async Task<IResult> BuscarPorIdAsync(int id)
    {
        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmd = new MySqlCommand(
            "SELECT id, nome, telefone, email FROM tutores WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        await using var reader = await cmd.ExecuteReaderAsync();

        if (!await reader.ReadAsync())
            return ApiHelper.Erro(404, "Tutor não encontrado");

        return Results.Ok(new
        {
            id = reader.GetInt32("id"),
            nome = reader.GetString("nome"),
            telefone = reader.GetString("telefone"),
            email = reader.GetString("email")
        });
    }

    private static async Task<IResult> ListarPetsDoTutorAsync(int id)
    {
        await using var conn = await Banco.AbrirConexaoAsync();
        await using var cmdTutor = new MySqlCommand("SELECT nome FROM tutores WHERE id = @id", conn);
        cmdTutor.Parameters.AddWithValue("@id", id);

        var tutorNome = await cmdTutor.ExecuteScalarAsync() as string;
        if (tutorNome is null)
            return ApiHelper.Erro(404, "Tutor não encontrado");

        await using var cmdPets = new MySqlCommand(
            @"SELECT id, nome, especie, raca, data_nascimento, peso_kg, tutor_id
              FROM pets WHERE tutor_id = @id ORDER BY id", conn);
        cmdPets.Parameters.AddWithValue("@id", id);
        await using var reader = await cmdPets.ExecuteReaderAsync();

        var pets = new List<object>();
        while (await reader.ReadAsync())
            pets.Add(PetRoutes.MapearPet(reader));

        return Results.Ok(new { tutor_id = id, tutor_nome = tutorNome, total = pets.Count, pets });
    }

    private static async Task<IResult> CriarAsync(HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        var (dados, erroJson) = await ApiHelper.LerJsonAsync<TutorInput>(ctx);
        if (erroJson is not null) return erroJson;

        var erros = Validador.ValidarTutor(dados!);
        if (erros.Count > 0) return ApiHelper.ErroValidacao(erros);

        try
        {
            await using var conn = await Banco.AbrirConexaoAsync();
            await using var cmd = new MySqlCommand(
                "INSERT INTO tutores (nome, telefone, email) VALUES (@nome, @tel, @email)", conn);
            cmd.Parameters.AddWithValue("@nome", dados!.Nome!.Trim());
            cmd.Parameters.AddWithValue("@tel", dados.Telefone!.Trim());
            cmd.Parameters.AddWithValue("@email", dados.Email!.Trim().ToLowerInvariant());
            await cmd.ExecuteNonQueryAsync();

            return Results.Json(new
            {
                id = cmd.LastInsertedId,
                nome = dados.Nome.Trim(),
                telefone = dados.Telefone.Trim(),
                email = dados.Email.Trim().ToLowerInvariant()
            }, statusCode: 201);
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            return ApiHelper.Erro(409, "Já existe um tutor cadastrado com este e-mail");
        }
    }

    private static async Task<IResult> AtualizarAsync(int id, HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        var (dados, erroJson) = await ApiHelper.LerJsonAsync<TutorInput>(ctx);
        if (erroJson is not null) return erroJson;

        var erros = Validador.ValidarTutor(dados!);
        if (erros.Count > 0) return ApiHelper.ErroValidacao(erros);

        try
        {
            await using var conn = await Banco.AbrirConexaoAsync();
            if (!await Banco.ExisteRegistroAsync(conn, "tutores", id))
                return ApiHelper.Erro(404, "Tutor não encontrado");

            await using var cmd = new MySqlCommand(
                "UPDATE tutores SET nome = @nome, telefone = @tel, email = @email WHERE id = @id", conn);
            cmd.Parameters.AddWithValue("@nome", dados!.Nome!.Trim());
            cmd.Parameters.AddWithValue("@tel", dados.Telefone!.Trim());
            cmd.Parameters.AddWithValue("@email", dados.Email!.Trim().ToLowerInvariant());
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();

            return Results.Ok(new
            {
                id,
                nome = dados.Nome.Trim(),
                telefone = dados.Telefone.Trim(),
                email = dados.Email.Trim().ToLowerInvariant()
            });
        }
        catch (MySqlException ex) when (ex.Number == 1062)
        {
            return ApiHelper.Erro(409, "Já existe outro tutor cadastrado com este e-mail");
        }
    }

    private static async Task<IResult> ExcluirAsync(int id, HttpContext ctx)
    {
        var (_, erroAuth) = await Seguranca.ExigirTokenAsync(ctx);
        if (erroAuth is not null) return erroAuth;

        try
        {
            await using var conn = await Banco.AbrirConexaoAsync();
            await using var cmd = new MySqlCommand("DELETE FROM tutores WHERE id = @id", conn);
            cmd.Parameters.AddWithValue("@id", id);
            var linhas = await cmd.ExecuteNonQueryAsync();

            if (linhas == 0)
                return ApiHelper.Erro(404, "Tutor não encontrado");

            return Results.NoContent();
        }
        catch (MySqlException ex) when (ex.Number == 1451)
        {
            return ApiHelper.Erro(409, "Não é possível excluir um tutor que possui pets cadastrados");
        }
    }
}