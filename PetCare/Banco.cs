using MySqlConnector;

namespace PetCare;

public static class Banco
{
    private const string ConnStr =
        "Server=localhost;Port=3306;Database=petcare;User=root;Password=ceub123456;";

    public static async Task<MySqlConnection> AbrirConexaoAsync()
    {
        var conn = new MySqlConnection(ConnStr);
        await conn.OpenAsync();
        return conn;
    }

    public static async Task<bool> ExisteRegistroAsync(MySqlConnection conn, string tabela, int id)
    {
        await using var cmd = new MySqlCommand($"SELECT 1 FROM {tabela} WHERE id = @id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        return await cmd.ExecuteScalarAsync() is not null;
    }
}