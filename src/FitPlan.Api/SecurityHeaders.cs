namespace FitPlan.Api;

/// <summary>Header di sicurezza per tutte le risposte; CSP restrittiva per il frontend.</summary>
public static class SecurityHeaders
{
    // Il frontend usa solo file propri; gli stili inline servono per le barre dei grafici.
    private const string AppCsp =
        "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "connect-src 'self'; object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    // Swagger UI ha script inline: CSP più permissiva solo su /swagger.
    private const string SwaggerCsp =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; " +
        "object-src 'none'; frame-ancestors 'none'";

    public static Task Apply(HttpContext ctx, Func<Task> next)
    {
        var h = ctx.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "no-referrer";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        h["Cross-Origin-Opener-Policy"] = "same-origin";
        h["Content-Security-Policy"] = ctx.Request.Path.StartsWithSegments("/swagger") ? SwaggerCsp : AppCsp;
        if (ctx.Request.IsHttps) h["Strict-Transport-Security"] = "max-age=31536000";
        if (ctx.Request.Path.StartsWithSegments("/api")) h["Cache-Control"] = "no-store";
        return next();
    }
}
