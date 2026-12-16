using System.Net;
using System.Net.Http.Json;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;

namespace FitPlan.Tests;

public class ApiTests
{
    private const int Luca = FitPlanApp.LucaId;

    [Fact]
    public async Task Demo_accounts_can_log_in_and_wrong_password_is_refused()
    {
        using var app = new FitPlanApp();
        var me = await (await app.Client()).GetJsonAsync<MeDto>("/api/auth/me");
        Assert.Equal(UserRole.Client, me.Role);
        Assert.Equal(Luca, me.ClientId);

        var res = await app.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = "coach@demo.it", password = "sbagliata" });
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Dashboard_lists_the_coach_clients_with_alerts()
    {
        using var app = new FitPlanApp();
        var d = await (await app.Coach()).GetJsonAsync<DashboardDto>("/api/dashboard");
        Assert.Equal(6, d.Clients);
        Assert.Contains(d.ClientList, c => c.FullName == "Luca Moretti" && c.CurrentWeightKg < 86);
        // Il cliente appena arrivato non ha ancora piano né scheda: la dashboard lo segnala.
        var nuovo = d.ClientList.Single(c => c.FullName == "Alessandro Galli");
        Assert.Contains("Nessun piano alimentare attivo", nuovo.Alerts);
        Assert.NotEmpty(d.RecentActivity);
    }

    [Fact]
    public async Task Client_detail_includes_an_energy_estimate()
    {
        using var app = new FitPlanApp();
        var c = await (await app.Coach()).GetJsonAsync<ClientDetailDto>($"/api/clients/{Luca}");
        Assert.NotNull(c.Estimate);
        Assert.InRange(c.Estimate!.TargetKcal, 1500, 3500);
        Assert.True(c.Estimate.TargetKcal < c.Estimate.Tdee); // obiettivo dimagrimento → deficit
    }

    [Fact]
    public async Task Seeded_meal_plan_is_close_to_its_targets()
    {
        using var app = new FitPlanApp();
        var plan = await (await app.Client()).GetJsonAsync<MealPlanDto>($"/api/clients/{Luca}/meal-plans/active");
        Assert.InRange(plan.Totals.Kcal, plan.Targets.Kcal * 0.9, plan.Targets.Kcal * 1.1);
        Assert.Equal(5, plan.Meals.Count);
        Assert.InRange(plan.Meals.Sum(m => m.Macros.Kcal), plan.Totals.Kcal - 3, plan.Totals.Kcal + 3); // arrotondamenti per pasto
    }

    [Fact]
    public async Task New_meal_plan_becomes_the_active_one_and_totals_are_computed()
    {
        using var app = new FitPlanApp();
        var coach = await app.Coach();
        var foods = await coach.GetJsonAsync<List<FoodDto>>("/api/foods?q=pasta%20di%20semola");
        var pasta = foods.Single();
        var req = new SaveMealPlanRequest("Piano di prova", new DateOnly(2026, 12, 1), 2000, 120, 250, 60,
            [new MealPlanItemRequest(MealType.Lunch, pasta.Id, 100)]);

        var created = await (await coach.PostJsonAsync($"/api/clients/{Luca}/meal-plans", req)).ReadAsync<MealPlanDto>();

        Assert.True(created.IsActive);
        Assert.Equal(Math.Round(pasta.Kcal), created.Totals.Kcal);
        var plans = await coach.GetJsonAsync<List<MealPlanSummaryDto>>($"/api/clients/{Luca}/meal-plans");
        Assert.Single(plans, p => p.IsActive);
    }

    [Fact]
    public async Task Nested_validation_reports_the_wrong_item()
    {
        using var app = new FitPlanApp();
        var req = new SaveMealPlanRequest("Piano", new DateOnly(2026, 12, 1), 2000, 120, 250, 60,
            [new MealPlanItemRequest(MealType.Lunch, 1, 100), new MealPlanItemRequest(MealType.Dinner, 1, 0)]);
        var res = await (await app.Coach()).PostJsonAsync($"/api/clients/{Luca}/meal-plans", req);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains("Items[1].Grams", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Client_logs_a_whole_meal_from_the_plan()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var before = await client.GetJsonAsync<FoodLogDayDto>($"/api/clients/{Luca}/food-log?date={yesterday:yyyy-MM-dd}");
        var plan = await client.GetJsonAsync<MealPlanDto>($"/api/clients/{Luca}/meal-plans/active");

        var after = await (await client.PostJsonAsync($"/api/clients/{Luca}/food-log/copy-meal",
            new CopyMealRequest(yesterday, MealType.Breakfast))).ReadAsync<FoodLogDayDto>();

        Assert.Equal(before.Entries.Count + plan.Items.Count(i => i.Meal == MealType.Breakfast), after.Entries.Count);
    }

    [Fact]
    public async Task Future_dates_are_refused_in_the_diary()
    {
        using var app = new FitPlanApp();
        var res = await (await app.Client()).PostJsonAsync($"/api/clients/{Luca}/food-log",
            new FoodLogRequest(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(3), MealType.Lunch, 1, 100));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task Logged_workout_raises_the_target_of_the_day()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-30);
        var before = await client.GetJsonAsync<FoodLogDayDto>($"/api/clients/{Luca}/food-log?date={day:yyyy-MM-dd}");
        var squat = (await client.GetJsonAsync<List<ExerciseDto>>("/api/exercises")).Single(e => e.Name == "Squat con bilanciere");

        await (await client.PostJsonAsync($"/api/clients/{Luca}/sessions",
            new SaveSessionRequest(day, null, [new SessionSetRequest(squat.Id, 8, 70)], "Seduta extra", 60, 7))).ReadAsync<SessionDto>();

        var after = await client.GetJsonAsync<FoodLogDayDto>($"/api/clients/{Luca}/food-log?date={day:yyyy-MM-dd}");
        Assert.True(after.WorkoutKcal > before.WorkoutKcal);
        Assert.Equal(after.BaseTargets!.Kcal + after.WorkoutKcal, after.Targets!.Kcal);
    }

    [Fact]
    public async Task Session_numbers_sets_and_feeds_the_progress_chart()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        var plan = await client.GetJsonAsync<WorkoutPlanDto>($"/api/clients/{Luca}/workout-plans/active");
        var day = plan.Days[0];
        var ex = day.Exercises[0].Exercise;

        var s = await (await client.PostJsonAsync($"/api/clients/{Luca}/sessions", new SaveSessionRequest(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1), day.Id,
            [new SessionSetRequest(ex.Id, 8, 100), new SessionSetRequest(ex.Id, 6, 100)], DurationMinutes: 50, Rpe: 8))).ReadAsync<SessionDto>();

        Assert.Equal(day.Name, s.Title);
        Assert.Equal([1, 2], s.Sets.Select(x => x.SetNumber));
        Assert.Equal(1400, s.VolumeKg);
        var progress = await client.GetJsonAsync<ExerciseProgressDto>($"/api/clients/{Luca}/progress/exercises/{ex.Id}");
        Assert.Contains(progress.Points, p => p.BestWeightKg == 100 && p.EstimatedOneRepMax == 126.7);
    }

    [Fact]
    public async Task Updating_a_workout_plan_keeps_the_history_linked()
    {
        using var app = new FitPlanApp();
        var coach = await app.Coach();
        var plan = await coach.GetJsonAsync<WorkoutPlanDto>($"/api/clients/{Luca}/workout-plans/active");
        var req = new SaveWorkoutPlanRequest(plan.Name + " (rev.)", plan.StartDate, plan.WeeksDuration,
            plan.Days.Select(d => new WorkoutDayRequest(d.Name,
                d.Exercises.Select(x => new WorkoutExerciseRequest(x.Exercise.Id, x.Sets + 1, x.Reps, x.RestSeconds, x.TargetKg)).ToList())).ToList());

        var updated = await (await coach.PutJsonAsync($"/api/clients/{Luca}/workout-plans/{plan.Id}", req)).ReadAsync<WorkoutPlanDto>();

        Assert.Equal(plan.Days.Select(d => d.Id), updated.Days.Select(d => d.Id));
        var sessions = await coach.GetJsonAsync<List<SessionDto>>($"/api/clients/{Luca}/sessions");
        Assert.Contains(sessions, s => s.WorkoutDayId == plan.Days[0].Id);
    }

    [Fact]
    public async Task Measurement_on_the_same_day_is_updated_not_duplicated()
    {
        using var app = new FitPlanApp();
        var client = await app.Client();
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2);
        var before = (await client.GetJsonAsync<List<MeasurementDto>>($"/api/clients/{Luca}/measurements")).Count;
        await (await client.PostJsonAsync($"/api/clients/{Luca}/measurements", new MeasurementRequest(day, 81.0, 89))).ReadAsync<MeasurementDto>();
        await (await client.PostJsonAsync($"/api/clients/{Luca}/measurements", new MeasurementRequest(day, 80.8, 88.5))).ReadAsync<MeasurementDto>();
        var after = await client.GetJsonAsync<List<MeasurementDto>>($"/api/clients/{Luca}/measurements");
        Assert.Equal(before + 1, after.Count);
        Assert.Equal(80.8, after.Single(m => m.Date == day).WeightKg);
    }

    [Fact]
    public async Task Coach_creates_a_client_with_a_first_measurement()
    {
        using var app = new FitPlanApp();
        var coach = await app.Coach();
        var c = await (await coach.PostJsonAsync("/api/clients", new CreateClientRequest("nuovo@demo.it", "Nuovo Cliente", Sex.Female,
            new DateOnly(1990, 5, 10), 170, ActivityLevel.Light, Goal.Maintain, 64.5))).ReadAsync<ClientDetailDto>();
        Assert.Equal(64.5, c.LatestMeasurement!.WeightKg);
        Assert.NotNull(c.Estimate);

        var minor = await coach.PostJsonAsync("/api/clients", new CreateClientRequest("minore@demo.it", "Minorenne", Sex.Male,
            DateOnly.FromDateTime(DateTime.UtcNow).AddYears(-15), 170, ActivityLevel.Light, Goal.Maintain, 60));
        Assert.Equal(HttpStatusCode.BadRequest, minor.StatusCode);
    }

    [Fact]
    public async Task Demo_reset_restores_the_initial_data()
    {
        using var app = new FitPlanApp();
        var coach = await app.Coach();
        await (await coach.PostJsonAsync("/api/clients", new CreateClientRequest("temp@demo.it", "Temporaneo", Sex.Male,
            new DateOnly(1990, 1, 1), 180, ActivityLevel.Light, Goal.Maintain, 80))).ReadAsync<ClientDetailDto>();

        Assert.Equal(HttpStatusCode.NoContent, (await coach.PostAsync("/api/demo/reset", null)).StatusCode);

        var d = await (await app.Coach()).GetJsonAsync<DashboardDto>("/api/dashboard");
        Assert.Equal(6, d.Clients);
    }
}
