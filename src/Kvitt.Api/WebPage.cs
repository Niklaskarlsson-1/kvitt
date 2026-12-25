using Microsoft.AspNetCore.StaticFiles;

namespace Kvitt.Api;

/// <summary>Skickar ut den byggda webbsidan från wwwroot, och skyddande rubriker med varje svar.</summary>
public static class WebPage
{
    public static void UseSecurityHeaders(this WebApplication app) => app.Use((http, next) =>
    {
        var headers = http.Response.Headers;
        // Bara sidans egna filer får köras eller visas, och ingen annan sida får rama in Kvitt.
        headers.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "same-origin";
        if (!app.Environment.IsDevelopment()) headers.StrictTransportSecurity = "max-age=31536000";
        // Svar från API:et kan innehålla fakturor och ska aldrig sparas i webbläsaren.
        if (http.Request.Path.StartsWithSegments("/api")) headers.CacheControl = "no-store";
        return next(http);
    });

    public static void UseWebPage(this WebApplication app) => app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = SetCache });

    /// <summary>Adresser som /faktura/123 finns bara i React, så de får startsidan.</summary>
    public static void MapWebPage(this WebApplication app) =>
        app.MapFallbackToFile("index.html", new StaticFileOptions { OnPrepareResponse = SetCache });

    // Filerna i assets får ett nytt namn när innehållet ändras och kan sparas länge.
    private static void SetCache(StaticFileResponseContext file) =>
        file.Context.Response.Headers.CacheControl =
            file.Context.Request.Path.StartsWithSegments("/assets") ? "public, max-age=31536000, immutable" : "no-cache";
}
