using System.Security.Claims;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Services;

public class NutritionService(FitPlanDbContext db, AccessGuard guard, TimeProvider clock)
{
    public const int MaxCustomFoods = 200;
    public const int MaxLogEntriesPerDay = 60;

    // --- Alimenti ---

    /// <summary>Database comune più gli alimenti aggiunti dal professionista (per il cliente: quelli del suo professionista).</summary>
    public async Task<IReadOnlyList<FoodDto>> FoodsAsync(ClaimsPrincipal p, string? q, FoodCategory? category)
    {
        var ownerId = await VisibleOwnerAsync(p);
        var query = db.Foods.AsNoTracking().Where(f => f.OwnerId == null || f.OwnerId == ownerId);
        if (category is not null) query = query.Where(f => f.Category == category);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(f => f.Name.ToLower().Contains(term));
        }
        var list = await query.OrderBy(f => f.Name).Take(300).ToListAsync();
        return list.Select(f => f.ToDto()).ToList();
    }

    public async Task<FoodDto> CreateFoodAsync(ClaimsPrincipal p, FoodRequest req)
    {
        var proId = p.UserId();
        if (await db.Foods.CountAsync(f => f.OwnerId == proId) >= MaxCustomFoods)
            throw DomainException.Invalid($"La demo consente al massimo {MaxCustomFoods} alimenti personalizzati");
        if (req.Protein + req.Carbs + req.Fat + req.Fiber > 100.5)
            throw DomainException.Invalid("Proteine, carboidrati, grassi e fibre superano 100 g su 100 g");
        var food = new Food
        {
            Name = req.Name.Trim(), Category = req.Category, Kcal = req.Kcal, Protein = req.Protein,
            Carbs = req.Carbs, Fat = req.Fat, Fiber = req.Fiber, OwnerId = proId,
        };
        db.Foods.Add(food);
        await db.SaveChangesAsync();
        return food.ToDto();
    }

    private async Task<int> VisibleOwnerAsync(ClaimsPrincipal p)
    {
        if (p.IsProfessional()) return p.UserId();
        var uid = p.UserId();
        return await db.Clients.Where(c => c.UserId == uid).Select(c => c.ProfessionalId).FirstOrDefaultAsync();
    }

    private async Task<Food> UsableFoodAsync(int foodId, int professionalId) =>
        await db.Foods.FirstOrDefaultAsync(f => f.Id == foodId && (f.OwnerId == null || f.OwnerId == professionalId))
        ?? throw DomainException.Invalid($"Alimento {foodId} non disponibile");

    // --- Piani alimentari ---

    public async Task<IReadOnlyList<MealPlanSummaryDto>> PlansAsync(ClaimsPrincipal p, int clientId)
    {
        await guard.ClientAsync(p, clientId);
        var plans = await db.MealPlans.AsNoTracking().Include(m => m.Items).ThenInclude(i => i.Food)
            .Where(m => m.ClientId == clientId).OrderByDescending(m => m.IsActive).ThenByDescending(m => m.StartDate).ToListAsync();
        return plans.Select(m => new MealPlanSummaryDto(m.Id, m.Name, m.IsActive, m.StartDate, m.TargetKcal,
            Math.Round(m.Items.Totals().Kcal), m.UpdatedAt)).ToList();
    }

    public async Task<MealPlanDto?> ActivePlanAsync(ClaimsPrincipal p, int clientId)
    {
        await guard.ClientAsync(p, clientId);
        var plan = await LoadPlans().FirstOrDefaultAsync(m => m.ClientId == clientId && m.IsActive);
        return plan?.ToDto();
    }

    public async Task<MealPlanDto> PlanAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId);
        var plan = await LoadPlans().FirstOrDefaultAsync(m => m.Id == id && m.ClientId == clientId)
                   ?? throw DomainException.NotFound("Piano alimentare");
        return plan.ToDto();
    }

    private IQueryable<MealPlan> LoadPlans() =>
        db.MealPlans.AsNoTracking().Include(m => m.Items).ThenInclude(i => i.Food).AsSplitQuery();

    /// <summary>Un nuovo piano diventa subito quello attivo; i precedenti restano nello storico.</summary>
    public async Task<MealPlanDto> CreatePlanAsync(ClaimsPrincipal p, int clientId, SaveMealPlanRequest req)
    {
        var client = await guard.ClientAsync(p, clientId, professionalOnly: true);
        if (await db.MealPlans.CountAsync(m => m.ClientId == clientId) >= 20)
            throw DomainException.Invalid("La demo consente al massimo 20 piani alimentari per cliente");
        var plan = new MealPlan { ClientId = clientId, IsActive = true };
        await ApplyAsync(plan, req, client.ProfessionalId);
        await db.MealPlans.Where(m => m.ClientId == clientId && m.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsActive, false));
        db.MealPlans.Add(plan);
        await db.SaveChangesAsync();
        return await PlanAsync(p, clientId, plan.Id);
    }

    public async Task<MealPlanDto> UpdatePlanAsync(ClaimsPrincipal p, int clientId, int id, SaveMealPlanRequest req)
    {
        var client = await guard.ClientAsync(p, clientId, professionalOnly: true);
        var plan = await db.MealPlans.Include(m => m.Items).FirstOrDefaultAsync(m => m.Id == id && m.ClientId == clientId)
                   ?? throw DomainException.NotFound("Piano alimentare");
        db.MealPlanItems.RemoveRange(plan.Items);
        plan.Items.Clear();
        await ApplyAsync(plan, req, client.ProfessionalId);
        await db.SaveChangesAsync();
        return await PlanAsync(p, clientId, id);
    }

    public async Task<MealPlanDto> ActivatePlanAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId, professionalOnly: true);
        if (!await db.MealPlans.AnyAsync(m => m.Id == id && m.ClientId == clientId)) throw DomainException.NotFound("Piano alimentare");
        await db.MealPlans.Where(m => m.ClientId == clientId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsActive, m => m.Id == id));
        return await PlanAsync(p, clientId, id);
    }

    private async Task ApplyAsync(MealPlan plan, SaveMealPlanRequest req, int professionalId)
    {
        var foodIds = req.Items.Select(i => i.FoodId).Distinct().ToList();
        var allowed = await db.Foods.Where(f => foodIds.Contains(f.Id) && (f.OwnerId == null || f.OwnerId == professionalId))
            .Select(f => f.Id).ToListAsync();
        var missing = foodIds.Except(allowed).ToList();
        if (missing.Count > 0) throw DomainException.Invalid($"Alimento {missing[0]} non disponibile");

        plan.Name = req.Name.Trim();
        plan.StartDate = req.StartDate;
        plan.TargetKcal = req.TargetKcal;
        plan.TargetProtein = req.TargetProtein;
        plan.TargetCarbs = req.TargetCarbs;
        plan.TargetFat = req.TargetFat;
        plan.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        plan.UpdatedAt = clock.GetUtcNow();
        var pos = 0;
        foreach (var i in req.Items)
            plan.Items.Add(new MealPlanItem { Meal = i.Meal, FoodId = i.FoodId, Grams = Math.Round(i.Grams), Position = pos++ });
    }

    // --- Diario alimentare ---

    public async Task<FoodLogDayDto> DayAsync(ClaimsPrincipal p, int clientId, DateOnly? date)
    {
        await guard.ClientAsync(p, clientId);
        var day = date ?? guard.Today;
        var entries = await db.FoodLog.AsNoTracking().Include(f => f.Food)
            .Where(f => f.ClientId == clientId && f.Date == day).OrderBy(f => f.Meal).ThenBy(f => f.Id).ToListAsync();
        var plan = await db.MealPlans.AsNoTracking().FirstOrDefaultAsync(m => m.ClientId == clientId && m.IsActive);
        var workout = (await WorkoutKcalByDayAsync(clientId, day, day)).GetValueOrDefault(day);
        TargetsDto? targets = null;
        if (plan is not null)
        {
            var t = Nutrition.DayTargets(plan.TargetKcal, plan.TargetProtein, plan.TargetCarbs, plan.TargetFat, workout);
            targets = new TargetsDto(t.Kcal, t.Protein, t.Carbs, t.Fat);
        }
        return new FoodLogDayDto(day, entries.Select(e => e.ToDto()).ToList(), MacrosDto.From(entries.Totals()),
            targets, plan?.Targets(), workout);
    }

    public async Task<FoodLogEntryDto> AddEntryAsync(ClaimsPrincipal p, int clientId, FoodLogRequest req)
    {
        var client = await guard.ClientAsync(p, clientId);
        guard.EnsureValidLogDate(req.Date);
        await EnsureRoomAsync(clientId, req.Date, 1);
        var food = await UsableFoodAsync(req.FoodId, client.ProfessionalId);
        var e = new FoodLogEntry { ClientId = clientId, Date = req.Date, Meal = req.Meal, Food = food, Grams = Math.Round(req.Grams), CreatedAt = clock.GetUtcNow() };
        db.FoodLog.Add(e);
        await db.SaveChangesAsync();
        return e.ToDto();
    }

    /// <summary>"Ho mangiato come da piano": copia nel diario tutti gli alimenti del pasto del piano attivo.</summary>
    public async Task<FoodLogDayDto> CopyMealAsync(ClaimsPrincipal p, int clientId, CopyMealRequest req)
    {
        await guard.ClientAsync(p, clientId);
        guard.EnsureValidLogDate(req.Date);
        var plan = await db.MealPlans.AsNoTracking().Include(m => m.Items)
                       .FirstOrDefaultAsync(m => m.ClientId == clientId && m.IsActive)
                   ?? throw DomainException.Invalid("Nessun piano alimentare attivo");
        var items = plan.Items.Where(i => i.Meal == req.Meal).OrderBy(i => i.Position).ToList();
        if (items.Count == 0) throw DomainException.Invalid("Il piano non prevede questo pasto");
        await EnsureRoomAsync(clientId, req.Date, items.Count);
        var now = clock.GetUtcNow();
        db.FoodLog.AddRange(items.Select(i => new FoodLogEntry
            { ClientId = clientId, Date = req.Date, Meal = req.Meal, FoodId = i.FoodId, Grams = i.Grams, CreatedAt = now }));
        await db.SaveChangesAsync();
        return await DayAsync(p, clientId, req.Date);
    }

    public async Task DeleteEntryAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId);
        var deleted = await db.FoodLog.Where(f => f.Id == id && f.ClientId == clientId).ExecuteDeleteAsync();
        if (deleted == 0) throw DomainException.NotFound("Voce del diario");
    }

    private async Task EnsureRoomAsync(int clientId, DateOnly date, int adding)
    {
        if (await db.FoodLog.CountAsync(f => f.ClientId == clientId && f.Date == date) + adding > MaxLogEntriesPerDay)
            throw DomainException.Invalid($"Massimo {MaxLogEntriesPerDay} voci al giorno nel diario");
    }

    /// <summary>Andamento giornaliero di calorie e macro, con l'obiettivo di ogni giorno adattato agli allenamenti.</summary>
    public async Task<NutritionTrendDto> TrendAsync(ClaimsPrincipal p, int clientId, int days)
    {
        await guard.ClientAsync(p, clientId);
        days = Math.Clamp(days, 7, 90);
        var to = guard.Today;
        var from = to.AddDays(-(days - 1));
        var entries = await db.FoodLog.AsNoTracking().Include(f => f.Food)
            .Where(f => f.ClientId == clientId && f.Date >= from && f.Date <= to).ToListAsync();
        var plan = await db.MealPlans.AsNoTracking().FirstOrDefaultAsync(m => m.ClientId == clientId && m.IsActive);
        var workouts = await WorkoutKcalByDayAsync(clientId, from, to);
        var byDay = entries.GroupBy(e => e.Date).ToDictionary(g => g.Key, g => (Totals: g.Totals(), Count: g.Count()));

        var list = new List<NutritionDayDto>();
        for (var d = from; d <= to; d = d.AddDays(1))
        {
            var t = byDay.GetValueOrDefault(d);
            var w = workouts.GetValueOrDefault(d);
            var m = t.Totals.Rounded();
            list.Add(new NutritionDayDto(d, m.Kcal, m.Protein, m.Carbs, m.Fat, t.Count,
                plan is null ? null : plan.TargetKcal + w, w));
        }
        return new NutritionTrendDto(plan?.Targets(), list);
    }

    /// <summary>Dispendio stimato delle sedute registrate, per giorno, con il peso più recente del cliente.</summary>
    private async Task<Dictionary<DateOnly, int>> WorkoutKcalByDayAsync(int clientId, DateOnly from, DateOnly to)
    {
        var weight = await db.Measurements.AsNoTracking().Where(m => m.ClientId == clientId)
            .OrderByDescending(m => m.Date).Select(m => (double?)m.WeightKg).FirstOrDefaultAsync();
        if (weight is null) return [];
        var sessions = await db.Sessions.AsNoTracking()
            .Where(s => s.ClientId == clientId && s.Date >= from && s.Date <= to && s.DurationMinutes != null)
            .Select(s => new { s.Date, s.DurationMinutes, s.Rpe }).ToListAsync();
        return sessions.GroupBy(s => s.Date).ToDictionary(g => g.Key,
            g => g.Sum(s => Nutrition.WorkoutKcal(weight.Value, s.DurationMinutes!.Value, s.Rpe ?? 6)));
    }
}
