using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

// Porta fixa e suporte à interface web em wwwroot/index.html
app.Urls.Add("http://localhost:5000");
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseRouting();

const string connStr = "Server=localhost;Port=3306;Database=petcare;User=root;Password=ceub123456;";
const string saltSenha = "petcare_2026_";
string[] especiesValidas = ["cachorro", "gato", "ave", "roedor", "outro"];

var api = app.MapGroup("/petcare");

// =========================================================================
// AUTENTICAÇÃO (/login e /logout)
// =========================================================================

api.MapPost("/login", async (HttpContext ctx) =>
{
    var (dados, erroJson) = await LerJsonAsync<LoginInput>(ctx);
    if (erroJson is not null) return erroJson;

    var erros = new List<string>();
    if (string.IsNullOrWhiteSpace(dados!.Email)) erros.Add("E-mail é obrigatório");
    if (string.IsNullOrWhiteSpace(dados.Senha)) erros.Add("Senha é obrigatória");
    if (erros.Count > 0) return ErroValidacao(erros);

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand(
        "SELECT id, senha_hash FROM usuarios WHERE email = @email", conn);
    cmd.Parameters.AddWithValue("@email", dados.Email!.Trim());

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
        return Erro(401, "E-mail ou senha inválidos");

    var usuarioId = reader.GetInt32("id");
    var hashSalvo = reader.GetString("senha_hash");
    await reader.CloseAsync();

    var hashInformado = GerarHashSenha(dados.Senha!);
    if (!CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(hashSalvo),
            Encoding.UTF8.GetBytes(hashInformado)))
    {
        return Erro(401, "E-mail ou senha inválidos");
    }

    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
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
});

api.MapPost("/logout", async (HttpContext ctx) =>
{
    var (token, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand("DELETE FROM tokens WHERE token = @token", conn);
    cmd.Parameters.AddWithValue("@token", token);
    await cmd.ExecuteNonQueryAsync();

    return Results.NoContent();
});

// =========================================================================
// TUTORES (CRUD completo + pets do tutor)
// =========================================================================

api.MapGet("/tutores", async () =>
{
    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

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
});

api.MapGet("/tutores/{id:int}", async (int id) =>
{
    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand(
        "SELECT id, nome, telefone, email FROM tutores WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("@id", id);
    await using var reader = await cmd.ExecuteReaderAsync();

    if (!await reader.ReadAsync())
        return Erro(404, "Tutor não encontrado");

    return Results.Ok(new
    {
        id = reader.GetInt32("id"),
        nome = reader.GetString("nome"),
        telefone = reader.GetString("telefone"),
        email = reader.GetString("email")
    });
});

api.MapGet("/tutores/{id:int}/pets", async (int id) =>
{
    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmdTutor = new MySqlCommand("SELECT nome FROM tutores WHERE id = @id", conn);
    cmdTutor.Parameters.AddWithValue("@id", id);
    var tutorNome = await cmdTutor.ExecuteScalarAsync() as string;
    if (tutorNome is null)
        return Erro(404, "Tutor não encontrado");

    await using var cmdPets = new MySqlCommand(
        @"SELECT id, nome, especie, raca, data_nascimento, peso_kg, tutor_id
          FROM pets WHERE tutor_id = @id ORDER BY id", conn);
    cmdPets.Parameters.AddWithValue("@id", id);
    await using var reader = await cmdPets.ExecuteReaderAsync();

    var pets = new List<object>();
    while (await reader.ReadAsync())
    {
        pets.Add(MapearPet(reader));
    }

    return Results.Ok(new { tutor_id = id, tutor_nome = tutorNome, total = pets.Count, pets });
});

api.MapPost("/tutores", async (HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    var (dados, erroJson) = await LerJsonAsync<TutorInput>(ctx);
    if (erroJson is not null) return erroJson;

    var erros = ValidarTutor(dados!);
    if (erros.Count > 0) return ErroValidacao(erros);

    try
    {
        await using var conn = new MySqlConnection(connStr);
        await conn.OpenAsync();

        await using var cmd = new MySqlCommand(
            "INSERT INTO tutores (nome, telefone, email) VALUES (@nome, @tel, @email)", conn);
        cmd.Parameters.AddWithValue("@nome", dados!.Nome!.Trim());
        cmd.Parameters.AddWithValue("@tel", dados.Telefone!.Trim());
        cmd.Parameters.AddWithValue("@email", dados.Email!.Trim().ToLowerInvariant());
        await cmd.ExecuteNonQueryAsync();

        var novoId = cmd.LastInsertedId;
        return Results.Json(new
        {
            id = novoId,
            nome = dados.Nome.Trim(),
            telefone = dados.Telefone.Trim(),
            email = dados.Email.Trim().ToLowerInvariant()
        }, statusCode: 201);
    }
    catch (MySqlException ex) when (ex.Number == 1062)
    {
        return Erro(409, "Já existe um tutor cadastrado com este e-mail");
    }
});

api.MapPut("/tutores/{id:int}", async (int id, HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    var (dados, erroJson) = await LerJsonAsync<TutorInput>(ctx);
    if (erroJson is not null) return erroJson;

    var erros = ValidarTutor(dados!);
    if (erros.Count > 0) return ErroValidacao(erros);

    try
    {
        await using var conn = new MySqlConnection(connStr);
        await conn.OpenAsync();

        if (!await ExisteRegistroAsync(conn, "tutores", id))
            return Erro(404, "Tutor não encontrado");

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
        return Erro(409, "Já existe outro tutor cadastrado com este e-mail");
    }
});

api.MapDelete("/tutores/{id:int}", async (int id, HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    try
    {
        await using var conn = new MySqlConnection(connStr);
        await conn.OpenAsync();

        await using var cmd = new MySqlCommand("DELETE FROM tutores WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        var linhas = await cmd.ExecuteNonQueryAsync();

        if (linhas == 0)
            return Erro(404, "Tutor não encontrado");

        return Results.NoContent();
    }
    catch (MySqlException ex) when (ex.Number == 1451)
    {
        return Erro(409, "Não é possível excluir um tutor que possui pets cadastrados");
    }
});

// =========================================================================
// PETS (CRUD completo + filtro por espécie + JOIN com tutor)
// =========================================================================

api.MapGet("/pets", async (string? especie) =>
{
    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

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
    {
        pets.Add(MapearPetComTutor(reader));
    }

    return Results.Ok(new { total = pets.Count, pets });
});

api.MapGet("/pets/{id:int}", async (int id) =>
{
    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand(
        @"SELECT p.id, p.nome, p.especie, p.raca, p.data_nascimento, p.peso_kg, p.tutor_id,
                 t.nome AS tutor_nome
          FROM pets p
          INNER JOIN tutores t ON t.id = p.tutor_id
          WHERE p.id = @id", conn);
    cmd.Parameters.AddWithValue("@id", id);
    await using var reader = await cmd.ExecuteReaderAsync();

    if (!await reader.ReadAsync())
        return Erro(404, "Pet não encontrado");

    return Results.Ok(MapearPetComTutor(reader));
});

api.MapPost("/pets", async (HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    var (dados, erroJson) = await LerJsonAsync<PetInput>(ctx);
    if (erroJson is not null) return erroJson;

    var erros = await ValidarPetAsync(dados!);
    if (erros.Count > 0) return ErroValidacao(erros);

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    var raca = string.IsNullOrWhiteSpace(dados!.Raca) ? null : dados.Raca.Trim();
    var especieNorm = dados.Especie!.Trim().ToLowerInvariant();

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
});

api.MapPut("/pets/{id:int}", async (int id, HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    var (dados, erroJson) = await LerJsonAsync<PetInput>(ctx);
    if (erroJson is not null) return erroJson;

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    if (!await ExisteRegistroAsync(conn, "pets", id))
        return Erro(404, "Pet não encontrado");

    var erros = await ValidarPetAsync(dados!);
    if (erros.Count > 0) return ErroValidacao(erros);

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
});

api.MapDelete("/pets/{id:int}", async (int id, HttpContext ctx) =>
{
    var (_, erroAuth) = await ExigirTokenAsync(ctx);
    if (erroAuth is not null) return erroAuth;

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand("DELETE FROM pets WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("@id", id);
    var linhas = await cmd.ExecuteNonQueryAsync();

    if (linhas == 0)
        return Erro(404, "Pet não encontrado");

    return Results.NoContent();
});

// Qualquer outra rota retorna 404 em JSON
api.Map("/{**resto}", () => Erro(404, "Rota não encontrada"));
app.MapFallback(() => Erro(404, "Rota não encontrada"));

app.Run();

// =========================================================================
// FUNÇÕES AUXILIARES (Segurança, JSON, Validação e Mapeamento)
// =========================================================================

static IResult Erro(int status, string mensagem) =>
    Results.Json(new { detail = mensagem }, statusCode: status);

static IResult ErroValidacao(List<string> erros) =>
    Results.Json(new { detail = "Erro de validação", erros }, statusCode: 422);

static string GerarHashSenha(string senha) =>
    Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(saltSenha + senha))).ToLowerInvariant();

async Task<(string? Token, IResult? Erro)> ExigirTokenAsync(HttpContext ctx)
{
    var header = ctx.Request.Headers.Authorization.ToString();
    if (string.IsNullOrWhiteSpace(header) ||
        !header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        return (null, Erro(401, "Token não informado"));
    }

    var token = header["Bearer ".Length..].Trim();
    if (string.IsNullOrEmpty(token))
        return (null, Erro(401, "Token não informado"));

    await using var conn = new MySqlConnection(connStr);
    await conn.OpenAsync();

    await using var cmd = new MySqlCommand(
        "SELECT id FROM tokens WHERE token = @token AND expira_em > NOW()", conn);
    cmd.Parameters.AddWithValue("@token", token);

    var existe = await cmd.ExecuteScalarAsync();
    if (existe is null)
        return (null, Erro(401, "Token inválido ou expirado"));

    return (token, null);
}

static async Task<(T? Dados, IResult? Erro)> LerJsonAsync<T>(HttpContext ctx)
{
    try
    {
        var dados = await ctx.Request.ReadFromJsonAsync<T>(new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });
        if (dados is null)
            return (default, Erro(400, "Corpo da requisição não é um JSON válido"));

        return (dados, null);
    }
    catch (JsonException)
    {
        return (default, Erro(400, "Corpo da requisição não é um JSON válido"));
    }
}

static async Task<bool> ExisteRegistroAsync(MySqlConnection conn, string tabela, int id)
{
    await using var cmd = new MySqlCommand($"SELECT 1 FROM {tabela} WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("@id", id);
    return await cmd.ExecuteScalarAsync() is not null;
}

static List<string> ValidarTutor(TutorInput t)
{
    var erros = new List<string>();
    var nome = t.Nome?.Trim() ?? "";
    if (nome.Length < 2 || nome.Length > 100)
        erros.Add("Nome do tutor deve ter entre 2 e 100 caracteres");

    if (string.IsNullOrWhiteSpace(t.Telefone))
        erros.Add("Telefone é obrigatório");

    if (!EmailValido(t.Email))
        erros.Add("E-mail inválido");

    return erros;
}

async Task<List<string>> ValidarPetAsync(PetInput p)
{
    var erros = new List<string>();
    var nome = p.Nome?.Trim() ?? "";
    if (nome.Length < 2 || nome.Length > 60)
        erros.Add("Nome do pet deve ter entre 2 e 60 caracteres");

    var especie = p.Especie?.Trim().ToLowerInvariant() ?? "";
    if (!especiesValidas.Contains(especie))
        erros.Add("Espécie deve ser: cachorro, gato, ave, roedor ou outro");

    if (p.PesoKg is null || p.PesoKg <= 0 || p.PesoKg > 200)
        erros.Add("peso_kg deve ser maior que 0 e no máximo 200");

    if (string.IsNullOrWhiteSpace(p.DataNascimento) ||
        !DateOnly.TryParseExact(p.DataNascimento, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
    {
        erros.Add("data_nascimento deve estar no formato AAAA-MM-DD");
    }
    else if (data > DateOnly.FromDateTime(DateTime.Today))
    {
        erros.Add("data_nascimento não pode ser futura");
    }

    if (p.TutorId is null || p.TutorId <= 0)
    {
        erros.Add("tutor_id é obrigatório");
    }
    else
    {
        await using var conn = new MySqlConnection(connStr);
        await conn.OpenAsync();
        if (!await ExisteRegistroAsync(conn, "tutores", p.TutorId.Value))
            erros.Add("tutor_id informado não existe");
    }

    return erros;
}

static bool EmailValido(string? email)
{
    if (string.IsNullOrWhiteSpace(email)) return false;
    try
    {
        var addr = new MailAddress(email.Trim());
        return addr.Address == email.Trim() && addr.Host.Contains('.');
    }
    catch
    {
        return false;
    }
}

static object MapearPet(MySqlDataReader r) => new
{
    id = r.GetInt32("id"),
    nome = r.GetString("nome"),
    especie = r.GetString("especie"),
    raca = r.IsDBNull(r.GetOrdinal("raca")) ? null : r.GetString("raca"),
    data_nascimento = r.GetDateTime("data_nascimento").ToString("yyyy-MM-dd"),
    peso_kg = r.GetDecimal("peso_kg"),
    tutor_id = r.GetInt32("tutor_id")
};

static object MapearPetComTutor(MySqlDataReader r) => new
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

// =========================================================================
// MODELOS DE ENTRADA (DTOs)
// =========================================================================

record LoginInput(string? Email, string? Senha);
record TutorInput(string? Nome, string? Telefone, string? Email);
record PetInput(
    string? Nome,
    string? Especie,
    string? Raca,
    [property: JsonPropertyName("data_nascimento")] string? DataNascimento,
    [property: JsonPropertyName("peso_kg")] decimal? PesoKg,
    [property: JsonPropertyName("tutor_id")] int? TutorId
);