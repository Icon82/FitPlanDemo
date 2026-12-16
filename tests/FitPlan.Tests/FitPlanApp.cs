using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using FitPlan.Api.Endpoints;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace FitPlan.Tests;

/// <summary>Istanza isolata dell'API con un database SQLite temporaneo e dati demo.</summary>
public sealed class FitPlanApp : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"fitplan-test-{Guid.NewGuid():N}.db");

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath};Pooling=False");
        builder.UseSetting("Demo:NightlyReset", "false");
    }

    public async Task<HttpClient> LoginAsync(string email, string password = "Demo123!")
    {
        var client = CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<LoginResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
        return client;
    }

    /// <summary>Valentina Greco, professionista con sei clienti.</summary>
    public Task<HttpClient> Coach() => LoginAsync("coach@demo.it");
    /// <summary>Marco Rinaldi, un altro professionista con clienti propri.</summary>
    public Task<HttpClient> OtherCoach() => LoginAsync("marco.rinaldi@demo.it");
    /// <summary>Luca Moretti, cliente di Valentina (id cliente 1).</summary>
    public Task<HttpClient> Client() => LoginAsync("cliente@demo.it");
    public const int LucaId = 1;

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { File.Delete(_dbPath); } catch (IOException) { }
    }
}

public static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage res)
    {
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<T>(FitPlanApp.Json))!;
    }

    public static Task<HttpResponseMessage> PutJsonAsync<T>(this HttpClient c, string url, T body) =>
        c.PutAsync(url, JsonContent.Create(body, options: FitPlanApp.Json));

    public static async Task<T> GetJsonAsync<T>(this HttpClient c, string url) => await (await c.GetAsync(url)).ReadAsync<T>();

    public static Task<HttpResponseMessage> PostJsonAsync<T>(this HttpClient c, string url, T body) =>
        c.PostAsync(url, JsonContent.Create(body, options: FitPlanApp.Json));
}
