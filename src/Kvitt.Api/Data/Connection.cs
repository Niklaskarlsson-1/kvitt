using Npgsql;

namespace Kvitt.Api.Data;

public static class Connection
{
    /// <summary>Lokalt används ConnectionStrings:Kvitt. I drift används DATABASE_URL, i den form som Neon och Render visar.</summary>
    public static string GetDatabase(this IConfiguration config) =>
        config["DATABASE_URL"] is { Length: > 0 } url
            ? FromUrl(url)
            : config.GetConnectionString("Kvitt") ?? throw new InvalidOperationException("Databasens adress saknas. Ange DATABASE_URL.");

    /// <summary>Gör om postgresql://namn:lösenord@värd/databas till det format som Npgsql läser.</summary>
    public static string FromUrl(string url)
    {
        // Felet nämner aldrig adressen, eftersom den innehåller lösenordet.
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("postgres" or "postgresql") || uri.UserInfo.Split(':') is not [var user, var password])
            throw new InvalidOperationException("DATABASE_URL ska börja med postgresql:// och innehålla användare och lösenord.");

        var connection = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(user),
            Password = Uri.UnescapeDataString(password),
        };
        // Med sslmode i adressen krävs en krypterad anslutning med ett giltigt certifikat.
        if (uri.Query.Contains("sslmode=", StringComparison.Ordinal) && !uri.Query.Contains("sslmode=disable", StringComparison.Ordinal))
            connection.SslMode = SslMode.VerifyFull;
        return connection.ConnectionString;
    }
}
