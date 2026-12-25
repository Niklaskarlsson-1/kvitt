using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Kvitt.Api.Tests;

/// <summary>Hela API:et mot en riktig PostgreSQL, som startas för testerna och tas bort efteråt.</summary>
public class KvittApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public FakeTime Time { get; } = new();

    public Task InitializeAsync() => _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Kvitt", _database.GetConnectionString());
        builder.UseSetting("SignInsPerMinute", "1000");
        builder.UseWebRoot(Path.Combine(AppContext.BaseDirectory, "webbsida"));
        builder.ConfigureServices(services => services.AddSingleton<TimeProvider>(Time));
    }

    /// <summary>En ny besökare i en egen demo, inloggad som den som registrerar.</summary>
    public async Task<Visitor> StartDemo()
    {
        var visitor = new Visitor(CreateClient());
        await visitor.Expect(HttpStatusCode.NoContent, HttpMethod.Post, "/api/demo");
        return visitor;
    }

    public Visitor Anonymous() => new(CreateClient());
}

/// <summary>Klockan går som vanligt, men testerna kan flytta den.</summary>
public class FakeTime : TimeProvider
{
    public TimeSpan Offset { get; set; }
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Offset;
}

/// <summary>En webbläsare: skickar anrop och behåller sin inloggning.</summary>
public class Visitor(HttpClient http)
{
    public async Task<JsonElement> Expect(HttpStatusCode expected, HttpMethod method, string url, HttpContent? body = null)
    {
        var response = await http.SendAsync(new HttpRequestMessage(method, url) { Content = body });
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(expected == response.StatusCode, $"{method} {url} gav {(int)response.StatusCode}, väntade {(int)expected}: {text}");
        return text.StartsWith('{') || text.StartsWith('[') ? JsonDocument.Parse(text).RootElement : default;
    }

    public Task<JsonElement> Get(string url) => Expect(HttpStatusCode.OK, HttpMethod.Get, url);

    public Task<JsonElement> Post(string url, object? body = null, HttpStatusCode expected = HttpStatusCode.NoContent) =>
        Expect(expected, HttpMethod.Post, url, body is null ? null : JsonContent.Create(body));

    public Task Become(string role) => Post($"/api/demo/role/{role}");

    public Task<JsonElement> Upload(string xml, HttpStatusCode expected = HttpStatusCode.Created) =>
        Expect(expected, HttpMethod.Post, "/api/invoices",
            new StringContent(xml, Encoding.UTF8, new MediaTypeHeaderValue("application/xml")));

    /// <summary>Laddar upp en exempelfaktura och ger dess adress.</summary>
    public async Task<string> UploadExample(string name) =>
        $"/api/invoices/{(await Upload(Example(name))).GetProperty("id").GetString()}";

    public static string Example(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "exempel", $"{name}.xml"));
}

public static class JsonExtensions
{
    public static string? Text(this JsonElement json, string property) => json.GetProperty(property).GetString();
}
