using System.Text.Json.Serialization;

namespace PetCare.Models;

public record PetInput(
    string? Nome,
    string? Especie,
    string? Raca,
    [property: JsonPropertyName("data_nascimento")] string? DataNascimento,
    [property: JsonPropertyName("peso_kg")] decimal? PesoKg,
    [property: JsonPropertyName("tutor_id")] int? TutorId
);