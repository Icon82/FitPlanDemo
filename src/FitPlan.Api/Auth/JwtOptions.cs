namespace FitPlan.Api.Auth;

public class JwtOptions
{
    public const string Section = "Jwt";
    public string Issuer { get; set; } = "fitplan-demo";
    public string Audience { get; set; } = "fitplan-demo";
    /// <summary>Chiave HMAC di almeno 32 caratteri. In produzione va passata come variabile d'ambiente (Jwt__Key).</summary>
    public string Key { get; set; } = "";
    public int ExpiresMinutes { get; set; } = 480;

    /// <summary>Chiave di sviluppo presente in appsettings.json: pubblica, quindi vietata fuori dallo sviluppo.</summary>
    public const string DevelopmentKey = "solo-per-sviluppo-cambiami-con-Jwt__Key-in-produzione";

    public static void EnsureSafe(JwtOptions options, IHostEnvironment env)
    {
        if (System.Text.Encoding.UTF8.GetByteCount(options.Key) < 32)
            throw new InvalidOperationException("Jwt:Key deve essere lunga almeno 32 byte (variabile Jwt__Key).");
        if (options.Key == DevelopmentKey && !env.IsDevelopment() && !env.IsEnvironment("Testing"))
            throw new InvalidOperationException(
                "Jwt:Key è ancora la chiave di sviluppo pubblicata nel repository: impostare Jwt__Key con un valore casuale.");
    }
}
