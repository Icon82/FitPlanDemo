namespace FitPlan.Api.Domain;

public enum UserRole { Professional, Client }
public enum Sex { Female, Male }
public enum ActivityLevel { Sedentary, Light, Moderate, Active, VeryActive }
public enum Goal { LoseWeight, Maintain, GainMuscle }
public enum MealType { Breakfast, MorningSnack, Lunch, AfternoonSnack, Dinner }
public enum FoodCategory { Grains, Protein, Dairy, Legumes, Vegetables, Fruit, Fats, Other }
public enum MuscleGroup { Chest, Back, Legs, Glutes, Shoulders, Arms, Core, FullBody, Cardio }

public class User
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    /// <summary>Solo per i professionisti: qualifica mostrata nell'interfaccia.</summary>
    public string? Title { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    /// <summary>Profili con cui si entra nella demo: non possono essere disattivati.</summary>
    public bool IsDemoAccount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

/// <summary>Scheda del cliente seguito da un professionista. È il centro di tutti i dati (misure, piani, diario).</summary>
public class Client
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int ProfessionalId { get; set; }
    public User Professional { get; set; } = null!;
    public Sex Sex { get; set; }
    public DateOnly BirthDate { get; set; }
    public int HeightCm { get; set; }
    public ActivityLevel ActivityLevel { get; set; }
    public Goal Goal { get; set; }
    /// <summary>Peso obiettivo concordato, facoltativo.</summary>
    public double? TargetWeightKg { get; set; }
    public string? Notes { get; set; }
    public DateOnly StartDate { get; set; }
    public bool IsArchived { get; set; }

    public List<Measurement> Measurements { get; set; } = [];
}

public class Measurement
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public DateOnly Date { get; set; }
    public double WeightKg { get; set; }
    public double? WaistCm { get; set; }
    public double? HipCm { get; set; }
    public double? ChestCm { get; set; }
    public double? ArmCm { get; set; }
    public double? BodyFatPct { get; set; }
    public string? Notes { get; set; }
    public int RecordedById { get; set; }
}

/// <summary>Valori nutrizionali per 100 g. Gli alimenti senza professionista fanno parte del database comune.</summary>
public class Food
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public FoodCategory Category { get; set; }
    public double Kcal { get; set; }
    public double Protein { get; set; }
    public double Carbs { get; set; }
    public double Fat { get; set; }
    public double Fiber { get; set; }
    public int? OwnerId { get; set; }
}

public class MealPlan
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly StartDate { get; set; }
    public int TargetKcal { get; set; }
    public int TargetProtein { get; set; }
    public int TargetCarbs { get; set; }
    public int TargetFat { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<MealPlanItem> Items { get; set; } = [];
}

public class MealPlanItem
{
    public int Id { get; set; }
    public int MealPlanId { get; set; }
    public MealType Meal { get; set; }
    public int FoodId { get; set; }
    public Food Food { get; set; } = null!;
    public double Grams { get; set; }
    public int Position { get; set; }
}

/// <summary>Diario alimentare: cosa il cliente ha mangiato davvero.</summary>
public class FoodLogEntry
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public DateOnly Date { get; set; }
    public MealType Meal { get; set; }
    public int FoodId { get; set; }
    public Food Food { get; set; } = null!;
    public double Grams { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class Exercise
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public MuscleGroup MuscleGroup { get; set; }
    public string Equipment { get; set; } = "";
    public int? OwnerId { get; set; }
}

public class WorkoutPlan
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public Client Client { get; set; } = null!;
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly StartDate { get; set; }
    public int WeeksDuration { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<WorkoutDay> Days { get; set; } = [];
}

public class WorkoutDay
{
    public int Id { get; set; }
    public int WorkoutPlanId { get; set; }
    public string Name { get; set; } = "";
    public int Position { get; set; }
    public List<WorkoutExercise> Exercises { get; set; } = [];
}

public class WorkoutExercise
{
    public int Id { get; set; }
    public int WorkoutDayId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
    public int Position { get; set; }
    public int Sets { get; set; }
    /// <summary>Ripetizioni come le scrive un allenatore: "10", "8-10", "30 s".</summary>
    public string Reps { get; set; } = "";
    public int RestSeconds { get; set; }
    public double? TargetKg { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Allenamento svolto e registrato dal cliente.</summary>
public class WorkoutSession
{
    public int Id { get; set; }
    public int ClientId { get; set; }
    public int? WorkoutDayId { get; set; }
    /// <summary>Nome del giorno al momento della registrazione: resta leggibile anche se la scheda cambia.</summary>
    public string Title { get; set; } = "";
    public DateOnly Date { get; set; }
    public int? DurationMinutes { get; set; }
    /// <summary>Fatica percepita 1-10.</summary>
    public int? Rpe { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public List<SessionSet> Sets { get; set; } = [];
}

public class SessionSet
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
    public int SetNumber { get; set; }
    public int Reps { get; set; }
    public double WeightKg { get; set; }
}

public class DomainException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public static DomainException NotFound(string what) => new(404, $"{what} non trovato");
    public static DomainException Forbidden(string why) => new(403, why);
    public static DomainException Invalid(string why) => new(400, why);
}

public static class DemoClock
{
    public static readonly TimeZoneInfo Rome = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    public static DateOnly Today(TimeProvider clock) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), Rome).DateTime);
}
