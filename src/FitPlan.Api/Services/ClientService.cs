using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Services;

public class ClientService(FitPlanDbContext db, AccessGuard guard, PasswordService passwords, TimeProvider clock)
{
    /// <summary>Limite della demo, per evitare che il database pubblico cresca senza controllo.</summary>
    public const int MaxClientsPerProfessional = 40;

    public async Task<IReadOnlyList<ClientListItemDto>> ListAsync(ClaimsPrincipal p)
    {
        var proId = p.UserId();
        var clients = await db.Clients.AsNoTracking().Include(c => c.User)
            .Where(c => c.ProfessionalId == proId && !c.IsArchived)
            .OrderBy(c => c.User.FullName).ToListAsync();
        return await BuildListAsync(clients);
    }

    private async Task<List<ClientListItemDto>> BuildListAsync(List<Client> clients)
    {
        var ids = clients.Select(c => c.Id).ToList();
        var today = guard.Today;
        var since7 = today.AddDays(-6);

        var measures = await db.Measurements.AsNoTracking().Where(m => ids.Contains(m.ClientId))
            .Select(m => new { m.ClientId, m.Date, m.WeightKg }).ToListAsync();
        var sessions = await db.Sessions.AsNoTracking().Where(s => ids.Contains(s.ClientId))
            .GroupBy(s => s.ClientId)
            .Select(g => new { ClientId = g.Key, Last = g.Max(s => s.Date), Recent = g.Count(s => s.Date >= since7) })
            .ToListAsync();
        var foodLast = await db.FoodLog.AsNoTracking().Where(f => ids.Contains(f.ClientId))
            .GroupBy(f => f.ClientId).Select(g => new { ClientId = g.Key, Last = g.Max(f => f.Date) }).ToListAsync();
        var food7 = await db.FoodLog.AsNoTracking().Include(f => f.Food)
            .Where(f => ids.Contains(f.ClientId) && f.Date >= since7 && f.Date <= today).ToListAsync();
        var mealPlans = await db.MealPlans.AsNoTracking().Where(m => ids.Contains(m.ClientId) && m.IsActive)
            .Select(m => new { m.ClientId, m.TargetKcal }).ToListAsync();
        var workoutPlans = await db.WorkoutPlans.AsNoTracking().Where(w => ids.Contains(w.ClientId) && w.IsActive)
            .Select(w => new { w.ClientId, Days = w.Days.Count }).ToListAsync();

        return clients.Select(c =>
        {
            var ms = measures.Where(m => m.ClientId == c.Id).OrderBy(m => m.Date).ToList();
            var s = sessions.FirstOrDefault(x => x.ClientId == c.Id);
            var fl = foodLast.FirstOrDefault(x => x.ClientId == c.Id);
            var days = food7.Where(f => f.ClientId == c.Id).GroupBy(f => f.Date).ToList();
            int? avgKcal = days.Count > 0 ? (int)Math.Round(days.Average(g => g.Totals().Kcal)) : null;
            var target = mealPlans.FirstOrDefault(x => x.ClientId == c.Id)?.TargetKcal;
            var planned = workoutPlans.FirstOrDefault(x => x.ClientId == c.Id)?.Days ?? 0;
            DateOnly?[] candidates = [ms.LastOrDefault()?.Date, s?.Last, fl?.Last];
            var last = candidates.Where(d => d is not null).Max();

            var alerts = new List<string>();
            if (last is null || last.Value < today.AddDays(-4))
                alerts.Add(last is null ? "Nessuna registrazione" : $"Nessuna registrazione da {today.DayNumber - last.Value.DayNumber} giorni");
            if (planned > 0 && (s?.Recent ?? 0) * 2 < planned)
                alerts.Add("Allenamenti sotto la scheda");
            if (avgKcal is not null && target is not null && days.Count >= 3 && Math.Abs(avgKcal.Value - target.Value) > target.Value * 0.15)
                alerts.Add(avgKcal > target ? "Calorie sopra l'obiettivo" : "Calorie sotto l'obiettivo");
            if (target is null) alerts.Add("Nessun piano alimentare attivo");
            if (planned == 0) alerts.Add("Nessuna scheda di allenamento attiva");

            return new ClientListItemDto(c.Id, c.User.FullName, c.User.Email, c.Goal, Nutrition.Age(c.BirthDate, today), c.StartDate,
                ms.LastOrDefault()?.WeightKg, ms.Count >= 2 ? Math.Round(ms[^1].WeightKg - ms[0].WeightKg, 1) : null,
                c.TargetWeightKg, last, s?.Recent ?? 0, planned, days.Count, avgKcal, target, alerts);
        }).ToList();
    }

    public async Task<ClientDetailDto> GetAsync(ClaimsPrincipal p, int id)
    {
        var c = await guard.ClientAsync(p, id);
        var latest = await db.Measurements.AsNoTracking().Where(m => m.ClientId == id)
            .OrderByDescending(m => m.Date).FirstOrDefaultAsync();
        var estimate = latest is null ? null
            : Nutrition.Estimate(c.Sex, latest.WeightKg, c.HeightCm, c.BirthDate, c.ActivityLevel, c.Goal, guard.Today, latest.BodyFatPct);
        return new ClientDetailDto(c.Id, c.User.FullName, c.User.Email, c.Sex, c.BirthDate, Nutrition.Age(c.BirthDate, guard.Today),
            c.HeightCm, c.ActivityLevel, c.Goal, c.TargetWeightKg, c.Notes, c.StartDate, c.Professional.ToPerson(),
            latest?.ToDto(c.HeightCm), estimate);
    }

    public async Task<ClientDetailDto> CreateAsync(ClaimsPrincipal p, CreateClientRequest req)
    {
        var proId = p.UserId();
        ValidateBirthDate(req.BirthDate);
        if (await db.Clients.CountAsync(c => c.ProfessionalId == proId) >= MaxClientsPerProfessional)
            throw DomainException.Invalid($"La demo consente al massimo {MaxClientsPerProfessional} clienti per professionista");
        var email = req.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            throw new DomainException(409, "Esiste già un utente con questa email");

        var now = clock.GetUtcNow();
        var user = new User { Email = email, FullName = req.FullName.Trim(), Role = UserRole.Client, CreatedAt = now };
        // Nella demo il cliente creato non riceve un invito: la password casuale non viene mostrata a nessuno.
        user.PasswordHash = passwords.Hash(user, Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)));
        var client = new Client
        {
            User = user, ProfessionalId = proId, Sex = req.Sex, BirthDate = req.BirthDate, HeightCm = req.HeightCm,
            ActivityLevel = req.ActivityLevel, Goal = req.Goal, TargetWeightKg = req.TargetWeightKg,
            Notes = Clean(req.Notes), StartDate = guard.Today,
        };
        client.Measurements.Add(new Measurement { Date = guard.Today, WeightKg = Math.Round(req.InitialWeightKg, 1), RecordedById = proId });
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        return await GetAsync(p, client.Id);
    }

    public async Task<ClientDetailDto> UpdateAsync(ClaimsPrincipal p, int id, UpdateClientRequest req)
    {
        var c = await guard.ClientAsync(p, id, professionalOnly: true);
        ValidateBirthDate(req.BirthDate);
        c.User.FullName = req.FullName.Trim();
        c.Sex = req.Sex;
        c.BirthDate = req.BirthDate;
        c.HeightCm = req.HeightCm;
        c.ActivityLevel = req.ActivityLevel;
        c.Goal = req.Goal;
        c.TargetWeightKg = req.TargetWeightKg;
        c.Notes = Clean(req.Notes);
        await db.SaveChangesAsync();
        return await GetAsync(p, id);
    }

    private void ValidateBirthDate(DateOnly birth)
    {
        var age = Nutrition.Age(birth, guard.Today);
        // La demo è pensata per adulti: per i minori servono valutazioni diverse.
        if (age < 18 || age > 100) throw DomainException.Invalid("Il cliente deve avere tra 18 e 100 anni");
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    // --- Misure ---

    public async Task<IReadOnlyList<MeasurementDto>> MeasurementsAsync(ClaimsPrincipal p, int clientId)
    {
        var c = await guard.ClientAsync(p, clientId);
        var list = await db.Measurements.AsNoTracking().Where(m => m.ClientId == clientId).OrderBy(m => m.Date).ToListAsync();
        return list.Select(m => m.ToDto(c.HeightCm)).ToList();
    }

    /// <summary>Una misura per giorno: se esiste già, viene aggiornata.</summary>
    public async Task<MeasurementDto> SaveMeasurementAsync(ClaimsPrincipal p, int clientId, MeasurementRequest req)
    {
        var c = await guard.ClientAsync(p, clientId);
        guard.EnsureValidLogDate(req.Date);
        var m = await db.Measurements.FirstOrDefaultAsync(x => x.ClientId == clientId && x.Date == req.Date);
        if (m is null)
        {
            m = new Measurement { ClientId = clientId, Date = req.Date };
            db.Measurements.Add(m);
        }
        m.WeightKg = Math.Round(req.WeightKg, 1);
        m.WaistCm = Round(req.WaistCm);
        m.HipCm = Round(req.HipCm);
        m.ChestCm = Round(req.ChestCm);
        m.ArmCm = Round(req.ArmCm);
        m.BodyFatPct = Round(req.BodyFatPct);
        m.Notes = Clean(req.Notes);
        m.RecordedById = p.UserId();
        await db.SaveChangesAsync();
        return m.ToDto(c.HeightCm);
    }

    public async Task DeleteMeasurementAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId);
        var m = await db.Measurements.FirstOrDefaultAsync(x => x.Id == id && x.ClientId == clientId)
                ?? throw DomainException.NotFound("Misura");
        if (await db.Measurements.CountAsync(x => x.ClientId == clientId) == 1)
            throw DomainException.Invalid("Serve almeno una misura per calcolare il fabbisogno");
        db.Measurements.Remove(m);
        await db.SaveChangesAsync();
    }

    private static double? Round(double? v) => v is null ? null : Math.Round(v.Value, 1);

    // --- Panoramica e dashboard ---

    public async Task<ClientOverviewDto> OverviewAsync(ClaimsPrincipal p, int clientId)
    {
        var c = await guard.ClientAsync(p, clientId);
        var today = guard.Today;
        var ms = await db.Measurements.AsNoTracking().Where(m => m.ClientId == clientId).OrderBy(m => m.Date).ToListAsync();
        var sessions = await db.Sessions.AsNoTracking().Where(s => s.ClientId == clientId && s.Date >= today.AddDays(-27))
            .Select(s => s.Date).ToListAsync();
        var food = await db.FoodLog.AsNoTracking().Include(f => f.Food)
            .Where(f => f.ClientId == clientId && f.Date >= today.AddDays(-6)).ToListAsync();
        var mealPlan = await db.MealPlans.AsNoTracking().FirstOrDefaultAsync(m => m.ClientId == clientId && m.IsActive);
        var workout = await db.WorkoutPlans.AsNoTracking().Include(w => w.Days).FirstOrDefaultAsync(w => w.ClientId == clientId && w.IsActive);
        var days = food.GroupBy(f => f.Date).ToList();
        var waists = ms.Where(m => m.WaistCm is not null).ToList();

        return new ClientOverviewDto(clientId, ms.LastOrDefault()?.ToDto(c.HeightCm), ms.FirstOrDefault()?.ToDto(c.HeightCm),
            ms.Count >= 2 ? Math.Round(ms[^1].WeightKg - ms[0].WeightKg, 1) : null,
            waists.Count >= 2 ? Math.Round(waists[^1].WaistCm!.Value - waists[0].WaistCm!.Value, 1) : null,
            sessions.Count(d => d >= today.AddDays(-6)), sessions.Count, workout?.Days.Count ?? 0,
            days.Count, days.Count > 0 ? (int)Math.Round(days.Average(g => g.Totals().Kcal)) : null,
            mealPlan?.Targets(), mealPlan?.Name, workout?.Name,
            await RecentActivityAsync([c.Id], 8));
    }

    public async Task<DashboardDto> DashboardAsync(ClaimsPrincipal p)
    {
        var list = await ListAsync(p);
        var ids = list.Select(c => c.Id).ToList();
        var today = guard.Today;
        return new DashboardDto(list.Count,
            list.Count(c => c.LastActivity >= today.AddDays(-6)),
            list.Sum(c => c.SessionsLast7Days),
            list.Count(c => c.Alerts.Count > 0),
            list, await RecentActivityAsync(ids, 12));
    }

    /// <summary>Ultime registrazioni dei clienti, per il colpo d'occhio del professionista.</summary>
    private async Task<IReadOnlyList<ActivityDto>> RecentActivityAsync(List<int> clientIds, int take)
    {
        var names = await db.Clients.AsNoTracking().Where(c => clientIds.Contains(c.Id))
            .Select(c => new { c.Id, c.User.FullName }).ToDictionaryAsync(c => c.Id, c => c.FullName);
        var sessions = await db.Sessions.AsNoTracking().Where(s => clientIds.Contains(s.ClientId))
            .OrderByDescending(s => s.Date).ThenByDescending(s => s.Id).Take(take)
            .Select(s => new { s.ClientId, s.Date, s.Title, s.Rpe }).ToListAsync();
        var measures = await db.Measurements.AsNoTracking().Where(m => clientIds.Contains(m.ClientId))
            .OrderByDescending(m => m.Date).Take(take)
            .Select(m => new { m.ClientId, m.Date, m.WeightKg }).ToListAsync();
        var food = await db.FoodLog.AsNoTracking().Where(f => clientIds.Contains(f.ClientId))
            .GroupBy(f => new { f.ClientId, f.Date })
            .Select(g => new { g.Key.ClientId, g.Key.Date, Count = g.Count() })
            .OrderByDescending(g => g.Date).Take(take).ToListAsync();

        return sessions.Select(s => new ActivityDto(s.Date, s.ClientId, names[s.ClientId], "workout",
                    $"Allenamento \"{s.Title}\"" + (s.Rpe is null ? "" : $", fatica {s.Rpe}/10")))
            .Concat(measures.Select(m => new ActivityDto(m.Date, m.ClientId, names[m.ClientId], "measurement", $"Peso {m.WeightKg.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',')} kg")))
            .Concat(food.Select(f => new ActivityDto(f.Date, f.ClientId, names[f.ClientId], "food",
                    $"Diario alimentare: {f.Count} {(f.Count == 1 ? "alimento" : "alimenti")}")))
            .OrderByDescending(a => a.Date).ThenBy(a => a.Kind).Take(take).ToList();
    }
}
