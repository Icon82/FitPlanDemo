using System.ComponentModel.DataAnnotations;
using FitPlan.Api.Domain;

namespace FitPlan.Api.Endpoints;

// --- Autenticazione ---
public record LoginRequest([property: Required, EmailAddress, StringLength(200)] string Email, [property: Required, StringLength(200)] string Password);
public record LoginResponse(string Token, DateTimeOffset ExpiresAt, MeDto User);
public record MeDto(int Id, string Email, string FullName, UserRole Role, string? Title, int? ClientId);
public record PersonDto(int Id, string FullName, string? Title);

// --- Valori nutrizionali ---
public record MacrosDto(double Kcal, double Protein, double Carbs, double Fat, double Fiber)
{
    public static MacrosDto From(Macros m)
    {
        var r = m.Rounded();
        return new(r.Kcal, r.Protein, r.Carbs, r.Fat, r.Fiber);
    }
}
public record TargetsDto(int Kcal, int Protein, int Carbs, int Fat);

// --- Clienti ---
public record ClientListItemDto(
    int Id, string FullName, string Email, Goal Goal, int Age, DateOnly StartDate,
    double? CurrentWeightKg, double? WeightChangeKg, double? TargetWeightKg, DateOnly? LastActivity,
    int SessionsLast7Days, int PlannedSessionsPerWeek, int LoggedDaysLast7Days, int? AvgKcalLast7Days, int? TargetKcal,
    IReadOnlyList<string> Alerts);

public record ClientDetailDto(
    int Id, string FullName, string Email, Sex Sex, DateOnly BirthDate, int Age, int HeightCm,
    ActivityLevel ActivityLevel, Goal Goal, double? TargetWeightKg, string? Notes, DateOnly StartDate,
    PersonDto Professional, MeasurementDto? LatestMeasurement, EnergyEstimate? Estimate);

public record CreateClientRequest(
    [property: Required, EmailAddress, StringLength(200)] string Email,
    [property: Required, StringLength(120, MinimumLength = 2)] string FullName,
    Sex Sex,
    DateOnly BirthDate,
    [property: Range(120, 230)] int HeightCm,
    ActivityLevel ActivityLevel,
    Goal Goal,
    [property: Range(30.0, 300.0)] double InitialWeightKg,
    [property: Range(30.0, 300.0)] double? TargetWeightKg = null,
    [property: StringLength(2000)] string? Notes = null);

public record UpdateClientRequest(
    [property: Required, StringLength(120, MinimumLength = 2)] string FullName,
    Sex Sex,
    DateOnly BirthDate,
    [property: Range(120, 230)] int HeightCm,
    ActivityLevel ActivityLevel,
    Goal Goal,
    [property: Range(30.0, 300.0)] double? TargetWeightKg = null,
    [property: StringLength(2000)] string? Notes = null);

public record ClientOverviewDto(
    int ClientId, MeasurementDto? Latest, MeasurementDto? First, double? WeightChangeKg, double? WaistChangeCm,
    int SessionsLast7Days, int SessionsLast28Days, int PlannedSessionsPerWeek,
    int LoggedDaysLast7Days, int? AvgKcalLast7Days, TargetsDto? Targets, string? ActiveMealPlan, string? ActiveWorkoutPlan,
    IReadOnlyList<ActivityDto> RecentActivity);

public record ActivityDto(DateOnly Date, int ClientId, string ClientName, string Kind, string Text);

public record DashboardDto(int Clients, int ActiveLast7Days, int SessionsLast7Days, int NeedAttention,
    IReadOnlyList<ClientListItemDto> ClientList, IReadOnlyList<ActivityDto> RecentActivity);

// --- Misure ---
public record MeasurementDto(int Id, DateOnly Date, double WeightKg, double? WaistCm, double? HipCm, double? ChestCm,
    double? ArmCm, double? BodyFatPct, string? Notes, double Bmi);

public record MeasurementRequest(
    DateOnly Date,
    [property: Range(30.0, 300.0)] double WeightKg,
    [property: Range(40.0, 200.0)] double? WaistCm = null,
    [property: Range(50.0, 200.0)] double? HipCm = null,
    [property: Range(50.0, 200.0)] double? ChestCm = null,
    [property: Range(15.0, 70.0)] double? ArmCm = null,
    [property: Range(3.0, 60.0)] double? BodyFatPct = null,
    [property: StringLength(500)] string? Notes = null);

// --- Alimenti e piani alimentari ---
public record FoodDto(int Id, string Name, FoodCategory Category, double Kcal, double Protein, double Carbs, double Fat, double Fiber, bool IsCustom);

public record FoodRequest(
    [property: Required, StringLength(120, MinimumLength = 2)] string Name,
    FoodCategory Category,
    [property: Range(0.0, 900.0)] double Kcal,
    [property: Range(0.0, 100.0)] double Protein,
    [property: Range(0.0, 100.0)] double Carbs,
    [property: Range(0.0, 100.0)] double Fat,
    [property: Range(0.0, 100.0)] double Fiber = 0);

public record MealPlanSummaryDto(int Id, string Name, bool IsActive, DateOnly StartDate, int TargetKcal, double TotalKcal, DateTimeOffset UpdatedAt);
public record MealPlanItemDto(int Id, MealType Meal, FoodDto Food, double Grams, MacrosDto Macros);
public record MealTotalsDto(MealType Meal, MacrosDto Macros);
public record MealPlanDto(int Id, int ClientId, string Name, bool IsActive, DateOnly StartDate, TargetsDto Targets, string? Notes,
    DateTimeOffset UpdatedAt, IReadOnlyList<MealPlanItemDto> Items, IReadOnlyList<MealTotalsDto> Meals, MacrosDto Totals);

public record MealPlanItemRequest(MealType Meal, [property: Range(1, int.MaxValue)] int FoodId, [property: Range(1.0, 2000.0)] double Grams);

public record SaveMealPlanRequest(
    [property: Required, StringLength(120, MinimumLength = 2)] string Name,
    DateOnly StartDate,
    [property: Range(800, 6000)] int TargetKcal,
    [property: Range(0, 500)] int TargetProtein,
    [property: Range(0, 900)] int TargetCarbs,
    [property: Range(0, 400)] int TargetFat,
    [property: Required, MaxLength(120)] List<MealPlanItemRequest> Items,
    [property: StringLength(2000)] string? Notes = null);

// --- Diario alimentare ---
public record FoodLogEntryDto(int Id, DateOnly Date, MealType Meal, FoodDto Food, double Grams, MacrosDto Macros);
/// <summary>Targets è già adattato al giorno: con un allenamento registrato include il dispendio della seduta (WorkoutKcal).</summary>
public record FoodLogDayDto(DateOnly Date, IReadOnlyList<FoodLogEntryDto> Entries, MacrosDto Totals, TargetsDto? Targets, TargetsDto? BaseTargets, int WorkoutKcal);
public record FoodLogRequest(DateOnly Date, MealType Meal, [property: Range(1, int.MaxValue)] int FoodId, [property: Range(1.0, 2000.0)] double Grams);
public record CopyMealRequest(DateOnly Date, MealType Meal);
public record NutritionDayDto(DateOnly Date, double Kcal, double Protein, double Carbs, double Fat, int Entries, int? TargetKcal, int WorkoutKcal);
public record NutritionTrendDto(TargetsDto? Targets, IReadOnlyList<NutritionDayDto> Days);

// --- Esercizi e schede di allenamento ---
public record ExerciseDto(int Id, string Name, MuscleGroup MuscleGroup, string Equipment, bool IsCustom);
public record ExerciseRequest(
    [property: Required, StringLength(120, MinimumLength = 2)] string Name,
    MuscleGroup MuscleGroup,
    [property: Required, StringLength(60, MinimumLength = 2)] string Equipment);

public record LastPerformanceDto(DateOnly Date, int Reps, double WeightKg);
public record WorkoutExerciseDto(int Id, ExerciseDto Exercise, int Sets, string Reps, int RestSeconds, double? TargetKg, string? Notes, LastPerformanceDto? Last);
public record WorkoutDayDto(int Id, string Name, IReadOnlyList<WorkoutExerciseDto> Exercises);
public record WorkoutPlanDto(int Id, int ClientId, string Name, bool IsActive, DateOnly StartDate, int WeeksDuration, string? Notes,
    DateTimeOffset UpdatedAt, IReadOnlyList<WorkoutDayDto> Days);
public record WorkoutPlanSummaryDto(int Id, string Name, bool IsActive, DateOnly StartDate, int WeeksDuration, int Days, DateTimeOffset UpdatedAt);

public record WorkoutExerciseRequest(
    [property: Range(1, int.MaxValue)] int ExerciseId,
    [property: Range(1, 10)] int Sets,
    [property: Required, StringLength(20, MinimumLength = 1)] string Reps,
    [property: Range(0, 600)] int RestSeconds,
    [property: Range(0.0, 500.0)] double? TargetKg = null,
    [property: StringLength(300)] string? Notes = null);

public record WorkoutDayRequest(
    [property: Required, StringLength(80, MinimumLength = 1)] string Name,
    [property: Required, MaxLength(15)] List<WorkoutExerciseRequest> Exercises);

public record SaveWorkoutPlanRequest(
    [property: Required, StringLength(120, MinimumLength = 2)] string Name,
    DateOnly StartDate,
    [property: Range(1, 52)] int WeeksDuration,
    [property: Required, MinLength(1), MaxLength(7)] List<WorkoutDayRequest> Days,
    [property: StringLength(2000)] string? Notes = null);

// --- Sedute registrate ---
public record SessionSetDto(int ExerciseId, string ExerciseName, int SetNumber, int Reps, double WeightKg);
public record SessionDto(int Id, DateOnly Date, string Title, int? WorkoutDayId, int? DurationMinutes, int? Rpe, string? Notes,
    double VolumeKg, IReadOnlyList<SessionSetDto> Sets);

public record SessionSetRequest([property: Range(1, int.MaxValue)] int ExerciseId, [property: Range(0, 100)] int Reps, [property: Range(0.0, 500.0)] double WeightKg);

public record SaveSessionRequest(
    DateOnly Date,
    int? WorkoutDayId,
    [property: Required, MinLength(1), MaxLength(100)] List<SessionSetRequest> Sets,
    [property: StringLength(80)] string? Title = null,
    [property: Range(1, 600)] int? DurationMinutes = null,
    [property: Range(1, 10)] int? Rpe = null,
    [property: StringLength(1000)] string? Notes = null);

public record ExerciseProgressPointDto(DateOnly Date, double BestWeightKg, int RepsAtBest, double EstimatedOneRepMax, double VolumeKg);
public record ExerciseProgressDto(ExerciseDto Exercise, IReadOnlyList<ExerciseProgressPointDto> Points);
