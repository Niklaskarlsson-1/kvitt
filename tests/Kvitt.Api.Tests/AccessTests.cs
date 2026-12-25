using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kvitt.Api.Tests;

public class AccessTests(KvittApp app) : IClassFixture<KvittApp>
{
    [Theory]
    [InlineData("GET", "/api/invoices")]
    [InlineData("POST", "/api/invoices")]
    [InlineData("GET", "/api/orders")]
    [InlineData("POST", "/api/orders")]
    [InlineData("GET", "/api/users")]
    [InlineData("GET", "/api/auth/me")]
    [InlineData("POST", "/api/demo/role/Admin")]
    public async Task Requires_sign_in(string method, string url) =>
        await app.Anonymous().Expect(HttpStatusCode.Unauthorized, new HttpMethod(method), url);

    [Fact]
    public async Task Each_role_can_only_do_its_part()
    {
        var visitor = await app.StartDemo();
        var url = await visitor.UploadExample("korrekt");

        // Den som registrerar får inte godkänna.
        await visitor.Post($"{url}/approve", expected: HttpStatusCode.Forbidden);
        await visitor.Post("/api/orders", new { }, HttpStatusCode.Forbidden);
        await visitor.Expect(HttpStatusCode.Forbidden, HttpMethod.Get, "/api/users");

        // Den som godkänner får inte registrera.
        await visitor.Become("Approver");
        await visitor.Upload(Visitor.Example("fel-moms"), HttpStatusCode.Forbidden);
        await visitor.Expect(HttpStatusCode.Forbidden, HttpMethod.Get, "/api/users");
    }

    [Fact]
    public async Task Nobody_can_decide_on_an_invoice_they_registered()
    {
        var visitor = await app.StartDemo();
        await visitor.Become("Admin");
        var url = await visitor.UploadExample("korrekt");

        Assert.False((await visitor.Get(url)).GetProperty("canDecide").GetBoolean());
        await visitor.Post($"{url}/approve", expected: HttpStatusCode.Forbidden);
        await visitor.Post($"{url}/reject", new { comment = "Nej" }, HttpStatusCode.Forbidden);
        Assert.Equal("Pending", (await visitor.Get(url)).Text("status"));
    }

    [Fact]
    public async Task One_company_never_sees_another()
    {
        var first = await app.StartDemo();
        var url = await first.UploadExample("korrekt");
        var second = await app.StartDemo();

        Assert.Equal(0, (await second.Get("/api/invoices")).GetArrayLength());
        await second.Expect(HttpStatusCode.NotFound, HttpMethod.Get, url);
        await second.Expect(HttpStatusCode.NotFound, HttpMethod.Get, $"{url}/file");
        await second.Become("Approver");
        await second.Post($"{url}/approve", expected: HttpStatusCode.NotFound);
        await second.Become("Admin");
        Assert.Equal(3, (await second.Get("/api/users")).GetArrayLength());

        // Samma faktura hos två företag är inte en dubblett.
        await second.UploadExample("korrekt");
        Assert.Equal("Pending", (await first.Get(url)).Text("status"));
    }

    [Fact]
    public async Task An_administrator_adds_a_user_who_can_sign_in()
    {
        var admin = await app.StartDemo();
        await admin.Become("Admin");
        object User(string password, string role = "Registrar") => new { email = "kim@exempel.test", name = "Kim", password, role };

        await admin.Post("/api/users", User("kort"), HttpStatusCode.BadRequest);
        await admin.Post("/api/users", User("ett-prov-losen", "Chef"), HttpStatusCode.BadRequest);
        await admin.Post("/api/users", User("ett-prov-losen"), HttpStatusCode.Created);
        await admin.Post("/api/users", User("ett-prov-losen"), HttpStatusCode.BadRequest);

        var kim = app.Anonymous();
        await kim.Post("/api/auth/login", new { email = "kim@exempel.test", password = "fel" }, HttpStatusCode.Unauthorized);
        await kim.Post("/api/auth/login", new { email = "KIM@exempel.test", password = "ett-prov-losen" });
        var me = await kim.Get("/api/auth/me");
        Assert.Equal("Kim", me.Text("name"));
        Assert.Equal("Registrar", me.Text("role"));

        await kim.Post("/api/auth/logout");
        await kim.Expect(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/auth/me");
    }

    [Fact]
    public async Task Too_many_wrong_passwords_lock_the_account()
    {
        var admin = await app.StartDemo();
        await admin.Become("Admin");
        await admin.Post("/api/users", new { email = "las@exempel.test", name = "Lo", password = "ett-prov-losen", role = "Approver" }, HttpStatusCode.Created);

        var guesser = app.Anonymous();
        for (var i = 0; i < 5; i++)
            await guesser.Post("/api/auth/login", new { email = "las@exempel.test", password = "gissning" }, HttpStatusCode.Unauthorized);
        await guesser.Post("/api/auth/login", new { email = "las@exempel.test", password = "ett-prov-losen" }, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_demo_has_room_for_twenty_invoices()
    {
        var visitor = await app.StartDemo();
        for (var i = 0; i < 20; i++) await visitor.Upload(Visitor.Example("korrekt").Replace("2027-101", $"A-{i}"));

        await visitor.Upload(Visitor.Example("korrekt"), HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task The_cookie_is_protected()
    {
        var response = await app.CreateClient().PostAsync("/api/demo", null);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie")).ToLowerInvariant();

        Assert.Contains("httponly", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public async Task Sign_in_is_limited_per_minute()
    {
        var limited = app.WithWebHostBuilder(b => b.UseSetting("SignInsPerMinute", "2")).CreateClient();

        Assert.Equal(HttpStatusCode.NoContent, (await limited.PostAsync("/api/demo", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await limited.PostAsync("/api/demo", null)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await limited.PostAsync("/api/demo", null)).StatusCode);
    }
}

/// <summary>Flyttar klockan och har därför en egen app och databas.</summary>
public class DemoCleanupTests(KvittApp app) : IClassFixture<KvittApp>
{
    [Fact]
    public async Task Old_demos_are_closed_and_then_removed()
    {
        var old = await app.StartDemo();
        await old.UploadExample("korrekt");

        // Kakan följer samma klocka. Här flyttas den så lite att kakan fortfarande gäller.
        app.Time.Offset = TimeSpan.FromHours(11);
        await old.Become("Admin");
        app.Time.Offset = TimeSpan.FromHours(13);
        await old.Post("/api/demo/role/Approver", expected: HttpStatusCode.Forbidden);
        Assert.Equal(1, (await old.Get("/api/invoices")).GetArrayLength());

        app.Time.Offset = TimeSpan.FromHours(25);
        await app.StartDemo();
        app.Time.Offset = TimeSpan.FromHours(13);
        await old.Expect(HttpStatusCode.Unauthorized, HttpMethod.Get, "/api/auth/me");
    }
}
