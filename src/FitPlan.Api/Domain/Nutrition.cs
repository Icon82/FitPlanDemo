namespace FitPlan.Api.Domain;

public readonly record struct Macros(double Kcal, double Protein, double Carbs, double Fat, double Fiber = 0)
{
    public static readonly Macros Zero = new(0, 0, 0, 0);
    public static Macros operator +(Macros a, Macros b) =>
        new(a.Kcal + b.Kcal, a.Protein + b.Protein, a.Carbs + b.Carbs, a.Fat + b.Fat, a.Fiber + b.Fiber);

    public static Macros Of(Food f, double grams)
    {
        var k = grams / 100.0;
        return new(f.Kcal * k, f.Protein * k, f.Carbs * k, f.Fat * k, f.Fiber * k);
    }

    public Macros Rounded() => new(Math.Round(Kcal), Math.Round(Protein, 1), Math.Round(Carbs, 1), Math.Round(Fat, 1), Math.Round(Fiber, 1));
}

/// <summary>Stima del fabbisogno senza allenamento: un punto di partenza che il professionista può modificare, non una prescrizione.</summary>
public record EnergyEstimate(int Age, double WeightKg, int Bmr, double ActivityFactor, int Tdee, int TargetKcal,
    int ProteinG, int CarbsG, int FatG, double Bmi, string Method);

public static class Nutrition
{
    public static double ActivityFactor(ActivityLevel a) => a switch
    {
        ActivityLevel.Sedentary => 1.2,
        ActivityLevel.Light => 1.375,
        ActivityLevel.Moderate => 1.55,
        ActivityLevel.Active => 1.725,
        ActivityLevel.VeryActive => 1.9,
        _ => throw new ArgumentOutOfRangeException(nameof(a)),
    };

    /// <summary>
    /// Metabolismo basale: Katch-McArdle se è nota la massa grassa (usa la massa magra), altrimenti Mifflin-St Jeor.
    /// </summary>
    public static double Bmr(Sex sex, double weightKg, int heightCm, int age, double? bodyFatPct = null) =>
        bodyFatPct is { } bf
            ? 370 + 21.6 * weightKg * (1 - bf / 100.0)
            : 10 * weightKg + 6.25 * heightCm - 5 * age + (sex == Sex.Male ? 5 : -161);

    /// <summary>
    /// Dispendio netto di un allenamento stimato da durata e fatica percepita (RPE 1-10):
    /// l'RPE si traduce in MET (RPE 5 ≈ 5 MET) e si toglie il MET di riposo, già contato nel fabbisogno.
    /// </summary>
    public static int WorkoutKcal(double weightKg, int durationMinutes, int rpe)
    {
        var met = 1 + 0.8 * Math.Clamp(rpe, 1, 10);
        return (int)(Math.Round((met - 1) * weightKg * durationMinutes / 60.0 / 10) * 10);
    }

    /// <summary>
    /// Obiettivo del giorno: nei giorni di allenamento si aggiunge il dispendio della seduta,
    /// quasi tutto come carboidrati (il carburante dell'allenamento), il resto come proteine.
    /// </summary>
    public static (int Kcal, int Protein, int Carbs, int Fat) DayTargets(int kcal, int protein, int carbs, int fat, int workoutKcal)
    {
        if (workoutKcal <= 0) return (kcal, protein, carbs, fat);
        var extraCarbs = (int)Math.Round(workoutKcal * 0.85 / 4);
        var extraProtein = (int)Math.Round(workoutKcal * 0.15 / 4);
        return (kcal + workoutKcal, protein + extraProtein, carbs + extraCarbs, fat);
    }

    public static int Age(DateOnly birth, DateOnly today)
    {
        var age = today.Year - birth.Year;
        if (birth > today.AddYears(-age)) age--;
        return age;
    }

    public static EnergyEstimate Estimate(Sex sex, double weightKg, int heightCm, DateOnly birth, ActivityLevel activity, Goal goal,
        DateOnly today, double? bodyFatPct = null)
    {
        var age = Age(birth, today);
        var bmr = Bmr(sex, weightKg, heightCm, age, bodyFatPct);
        var factor = ActivityFactor(activity);
        var tdee = bmr * factor;
        var target = goal switch
        {
            Goal.LoseWeight => tdee * 0.8,   // deficit moderato del 20%
            Goal.GainMuscle => tdee * 1.1,   // surplus contenuto del 10%
            _ => tdee,
        };
        // Mai sotto il metabolismo basale: un piano più restrittivo richiede una valutazione clinica.
        target = Math.Max(target, bmr);
        target = Math.Round(target / 10) * 10;

        var proteinPerKg = goal == Goal.Maintain ? 1.4 : 1.8;
        var protein = Math.Round(weightKg * proteinPerKg);
        var fat = Math.Round(target * 0.28 / 9);
        var carbs = Math.Max(0, Math.Round((target - protein * 4 - fat * 9) / 4));
        var bmi = Math.Round(weightKg / Math.Pow(heightCm / 100.0, 2), 1);

        return new EnergyEstimate(age, weightKg, (int)Math.Round(bmr), factor, (int)Math.Round(tdee), (int)target,
            (int)protein, (int)carbs, (int)fat, bmi,
            bodyFatPct is null ? "Mifflin-St Jeor × livello di attività" : "Katch-McArdle (massa magra) × livello di attività");
    }

    /// <summary>Massimale stimato (1RM) con la formula di Epley; per una sola ripetizione è il carico stesso.</summary>
    public static double EstimatedOneRepMax(double weightKg, int reps) =>
        reps <= 1 ? weightKg : Math.Round(weightKg * (1 + reps / 30.0), 1);
}
