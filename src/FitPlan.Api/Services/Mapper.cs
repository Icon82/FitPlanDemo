using FitPlan.Api.Domain;
using FitPlan.Api.Endpoints;

namespace FitPlan.Api.Services;

public static class Mapper
{
    public static FoodDto ToDto(this Food f) => new(f.Id, f.Name, f.Category, f.Kcal, f.Protein, f.Carbs, f.Fat, f.Fiber, f.OwnerId is not null);

    public static ExerciseDto ToDto(this Exercise e) => new(e.Id, e.Name, e.MuscleGroup, e.Equipment, e.OwnerId is not null);

    public static MeasurementDto ToDto(this Measurement m, int heightCm) =>
        new(m.Id, m.Date, m.WeightKg, m.WaistCm, m.HipCm, m.ChestCm, m.ArmCm, m.BodyFatPct, m.Notes,
            Math.Round(m.WeightKg / Math.Pow(heightCm / 100.0, 2), 1));

    public static TargetsDto Targets(this MealPlan p) => new(p.TargetKcal, p.TargetProtein, p.TargetCarbs, p.TargetFat);

    public static MeDto ToMe(this User u, int? clientId) => new(u.Id, u.Email, u.FullName, u.Role, u.Title, clientId);

    public static PersonDto ToPerson(this User u) => new(u.Id, u.FullName, u.Title);

    public static Macros Totals(this IEnumerable<MealPlanItem> items) =>
        items.Aggregate(Macros.Zero, (acc, i) => acc + Macros.Of(i.Food, i.Grams));

    public static Macros Totals(this IEnumerable<FoodLogEntry> items) =>
        items.Aggregate(Macros.Zero, (acc, i) => acc + Macros.Of(i.Food, i.Grams));

    public static MealPlanDto ToDto(this MealPlan p)
    {
        var items = p.Items.OrderBy(i => i.Meal).ThenBy(i => i.Position).ToList();
        var meals = items.GroupBy(i => i.Meal)
            .Select(g => new MealTotalsDto(g.Key, MacrosDto.From(g.Totals()))).ToList();
        return new MealPlanDto(p.Id, p.ClientId, p.Name, p.IsActive, p.StartDate, p.Targets(), p.Notes, p.UpdatedAt,
            items.Select(i => new MealPlanItemDto(i.Id, i.Meal, i.Food.ToDto(), i.Grams, MacrosDto.From(Macros.Of(i.Food, i.Grams)))).ToList(),
            meals, MacrosDto.From(items.Totals()));
    }

    public static FoodLogEntryDto ToDto(this FoodLogEntry e) =>
        new(e.Id, e.Date, e.Meal, e.Food.ToDto(), e.Grams, MacrosDto.From(Macros.Of(e.Food, e.Grams)));

    public static SessionDto ToDto(this WorkoutSession s) =>
        new(s.Id, s.Date, s.Title, s.WorkoutDayId, s.DurationMinutes, s.Rpe, s.Notes,
            Math.Round(s.Sets.Sum(x => x.Reps * x.WeightKg)),
            s.Sets.OrderBy(x => x.Id).Select(x => new SessionSetDto(x.ExerciseId, x.Exercise.Name, x.SetNumber, x.Reps, x.WeightKg)).ToList());
}
