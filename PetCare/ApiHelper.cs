using System.Text.Json;

namespace PetCare;

public static class ApiHelper
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static IResult Erro(int status, string mensagem) =>
        Results.Json(new { detail = mensagem }, statusCode: status);

    public static IResult ErroValidacao(List<string> erros) =>
        Results.Json(new { detail = "Erro de validação", erros }, statusCode: 422);

    public static async Task<(T? Dados, IResult? Erro)> LerJsonAsync<T>(HttpContext ctx)
    {
        try
        {
            var dados = await ctx.Request.ReadFromJsonAsync<T>(JsonOptions);
            if (dados is null)
                return (default, Erro(400, "Corpo da requisição não é um JSON válido"));

            return (dados, null);
        }
        catch (JsonException)
        {
            return (default, Erro(400, "Corpo da requisição não é um JSON válido"));
        }
    }
}