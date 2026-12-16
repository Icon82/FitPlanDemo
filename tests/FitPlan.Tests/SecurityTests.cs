using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FitPlan.Api.Auth;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;
using Microsoft.Extensions.Hosting.Internal;

namespace FitPlan.Tests;

public class SecurityTests
{
    private const int Luca = FitPlanApp.LucaId;

    [Fact]
    public async Task Coach_cannot_see_clients_of_another_coach()
    {
        using var app = new FitPlanApp();
        var marco = await app.OtherCoach();
        Assert.DoesNotContain((await marco.GetJsonAsync<List<ClientListItemDto>>("/api/clients")), c => c.Id == Luca);
        foreach (var url in new[] { $"/api/clients/{Luca}", $"/api/clients/{Luca}/measurements", $"/api/clients/{Luca}/food-log",
                     $"/api/clients/{Luca}/meal-plans", $"/api/clients/{Luca}/sessions", $"/api/clients/{Luca}/overview" })
            Assert.Equal(HttpStatusCode.NotFound, (await marco.GetAsync(url)).StatusCode);
        var res = await marco.PostJsonAsync($"/api/clients/{Luca}/measurements", new MeasurementRequest(DateOnly.FromDateTime(DateTime.UtcNow), 70));
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Client_sees_only_their_own_data()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/clients/2")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/clients/2/food-log")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/clients")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/api/demo/reset", null)).StatusCode);
    }

    [Fact]
    public async Task Client_cannot_edit_plans_or_profile()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        var plan = new SaveMealPlanRequest("Me lo scrivo da solo", new DateOnly(2026, 12, 1), 4000, 100, 600, 100, []);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostJsonAsync($"/api/clients/{Luca}/meal-plans", plan)).StatusCode);
        var profile = new UpdateClientRequest("Luca Moretti", Sex.Male, new DateOnly(1988, 1, 1), 178, ActivityLevel.VeryActive, Goal.GainMuscle);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutJsonAsync($"/api/clients/{Luca}", profile)).StatusCode);
    }

    [Fact]
    public async Task Custom_food_of_another_coach_cannot_be_used()
    {
        using var app = new FitPlanApp();
        var valentina = await app.Coach();
        var custom = (await valentina.GetJsonAsync<List<FoodDto>>("/api/foods")).Single(f => f.IsCustom);
        var marco = await app.OtherCoach();
        Assert.DoesNotContain(await marco.GetJsonAsync<List<FoodDto>>("/api/foods"), f => f.Id == custom.Id);

        var marcoClient = (await marco.GetJsonAsync<List<ClientListItemDto>>("/api/clients"))[0];
        var res = await marco.PostJsonAsync($"/api/clients/{marcoClient.Id}/meal-plans", new SaveMealPlanRequest("Piano", new DateOnly(2026, 12, 1),
            2000, 120, 250, 60, [new MealPlanItemRequest(MealType.Breakfast, custom.Id, 50)]));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Session_cannot_point_to_another_client_workout_day()
    {
        using var app = new FitPlanApp();
        var coach = await app.Coach();
        var sara = (await coach.GetJsonAsync<List<ClientListItemDto>>("/api/clients")).Single(c => c.FullName == "Sara Conti");
        var saraPlan = await coach.GetJsonAsync<WorkoutPlanDto>($"/api/clients/{sara.Id}/workout-plans/active");
        var res = await (await app.Client()).PostJsonAsync($"/api/clients/{Luca}/sessions", new SaveSessionRequest(
            DateOnly.FromDateTime(DateTime.UtcNow), saraPlan.Days[0].Id, [new SessionSetRequest(1, 10, 20)]));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Forged_token_with_another_key_is_rejected()
    {
        using var app = new FitPlanApp();
        var client = app.CreateClient();
        var forged = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = "fitplan-demo", Audience = "fitplan-demo",
            Claims = new Dictionary<string, object> { ["sub"] = "1", ["email"] = "coach@demo.it", ["role"] = "Professional" },
            SigningCredentials = new(new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(new byte[32]), "HS256"),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Client_created_by_the_coach_cannot_log_in_with_a_guessable_password()
    {
        using var app = new FitPlanApp();
        await (await (await app.Coach()).PostJsonAsync("/api/clients", new CreateClientRequest("invito@demo.it", "Senza Invito", Sex.Male,
            new DateOnly(1990, 1, 1), 180, ActivityLevel.Light, Goal.Maintain, 80))).ReadAsync<ClientDetailDto>();
        var res = await app.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "invito@demo.it", password = "Demo123!" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Numeric_enum_values_are_rejected()
    {
        using var app = new FitPlanApp();
        var res = await (await app.Client()).PostAsync($"/api/clients/{Luca}/food-log", JsonContent.Create(new
        {
            date = DateOnly.FromDateTime(DateTime.UtcNow), meal = 99, foodId = 1, grams = 100,
        }));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Responses_carry_security_headers()
    {
        using var app = new FitPlanApp();
        var res = await app.CreateClient().GetAsync("/health");
        Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        using var app = new FitPlanApp();
        var client = app.CreateClient();
        HttpStatusCode last = 0;
        for (var i = 0; i < 12; i++)
            last = (await client.PostAsJsonAsync("/api/auth/login", new { email = "cliente@demo.it", password = "sbagliata" })).StatusCode;
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Theory]
    [InlineData("Production", true)]
    [InlineData("Development", false)]
    public void Development_jwt_key_is_refused_outside_development(string environment, bool shouldThrow)
    {
        var env = new HostingEnvironment { EnvironmentName = environment };
        var opt = new JwtOptions { Key = JwtOptions.DevelopmentKey };
        var ex = Record.Exception(() => JwtOptions.EnsureSafe(opt, env));
        Assert.Equal(shouldThrow, ex is InvalidOperationException);
    }

    [Theory]
    [InlineData("https://www.cirotafuri.com", true)]
    [InlineData("https://sito-qualsiasi.example", false)]
    public async Task Health_is_readable_only_from_the_portfolio_site(string origin, bool allowed)
    {
        using var app = new FitPlanApp();
        var req = new HttpRequestMessage(HttpMethod.Get, "/health");
        req.Headers.Add("Origin", origin);
        var res = await app.CreateClient().SendAsync(req);
        Assert.Equal(allowed, res.Headers.TryGetValues("Access-Control-Allow-Origin", out var v) && v.Single() == origin);
    }
}
