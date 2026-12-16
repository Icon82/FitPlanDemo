using System.Collections;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using FitPlan.Api.Services;

namespace FitPlan.Api.Endpoints;

public static class ApiEndpoints
{
    public static void MapFitPlanApi(this WebApplication app)
    {
        var api = app.MapGroup("/api").AddEndpointFilter<ValidationFilter>();

        // --- Autenticazione ---
        var auth = api.MapGroup("/auth").WithTags("Autenticazione");
        auth.MapPost("/login", async (LoginRequest req, UserService users, TokenService tokens) =>
        {
            var user = await users.AuthenticateAsync(req.Email, req.Password);
            if (user is null) return Results.Problem("Email o password non validi", statusCode: 401);
            var (token, exp) = tokens.Create(user);
            return Results.Ok(new LoginResponse(token, exp, user.ToMe(await users.ClientIdAsync(user))));
        }).RequireRateLimiting("login");

        auth.MapGet("/me", async (ClaimsPrincipal p, FitPlanDbContext db, UserService users) =>
                await db.Users.FindAsync(p.UserId()) is { IsActive: true } u ? Results.Ok(u.ToMe(await users.ClientIdAsync(u))) : Results.Unauthorized())
            .RequireAuthorization();

        // --- Professionista: dashboard e clienti ---
        api.MapGet("/dashboard", (ClaimsPrincipal p, ClientService svc) => svc.DashboardAsync(p))
            .WithTags("Clienti").RequireAuthorization(Policies.Professional);

        var clients = api.MapGroup("/clients").WithTags("Clienti").RequireAuthorization();
        clients.MapGet("/", (ClaimsPrincipal p, ClientService svc) => svc.ListAsync(p)).RequireAuthorization(Policies.Professional);
        clients.MapPost("/", async (CreateClientRequest req, ClaimsPrincipal p, ClientService svc) =>
        {
            var c = await svc.CreateAsync(p, req);
            return Results.Created($"/api/clients/{c.Id}", c);
        }).RequireAuthorization(Policies.Professional);
        clients.MapGet("/{id:int}", (int id, ClaimsPrincipal p, ClientService svc) => svc.GetAsync(p, id));
        clients.MapPut("/{id:int}", (int id, UpdateClientRequest req, ClaimsPrincipal p, ClientService svc) => svc.UpdateAsync(p, id, req));
        clients.MapGet("/{id:int}/overview", (int id, ClaimsPrincipal p, ClientService svc) => svc.OverviewAsync(p, id));

        // --- Misure ---
        var measures = clients.MapGroup("/{clientId:int}/measurements").WithTags("Misure");
        measures.MapGet("/", (int clientId, ClaimsPrincipal p, ClientService svc) => svc.MeasurementsAsync(p, clientId));
        measures.MapPost("/", (int clientId, MeasurementRequest req, ClaimsPrincipal p, ClientService svc) => svc.SaveMeasurementAsync(p, clientId, req));
        measures.MapDelete("/{id:int}", async (int clientId, int id, ClaimsPrincipal p, ClientService svc) =>
        {
            await svc.DeleteMeasurementAsync(p, clientId, id);
            return Results.NoContent();
        });

        // --- Piani alimentari ---
        var meal = clients.MapGroup("/{clientId:int}/meal-plans").WithTags("Piani alimentari");
        meal.MapGet("/", (int clientId, ClaimsPrincipal p, NutritionService svc) => svc.PlansAsync(p, clientId));
        meal.MapGet("/active", async (int clientId, ClaimsPrincipal p, NutritionService svc) =>
            await svc.ActivePlanAsync(p, clientId) is { } plan ? Results.Ok(plan) : Results.NoContent());
        meal.MapGet("/{id:int}", (int clientId, int id, ClaimsPrincipal p, NutritionService svc) => svc.PlanAsync(p, clientId, id));
        meal.MapPost("/", async (int clientId, SaveMealPlanRequest req, ClaimsPrincipal p, NutritionService svc) =>
        {
            var plan = await svc.CreatePlanAsync(p, clientId, req);
            return Results.Created($"/api/clients/{clientId}/meal-plans/{plan.Id}", plan);
        });
        meal.MapPut("/{id:int}", (int clientId, int id, SaveMealPlanRequest req, ClaimsPrincipal p, NutritionService svc) => svc.UpdatePlanAsync(p, clientId, id, req));
        meal.MapPost("/{id:int}/activate", (int clientId, int id, ClaimsPrincipal p, NutritionService svc) => svc.ActivatePlanAsync(p, clientId, id));

        // --- Diario alimentare ---
        var log = clients.MapGroup("/{clientId:int}/food-log").WithTags("Diario alimentare");
        log.MapGet("/", (int clientId, DateOnly? date, ClaimsPrincipal p, NutritionService svc) => svc.DayAsync(p, clientId, date));
        log.MapPost("/", async (int clientId, FoodLogRequest req, ClaimsPrincipal p, NutritionService svc) =>
        {
            var e = await svc.AddEntryAsync(p, clientId, req);
            return Results.Created($"/api/clients/{clientId}/food-log?date={e.Date:yyyy-MM-dd}", e);
        });
        log.MapPost("/copy-meal", (int clientId, CopyMealRequest req, ClaimsPrincipal p, NutritionService svc) => svc.CopyMealAsync(p, clientId, req));
        log.MapDelete("/{id:int}", async (int clientId, int id, ClaimsPrincipal p, NutritionService svc) =>
        {
            await svc.DeleteEntryAsync(p, clientId, id);
            return Results.NoContent();
        });
        log.MapGet("/trend", (int clientId, ClaimsPrincipal p, NutritionService svc, int days = 14) => svc.TrendAsync(p, clientId, days));

        // --- Schede di allenamento ---
        var workout = clients.MapGroup("/{clientId:int}/workout-plans").WithTags("Schede di allenamento");
        workout.MapGet("/", (int clientId, ClaimsPrincipal p, TrainingService svc) => svc.PlansAsync(p, clientId));
        workout.MapGet("/active", async (int clientId, ClaimsPrincipal p, TrainingService svc) =>
            await svc.ActivePlanAsync(p, clientId) is { } plan ? Results.Ok(plan) : Results.NoContent());
        workout.MapGet("/{id:int}", (int clientId, int id, ClaimsPrincipal p, TrainingService svc) => svc.PlanAsync(p, clientId, id));
        workout.MapPost("/", async (int clientId, SaveWorkoutPlanRequest req, ClaimsPrincipal p, TrainingService svc) =>
        {
            var plan = await svc.CreatePlanAsync(p, clientId, req);
            return Results.Created($"/api/clients/{clientId}/workout-plans/{plan.Id}", plan);
        });
        workout.MapPut("/{id:int}", (int clientId, int id, SaveWorkoutPlanRequest req, ClaimsPrincipal p, TrainingService svc) => svc.UpdatePlanAsync(p, clientId, id, req));
        workout.MapPost("/{id:int}/activate", (int clientId, int id, ClaimsPrincipal p, TrainingService svc) => svc.ActivatePlanAsync(p, clientId, id));

        // --- Allenamenti svolti e progressi ---
        var sessions = clients.MapGroup("/{clientId:int}/sessions").WithTags("Allenamenti svolti");
        sessions.MapGet("/", (int clientId, ClaimsPrincipal p, TrainingService svc, int take = 30) => svc.SessionsAsync(p, clientId, take));
        sessions.MapPost("/", async (int clientId, SaveSessionRequest req, ClaimsPrincipal p, TrainingService svc) =>
        {
            var s = await svc.CreateSessionAsync(p, clientId, req);
            return Results.Created($"/api/clients/{clientId}/sessions", s);
        });
        sessions.MapDelete("/{id:int}", async (int clientId, int id, ClaimsPrincipal p, TrainingService svc) =>
        {
            await svc.DeleteSessionAsync(p, clientId, id);
            return Results.NoContent();
        });
        clients.MapGet("/{clientId:int}/progress/exercises", (int clientId, ClaimsPrincipal p, TrainingService svc) => svc.TrackedExercisesAsync(p, clientId))
            .WithTags("Allenamenti svolti");
        clients.MapGet("/{clientId:int}/progress/exercises/{exerciseId:int}", (int clientId, int exerciseId, ClaimsPrincipal p, TrainingService svc) =>
            svc.ExerciseProgressAsync(p, clientId, exerciseId)).WithTags("Allenamenti svolti");

        // --- Banche dati ---
        var foods = api.MapGroup("/foods").WithTags("Alimenti").RequireAuthorization();
        foods.MapGet("/", (ClaimsPrincipal p, NutritionService svc, string? q, FoodCategory? category) => svc.FoodsAsync(p, q, category));
        foods.MapPost("/", async (FoodRequest req, ClaimsPrincipal p, NutritionService svc) =>
        {
            var f = await svc.CreateFoodAsync(p, req);
            return Results.Created($"/api/foods/{f.Id}", f);
        }).RequireAuthorization(Policies.Professional);

        var exercises = api.MapGroup("/exercises").WithTags("Esercizi").RequireAuthorization();
        exercises.MapGet("/", (ClaimsPrincipal p, TrainingService svc) => svc.ExercisesAsync(p));
        exercises.MapPost("/", async (ExerciseRequest req, ClaimsPrincipal p, TrainingService svc) =>
        {
            var e = await svc.CreateExerciseAsync(p, req);
            return Results.Created($"/api/exercises/{e.Id}", e);
        }).RequireAuthorization(Policies.Professional);

        // --- Demo ---
        api.MapPost("/demo/reset", async (DemoSeeder seeder) =>
        {
            await seeder.ResetAsync();
            return Results.NoContent();
        }).WithTags("Demo").RequireAuthorization(Policies.Professional).RequireRateLimiting("reset");
    }
}

/// <summary>
/// Valida i DataAnnotations dei body (le Minimal API non lo fanno da sole), anche negli elenchi annidati
/// come i pasti di un piano o gli esercizi di una scheda.
/// </summary>
public class ValidationFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        foreach (var arg in ctx.Arguments)
        {
            if (!IsRequest(arg)) continue;
            var errors = new Dictionary<string, string[]>();
            Validate(arg!, "", errors);
            if (errors.Count > 0) return Results.ValidationProblem(errors);
        }
        return await next(ctx);
    }

    private static bool IsRequest(object? o) =>
        o is not null && o.GetType().Namespace == typeof(ValidationFilter).Namespace && o.GetType().Name.EndsWith("Request");

    private static void Validate(object obj, string prefix, Dictionary<string, string[]> errors)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(obj, new ValidationContext(obj), results, validateAllProperties: true);
        foreach (var g in results.GroupBy(r => r.MemberNames.FirstOrDefault() ?? ""))
            errors[prefix + g.Key] = g.Select(r => r.ErrorMessage ?? "Valore non valido").ToArray();

        foreach (var prop in obj.GetType().GetProperties())
        {
            if (prop.GetValue(obj) is not IList list || prop.PropertyType == typeof(string)) continue;
            for (var i = 0; i < list.Count; i++)
                if (IsRequest(list[i])) Validate(list[i]!, $"{prefix}{prop.Name}[{i}].", errors);
        }
    }
}
