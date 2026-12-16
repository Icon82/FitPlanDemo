using System.Security.Claims;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Services;

public class TrainingService(FitPlanDbContext db, AccessGuard guard, TimeProvider clock)
{
    public const int MaxCustomExercises = 100;

    // --- Esercizi ---

    public async Task<IReadOnlyList<ExerciseDto>> ExercisesAsync(ClaimsPrincipal p)
    {
        var ownerId = await VisibleOwnerAsync(p);
        var list = await db.Exercises.AsNoTracking().Where(e => e.OwnerId == null || e.OwnerId == ownerId)
            .OrderBy(e => e.MuscleGroup).ThenBy(e => e.Name).ToListAsync();
        return list.Select(e => e.ToDto()).ToList();
    }

    public async Task<ExerciseDto> CreateExerciseAsync(ClaimsPrincipal p, ExerciseRequest req)
    {
        var proId = p.UserId();
        if (await db.Exercises.CountAsync(e => e.OwnerId == proId) >= MaxCustomExercises)
            throw DomainException.Invalid($"La demo consente al massimo {MaxCustomExercises} esercizi personalizzati");
        var e = new Exercise { Name = req.Name.Trim(), MuscleGroup = req.MuscleGroup, Equipment = req.Equipment.Trim(), OwnerId = proId };
        db.Exercises.Add(e);
        await db.SaveChangesAsync();
        return e.ToDto();
    }

    private async Task<int> VisibleOwnerAsync(ClaimsPrincipal p)
    {
        if (p.IsProfessional()) return p.UserId();
        var uid = p.UserId();
        return await db.Clients.Where(c => c.UserId == uid).Select(c => c.ProfessionalId).FirstOrDefaultAsync();
    }

    private async Task EnsureExercisesUsableAsync(IEnumerable<int> ids, int professionalId)
    {
        var wanted = ids.Distinct().ToList();
        var ok = await db.Exercises.Where(e => wanted.Contains(e.Id) && (e.OwnerId == null || e.OwnerId == professionalId))
            .Select(e => e.Id).ToListAsync();
        var missing = wanted.Except(ok).ToList();
        if (missing.Count > 0) throw DomainException.Invalid($"Esercizio {missing[0]} non disponibile");
    }

    // --- Schede ---

    public async Task<IReadOnlyList<WorkoutPlanSummaryDto>> PlansAsync(ClaimsPrincipal p, int clientId)
    {
        await guard.ClientAsync(p, clientId);
        return await db.WorkoutPlans.AsNoTracking().Where(w => w.ClientId == clientId)
            .OrderByDescending(w => w.IsActive).ThenByDescending(w => w.StartDate)
            .Select(w => new WorkoutPlanSummaryDto(w.Id, w.Name, w.IsActive, w.StartDate, w.WeeksDuration, w.Days.Count, w.UpdatedAt))
            .ToListAsync();
    }

    public async Task<WorkoutPlanDto?> ActivePlanAsync(ClaimsPrincipal p, int clientId)
    {
        await guard.ClientAsync(p, clientId);
        var id = await db.WorkoutPlans.Where(w => w.ClientId == clientId && w.IsActive).Select(w => (int?)w.Id).FirstOrDefaultAsync();
        return id is null ? null : await PlanAsync(p, clientId, id.Value);
    }

    public async Task<WorkoutPlanDto> PlanAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId);
        var plan = await db.WorkoutPlans.AsNoTracking()
                       .Include(w => w.Days).ThenInclude(d => d.Exercises).ThenInclude(x => x.Exercise)
                       .AsSplitQuery()
                       .FirstOrDefaultAsync(w => w.Id == id && w.ClientId == clientId)
                   ?? throw DomainException.NotFound("Scheda");

        // Ultima prestazione di ogni esercizio: il cliente vede da che carico ripartire.
        var exerciseIds = plan.Days.SelectMany(d => d.Exercises).Select(x => x.ExerciseId).Distinct().ToList();
        var sets = await db.SessionSets.AsNoTracking()
            .Join(db.Sessions.Where(s => s.ClientId == clientId), x => x.WorkoutSessionId, s => s.Id, (x, s) => new { x.ExerciseId, x.Reps, x.WeightKg, s.Date, x.Id })
            .Where(x => exerciseIds.Contains(x.ExerciseId)).ToListAsync();
        var last = sets.GroupBy(x => x.ExerciseId).ToDictionary(g => g.Key, g =>
        {
            var date = g.Max(x => x.Date);
            var best = g.Where(x => x.Date == date).OrderByDescending(x => x.WeightKg).ThenByDescending(x => x.Reps).First();
            return new LastPerformanceDto(date, best.Reps, best.WeightKg);
        });

        return new WorkoutPlanDto(plan.Id, plan.ClientId, plan.Name, plan.IsActive, plan.StartDate, plan.WeeksDuration, plan.Notes, plan.UpdatedAt,
            plan.Days.OrderBy(d => d.Position).Select(d => new WorkoutDayDto(d.Id, d.Name,
                d.Exercises.OrderBy(x => x.Position).Select(x => new WorkoutExerciseDto(x.Id, x.Exercise.ToDto(), x.Sets, x.Reps,
                    x.RestSeconds, x.TargetKg, x.Notes, last.GetValueOrDefault(x.ExerciseId))).ToList())).ToList());
    }

    public async Task<WorkoutPlanDto> CreatePlanAsync(ClaimsPrincipal p, int clientId, SaveWorkoutPlanRequest req)
    {
        var client = await guard.ClientAsync(p, clientId, professionalOnly: true);
        if (await db.WorkoutPlans.CountAsync(w => w.ClientId == clientId) >= 20)
            throw DomainException.Invalid("La demo consente al massimo 20 schede per cliente");
        await EnsureExercisesUsableAsync(req.Days.SelectMany(d => d.Exercises).Select(x => x.ExerciseId), client.ProfessionalId);
        var plan = new WorkoutPlan { ClientId = clientId, IsActive = true };
        Apply(plan, req);
        await db.WorkoutPlans.Where(w => w.ClientId == clientId && w.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.IsActive, false));
        db.WorkoutPlans.Add(plan);
        await db.SaveChangesAsync();
        return await PlanAsync(p, clientId, plan.Id);
    }

    /// <summary>
    /// Aggiorna la scheda mantenendo i giorni esistenti (stesso ordine): le sedute già registrate restano
    /// collegate al loro giorno. I giorni in più vengono aggiunti, quelli tolti eliminati.
    /// </summary>
    public async Task<WorkoutPlanDto> UpdatePlanAsync(ClaimsPrincipal p, int clientId, int id, SaveWorkoutPlanRequest req)
    {
        var client = await guard.ClientAsync(p, clientId, professionalOnly: true);
        var plan = await db.WorkoutPlans.Include(w => w.Days).ThenInclude(d => d.Exercises)
                       .FirstOrDefaultAsync(w => w.Id == id && w.ClientId == clientId)
                   ?? throw DomainException.NotFound("Scheda");
        await EnsureExercisesUsableAsync(req.Days.SelectMany(d => d.Exercises).Select(x => x.ExerciseId), client.ProfessionalId);
        Apply(plan, req);
        await db.SaveChangesAsync();
        return await PlanAsync(p, clientId, id);
    }

    public async Task<WorkoutPlanDto> ActivatePlanAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId, professionalOnly: true);
        if (!await db.WorkoutPlans.AnyAsync(w => w.Id == id && w.ClientId == clientId)) throw DomainException.NotFound("Scheda");
        await db.WorkoutPlans.Where(w => w.ClientId == clientId)
            .ExecuteUpdateAsync(s => s.SetProperty(w => w.IsActive, w => w.Id == id));
        return await PlanAsync(p, clientId, id);
    }

    private void Apply(WorkoutPlan plan, SaveWorkoutPlanRequest req)
    {
        plan.Name = req.Name.Trim();
        plan.StartDate = req.StartDate;
        plan.WeeksDuration = req.WeeksDuration;
        plan.Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim();
        plan.UpdatedAt = clock.GetUtcNow();

        var existing = plan.Days.OrderBy(d => d.Position).ToList();
        for (var i = 0; i < req.Days.Count; i++)
        {
            var src = req.Days[i];
            var day = i < existing.Count ? existing[i] : new WorkoutDay();
            if (i >= existing.Count) plan.Days.Add(day);
            day.Name = src.Name.Trim();
            day.Position = i;
            db.WorkoutExercises.RemoveRange(day.Exercises);
            day.Exercises.Clear();
            var pos = 0;
            foreach (var x in src.Exercises)
                day.Exercises.Add(new WorkoutExercise
                {
                    ExerciseId = x.ExerciseId, Position = pos++, Sets = x.Sets, Reps = x.Reps.Trim(), RestSeconds = x.RestSeconds,
                    TargetKg = x.TargetKg, Notes = string.IsNullOrWhiteSpace(x.Notes) ? null : x.Notes.Trim(),
                });
        }
        foreach (var extra in existing.Skip(req.Days.Count))
        {
            plan.Days.Remove(extra);
            db.WorkoutDays.Remove(extra);
        }
    }

    // --- Sedute registrate ---

    public async Task<IReadOnlyList<SessionDto>> SessionsAsync(ClaimsPrincipal p, int clientId, int take)
    {
        await guard.ClientAsync(p, clientId);
        var list = await db.Sessions.AsNoTracking().Include(s => s.Sets).ThenInclude(x => x.Exercise).AsSplitQuery()
            .Where(s => s.ClientId == clientId).OrderByDescending(s => s.Date).ThenByDescending(s => s.Id)
            .Take(Math.Clamp(take, 1, 100)).ToListAsync();
        return list.Select(s => s.ToDto()).ToList();
    }

    public async Task<SessionDto> CreateSessionAsync(ClaimsPrincipal p, int clientId, SaveSessionRequest req)
    {
        var client = await guard.ClientAsync(p, clientId);
        guard.EnsureValidLogDate(req.Date);
        if (await db.Sessions.CountAsync(s => s.ClientId == clientId && s.Date == req.Date) >= 3)
            throw DomainException.Invalid("Massimo 3 allenamenti registrati nello stesso giorno");

        string title;
        if (req.WorkoutDayId is { } dayId)
        {
            var day = await db.WorkoutDays.Where(d => d.Id == dayId)
                .Join(db.WorkoutPlans.Where(w => w.ClientId == clientId), d => d.WorkoutPlanId, w => w.Id, (d, w) => d)
                .FirstOrDefaultAsync() ?? throw DomainException.Invalid("Giorno della scheda non valido");
            title = string.IsNullOrWhiteSpace(req.Title) ? day.Name : req.Title.Trim();
        }
        else title = string.IsNullOrWhiteSpace(req.Title) ? "Allenamento libero" : req.Title.Trim();

        await EnsureExercisesUsableAsync(req.Sets.Select(s => s.ExerciseId), client.ProfessionalId);
        var session = new WorkoutSession
        {
            ClientId = clientId, WorkoutDayId = req.WorkoutDayId, Title = title, Date = req.Date,
            DurationMinutes = req.DurationMinutes, Rpe = req.Rpe, CreatedAt = clock.GetUtcNow(),
            Notes = string.IsNullOrWhiteSpace(req.Notes) ? null : req.Notes.Trim(),
        };
        var counters = new Dictionary<int, int>();
        foreach (var s in req.Sets)
        {
            counters[s.ExerciseId] = counters.GetValueOrDefault(s.ExerciseId) + 1;
            session.Sets.Add(new SessionSet { ExerciseId = s.ExerciseId, SetNumber = counters[s.ExerciseId], Reps = s.Reps, WeightKg = Math.Round(s.WeightKg, 1) });
        }
        db.Sessions.Add(session);
        await db.SaveChangesAsync();
        var saved = await db.Sessions.AsNoTracking().Include(s => s.Sets).ThenInclude(x => x.Exercise).FirstAsync(s => s.Id == session.Id);
        return saved.ToDto();
    }

    public async Task DeleteSessionAsync(ClaimsPrincipal p, int clientId, int id)
    {
        await guard.ClientAsync(p, clientId);
        var s = await db.Sessions.FirstOrDefaultAsync(x => x.Id == id && x.ClientId == clientId) ?? throw DomainException.NotFound("Allenamento");
        db.Sessions.Remove(s);
        await db.SaveChangesAsync();
    }

    // --- Progressi sui carichi ---

    /// <summary>Esercizi con sovraccarico registrati in almeno due sedute: sono quelli su cui ha senso un grafico dei carichi.</summary>
    public async Task<IReadOnlyList<ExerciseDto>> TrackedExercisesAsync(ClaimsPrincipal p, int clientId)
    {
        await guard.ClientAsync(p, clientId);
        var ids = await db.SessionSets.AsNoTracking()
            .Where(x => x.WeightKg > 0)
            .Join(db.Sessions.Where(s => s.ClientId == clientId), x => x.WorkoutSessionId, s => s.Id, (x, s) => new { x.ExerciseId, s.Id })
            .Distinct().GroupBy(x => x.ExerciseId).Where(g => g.Count() >= 2).Select(g => g.Key).ToListAsync();
        var list = await db.Exercises.AsNoTracking().Where(e => ids.Contains(e.Id)).OrderBy(e => e.Name).ToListAsync();
        return list.Select(e => e.ToDto()).ToList();
    }

    public async Task<ExerciseProgressDto> ExerciseProgressAsync(ClaimsPrincipal p, int clientId, int exerciseId)
    {
        var client = await guard.ClientAsync(p, clientId);
        var exercise = await db.Exercises.AsNoTracking()
                           .FirstOrDefaultAsync(e => e.Id == exerciseId && (e.OwnerId == null || e.OwnerId == client.ProfessionalId))
                       ?? throw DomainException.NotFound("Esercizio");
        var sets = await db.SessionSets.AsNoTracking().Where(x => x.ExerciseId == exerciseId)
            .Join(db.Sessions.Where(s => s.ClientId == clientId), x => x.WorkoutSessionId, s => s.Id, (x, s) => new { s.Date, x.Reps, x.WeightKg })
            .ToListAsync();
        var points = sets.GroupBy(x => x.Date).OrderBy(g => g.Key).Select(g =>
        {
            var best = g.OrderByDescending(x => x.WeightKg).ThenByDescending(x => x.Reps).First();
            return new ExerciseProgressPointDto(g.Key, best.WeightKg, best.Reps,
                g.Max(x => Nutrition.EstimatedOneRepMax(x.WeightKg, x.Reps)), Math.Round(g.Sum(x => x.Reps * x.WeightKg)));
        }).ToList();
        return new ExerciseProgressDto(exercise.ToDto(), points);
    }
}
