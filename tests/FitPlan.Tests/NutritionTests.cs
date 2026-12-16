using FitPlan.Api.Domain;
using FitPlan.Api.Services;

namespace FitPlan.Tests;

public class NutritionTests
{
    [Fact]
    public void Mifflin_st_jeor_matches_reference_values()
    {
        // Uomo, 80 kg, 180 cm, 30 anni: 10·80 + 6,25·180 − 5·30 + 5 = 1780
        Assert.Equal(1780, Nutrition.Bmr(Sex.Male, 80, 180, 30));
        // Donna, 60 kg, 165 cm, 30 anni: 600 + 1031,25 − 150 − 161 = 1320,25
        Assert.Equal(1320.25, Nutrition.Bmr(Sex.Female, 60, 165, 30));
    }

    [Fact]
    public void Katch_mcardle_is_used_when_body_fat_is_known()
    {
        // 80 kg al 20% → 64 kg di massa magra: 370 + 21,6·64 = 1752,4
        Assert.Equal(1752.4, Nutrition.Bmr(Sex.Male, 80, 180, 30, bodyFatPct: 20), 3);
    }

    [Fact]
    public void Age_counts_birthdays_correctly()
    {
        Assert.Equal(28, Nutrition.Age(new DateOnly(1997, 12, 17), new DateOnly(2026, 12, 16)));
        Assert.Equal(30, Nutrition.Age(new DateOnly(1996, 12, 16), new DateOnly(2026, 12, 16)));
    }

    [Fact]
    public void Weight_loss_target_is_a_20_percent_deficit_but_never_below_bmr()
    {
        var today = new DateOnly(2026, 12, 16);
        var e = Nutrition.Estimate(Sex.Male, 80, 180, today.AddYears(-30), ActivityLevel.Moderate, Goal.LoseWeight, today);
        Assert.Equal(1780, e.Bmr);
        Assert.Equal(2759, e.Tdee);                      // 1780 × 1,55
        Assert.Equal(2210, e.TargetKcal);                // 2759 × 0,8 arrotondato a 10
        Assert.Equal(144, e.ProteinG);                   // 1,8 g/kg
        Assert.InRange(e.ProteinG * 4 + e.CarbsG * 4 + e.FatG * 9, e.TargetKcal - 15, e.TargetKcal + 15);

        var sedentary = Nutrition.Estimate(Sex.Female, 50, 155, today.AddYears(-60), ActivityLevel.Sedentary, Goal.LoseWeight, today);
        Assert.True(sedentary.TargetKcal >= sedentary.Bmr - 5);
    }

    [Fact]
    public void Workout_expenditure_grows_with_duration_and_effort()
    {
        // RPE 6 → 5,8 MET, netti 4,8: 4,8 × 80 kg × 1 h = 384 → 380
        Assert.Equal(380, Nutrition.WorkoutKcal(80, 60, 6));
        Assert.True(Nutrition.WorkoutKcal(80, 60, 9) > Nutrition.WorkoutKcal(80, 60, 6));
        Assert.True(Nutrition.WorkoutKcal(80, 90, 6) > Nutrition.WorkoutKcal(80, 60, 6));
    }

    [Fact]
    public void Training_day_adds_mostly_carbohydrates()
    {
        var (kcal, protein, carbs, fat) = Nutrition.DayTargets(2200, 140, 250, 70, 400);
        Assert.Equal(2600, kcal);
        Assert.Equal(85, carbs - 250);
        Assert.Equal(15, protein - 140);
        Assert.Equal(70, fat);
        Assert.Equal((2200, 140, 250, 70), Nutrition.DayTargets(2200, 140, 250, 70, 0));
    }

    [Theory]
    [InlineData(100, 1, 100)]
    [InlineData(100, 10, 133.3)]
    [InlineData(60, 8, 76)]
    public void Epley_one_rep_max(double kg, int reps, double expected) =>
        Assert.Equal(expected, Nutrition.EstimatedOneRepMax(kg, reps), 1);

    [Fact]
    public void Macros_scale_with_grams()
    {
        var pasta = new Food { Kcal = 350, Protein = 12, Carbs = 72, Fat = 1.5 };
        var m = Macros.Of(pasta, 80);
        Assert.Equal(280, m.Kcal, 3);
        Assert.Equal(57.6, m.Carbs, 3);
    }
}

public class NightlyResetTests
{
    [Fact]
    public void Next_reset_is_tonight_at_3_rome_time()
    {
        // 15 dicembre, 18:00 a Roma (UTC+1) → reset alle 03:00 del 16 = 9 ore dopo.
        var now = new DateTimeOffset(2026, 12, 15, 17, 0, 0, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromHours(9), NightlyResetService.DelayUntilNext(now, 3));
    }

    [Fact]
    public void Daylight_saving_change_is_handled()
    {
        // 27 marzo 2027, 12:00 a Roma (UTC+1). Nella notte scatta l'ora legale: le 03:00 del 28 sono già UTC+2,
        // quindi mancano 14 ore e non 15.
        var now = new DateTimeOffset(2027, 3, 27, 11, 0, 0, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromHours(14), NightlyResetService.DelayUntilNext(now, 3));
    }
}
