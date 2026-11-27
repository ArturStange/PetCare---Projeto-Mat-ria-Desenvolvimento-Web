using System.Globalization;
using System.Net.Mail;
using PetCare.Models;

namespace PetCare;

public static class Validador
{
    private static readonly string[] EspeciesValidas =
        ["cachorro", "gato", "ave", "roedor", "outro"];

    public static List<string> ValidarTutor(TutorInput t)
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

    public static async Task<List<string>> ValidarPetAsync(PetInput p)
    {
        var erros = new List<string>();
        var nome = p.Nome?.Trim() ?? "";
        if (nome.Length < 2 || nome.Length > 60)
            erros.Add("Nome do pet deve ter entre 2 e 60 caracteres");

        var especie = p.Especie?.Trim().ToLowerInvariant() ?? "";
        if (!EspeciesValidas.Contains(especie))
            erros.Add("Espécie deve ser: cachorro, gato, ave, roedor ou outro");

        if (p.PesoKg is null || p.PesoKg <= 0 || p.PesoKg > 200)
            erros.Add("peso_kg deve ser maior que 0 e no máximo 200");

        if (string.IsNullOrWhiteSpace(p.DataNascimento) ||
            !DateOnly.TryParseExact(
                p.DataNascimento, "yyyy-MM-dd",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var data))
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
            await using var conn = await Banco.AbrirConexaoAsync();
            if (!await Banco.ExisteRegistroAsync(conn, "tutores", p.TutorId.Value))
                erros.Add("tutor_id informado não existe");
        }

        return erros;
    }

    private static bool EmailValido(string? email)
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
}