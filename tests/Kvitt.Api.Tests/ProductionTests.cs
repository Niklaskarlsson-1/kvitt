using System.Net;
using Kvitt.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Kvitt.Api.Tests;

public class ProductionTests(KvittApp app) : IClassFixture<KvittApp>
{
    private static readonly WebApplicationFactoryClientOptions Https = new() { BaseAddress = new("https://localhost") };

    [Fact]
    public async Task Everyone_stays_signed_in_when_the_server_restarts()
    {
        var before = await app.CreateClient().PostAsync("/api/demo", null);
        var cookie = before.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        using var restarted = app.WithWebHostBuilder(_ => { });
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me") { Headers = { { "Cookie", cookie } } };

        Assert.Equal(HttpStatusCode.OK, (await restarted.CreateClient().SendAsync(request)).StatusCode);
        using var scope = restarted.Services.CreateScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<KvittDb>().DataProtectionKeys.AnyAsync());
    }

    [Fact]
    public async Task Sign_in_limit_follows_the_visitor_behind_the_proxy()
    {
        var client = app.WithWebHostBuilder(b => b.UseSetting("SignInsPerMinute", "1").UseSetting("ClientIpHeader", "CF-Connecting-IP")).CreateClient();
        async Task<HttpStatusCode> StartFrom(string address) =>
            (await client.SendAsync(new HttpRequestMessage(HttpMethod.Post, "/api/demo") { Headers = { { "CF-Connecting-IP", address } } })).StatusCode;

        Assert.Equal(HttpStatusCode.NoContent, await StartFrom("192.0.2.1"));
        Assert.Equal(HttpStatusCode.TooManyRequests, await StartFrom("192.0.2.1"));
        Assert.Equal(HttpStatusCode.NoContent, await StartFrom("192.0.2.2"));
    }

    [Fact]
    public async Task A_made_up_address_is_ignored_without_a_proxy()
    {
        var client = app.WithWebHostBuilder(b => b.UseSetting("SignInsPerMinute", "1")).CreateClient();
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "192.0.2.1");
        await client.PostAsync("/api/demo", null);
        client.DefaultRequestHeaders.Remove("CF-Connecting-IP");
        client.DefaultRequestHeaders.Add("CF-Connecting-IP", "192.0.2.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.PostAsync("/api/demo", null)).StatusCode);
    }

    [Theory]
    [InlineData("/", "no-cache")]
    [InlineData("/faktura/123", "no-cache")]
    [InlineData("/assets/app.js", "public, max-age=31536000, immutable")]
    public async Task The_web_page_is_served_with_protection(string url, string cache)
    {
        var production = app.WithWebHostBuilder(b => b.UseEnvironment("Production")).CreateClient(Https);

        var response = await production.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(cache, response.Headers.GetValues("Cache-Control").Single());
        Assert.Contains("frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact]
    public async Task Unknown_api_addresses_do_not_get_the_web_page()
    {
        var client = app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/finns-inte")).StatusCode);

        await client.PostAsync("/api/demo", null);
        var response = await client.GetAsync("/api/finns-inte");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain("<title>", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Reads_the_database_address_from_Neon()
    {
        var read = new NpgsqlConnectionStringBuilder(Connection.FromUrl("postgresql://kim:p%40ss@db.exempel.test/kvitt?sslmode=require&channel_binding=require"));

        Assert.Equal(("db.exempel.test", 5432, "kvitt", "kim", "p@ss", SslMode.VerifyFull), (read.Host, read.Port, read.Database, read.Username, read.Password, read.SslMode));
    }

    [Theory]
    [InlineData("hemligt")]
    [InlineData("https://kim:hemligt@exempel.test/db")]
    [InlineData("postgresql://exempel.test/hemligt")]
    public void A_wrong_database_address_is_never_shown_in_the_error(string url) =>
        Assert.DoesNotContain("hemligt", Assert.Throws<InvalidOperationException>(() => Connection.FromUrl(url)).Message);
}
