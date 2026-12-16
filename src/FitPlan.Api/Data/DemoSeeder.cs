using FitPlan.Api.Auth;
using FitPlan.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Data;

/// <summary>
/// Crea (o ricrea) il database con dati di esempio. Le date sono relative al giorno del reset, così la demo
/// mostra sempre progressi "fino a oggi". Persone e numeri sono di fantasia; i dati sono generati con un seme
/// fisso, quindi ogni reset produce lo stesso scenario.
/// </summary>
public class DemoSeeder(FitPlanDbContext db, PasswordService passwords, TimeProvider clock, ILogger<DemoSeeder> log)
{
    public const string DemoPassword = "Demo123!";
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task EnsureSeededAsync()
    {
        await Gate.WaitAsync();
        try
        {
            await db.Database.EnsureCreatedAsync();
            if (!await db.Users.AnyAsync()) await SeedAsync();
        }
        finally { Gate.Release(); }
    }

    public async Task ResetAsync()
    {
        await Gate.WaitAsync();
        try
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.EnsureCreatedAsync();
            await SeedAsync();
            log.LogInformation("Dati demo ripristinati");
        }
        finally { Gate.Release(); }
    }

    private Dictionary<string, Food> _foods = [];
    private Dictionary<string, Exercise> _ex = [];
    private DateOnly _today;
    private DateTimeOffset _now;

    private async Task SeedAsync()
    {
        db.ChangeTracker.Clear();
        _now = clock.GetUtcNow();
        _today = DemoClock.Today(clock);

        var foods = DemoCatalog.Foods();
        var exercises = DemoCatalog.Exercises();
        db.Foods.AddRange(foods);
        db.Exercises.AddRange(exercises);
        _foods = foods.ToDictionary(f => f.Name);
        _ex = exercises.ToDictionary(e => e.Name);

        var valentina = Pro("coach@demo.it", "Valentina Greco", "Biologa nutrizionista e personal trainer");
        var marco = Pro("marco.rinaldi@demo.it", "Marco Rinaldi", "Personal trainer");
        db.Users.AddRange(valentina, marco);
        await db.SaveChangesAsync();

        // Un alimento personalizzato dello studio, per mostrare la banca dati privata del professionista.
        db.Foods.Add(new Food { Name = "Porridge proteico dello studio", Category = FoodCategory.Other, Kcal = 368, Protein = 30, Carbs = 45, Fat = 6.5, Fiber = 7, OwnerId = valentina.Id });

        // (email, nome, sesso, età, altezza, attività, obiettivo, peso obiettivo, settimane, peso iniziale → attuale,
        //  vita iniziale → attuale, regolarità 0-1, scostamento calorico, giorni da ultima attività, profilo alimentare, profilo allenamento)
        Seed(new("cliente@demo.it", "Luca Moretti", Sex.Male, 38, 178, ActivityLevel.Moderate, Goal.LoseWeight, 78,
            12, 86.4, 81.3, 96, 89.5, 0.9, 1.02, 0, Diet.Standard, Training.Recomposition, 0.21, 0.17,
            "Impiegato, lavoro sedentario. Gioca a calcetto il giovedì. Nessuna allergia nota."), valentina);
        Seed(new("sara.conti@demo.it", "Sara Conti", Sex.Female, 31, 165, ActivityLevel.Active, Goal.GainMuscle, 61,
            10, 57.8, 59.6, 68, 68.5, 0.95, 1.0, 0, Diet.HighCarb, Training.Hypertrophy, null, null,
            "Istruttrice di pilates. Obiettivo: aumentare la massa magra su glutei e dorso."), valentina);
        Seed(new("giorgio.esposito@demo.it", "Giorgio Esposito", Sex.Male, 52, 172, ActivityLevel.Light, Goal.LoseWeight, 85,
            8, 95.2, 92.1, 108, 104, 0.55, 1.12, 6, Diet.Standard, Training.Beginner, null, null,
            "Consigliata attività aerobica a bassa intensità. Turni di lavoro irregolari."), valentina);
        Seed(new("martina.romano@demo.it", "Martina Romano", Sex.Female, 27, 168, ActivityLevel.Moderate, Goal.Maintain, null,
            9, 61.0, 60.6, 70, 69.5, 0.85, 0.98, 1, Diet.Vegetarian, Training.Runner, null, null,
            "Vegetariana. Prepara una mezza maratona: forza a supporto della corsa."), valentina);
        Seed(new("chiara.ferraro@demo.it", "Chiara Ferraro", Sex.Female, 36, 160, ActivityLevel.Light, Goal.LoseWeight, 64,
            7, 72.0, 69.4, 88, 85, 0.75, 1.1, 2, Diet.Standard, Training.Beginner, 0.33, 0.31,
            "Due figli piccoli, poco tempo: allenamenti brevi a casa e in palestra."), valentina);
        Seed(new("alessandro.galli@demo.it", "Alessandro Galli", Sex.Male, 44, 183, ActivityLevel.Sedentary, Goal.LoseWeight, 90,
            0, 99.5, 99.5, 110, 110, 0, 1, 3, null, null, null, null,
            "Primo colloquio fatto: piano alimentare e scheda da preparare."), valentina);

        Seed(new("paolo.neri@demo.it", "Paolo Neri", Sex.Male, 29, 176, ActivityLevel.Active, Goal.GainMuscle, 80,
            6, 74.0, 75.6, 80, 80.5, 0.9, 1.0, 1, Diet.HighCarb, Training.Hypertrophy, null, null, null), marco);
        Seed(new("elisa.marchetti@demo.it", "Elisa Marchetti", Sex.Female, 41, 170, ActivityLevel.Moderate, Goal.Maintain, null,
            5, 63.0, 62.8, 74, 73.5, 0.8, 1.0, 2, Diet.Standard, Training.Beginner, null, null, null), marco);

        await db.SaveChangesAsync();
        await FlushPendingAsync();
        db.ChangeTracker.Clear();
    }

    private User Pro(string email, string name, string title)
    {
        var u = new User { Email = email, FullName = name, Title = title, Role = UserRole.Professional, IsDemoAccount = true, CreatedAt = _now.AddDays(-400) };
        u.PasswordHash = passwords.Hash(u, DemoPassword);
        return u;
    }

    private enum Diet { Standard, HighCarb, Vegetarian }
    private enum Training { Recomposition, Hypertrophy, Beginner, Runner }

    private sealed record Spec(string Email, string Name, Sex Sex, int Age, int Height, ActivityLevel Activity, Goal Goal, double? TargetWeight,
        int Weeks, double W0, double W1, double Waist0, double Waist1, double Regularity, double KcalBias, int DaysSinceLast,
        Diet? Diet, Training? Training, double? BodyFat0, double? BodyFat1, string? Notes);

    private void Seed(Spec s, User pro)
    {
        var rnd = new Random(s.Email.Aggregate(17, (h, c) => h * 31 + c));
        var user = new User { Email = s.Email, FullName = s.Name, Role = UserRole.Client, IsDemoAccount = true, CreatedAt = _now.AddDays(-s.Weeks * 7 - 3) };
        user.PasswordHash = passwords.Hash(user, DemoPassword);
        var lastDay = _today.AddDays(-s.DaysSinceLast);
        var start = lastDay.AddDays(-s.Weeks * 7);
        var client = new Client
        {
            User = user, ProfessionalId = pro.Id, Sex = s.Sex, HeightCm = s.Height, ActivityLevel = s.Activity, Goal = s.Goal,
            TargetWeightKg = s.TargetWeight, Notes = s.Notes, StartDate = start,
            BirthDate = _today.AddYears(-s.Age).AddDays(-rnd.Next(20, 300)),
        };

        // Misure settimanali con andamento non lineare (più veloce all'inizio) e un po' di rumore.
        for (var w = 0; w <= s.Weeks; w++)
        {
            var date = w == s.Weeks ? lastDay : start.AddDays(w * 7);
            if (date > lastDay) date = lastDay;
            var t = s.Weeks == 0 ? 1 : Math.Sqrt((double)w / s.Weeks);
            var noise = w == 0 || w == s.Weeks ? 0 : (rnd.NextDouble() - 0.5) * 0.6;
            client.Measurements.Add(new Measurement
            {
                Date = date, RecordedById = pro.Id,
                WeightKg = Math.Round(s.W0 + (s.W1 - s.W0) * t + noise, 1),
                WaistCm = Math.Round(s.Waist0 + (s.Waist1 - s.Waist0) * t + noise / 2, 1),
                HipCm = w % 2 == 0 ? Math.Round((s.Sex == Sex.Female ? 98 : 102) + (s.W1 - s.W0) * 0.4 * t, 1) : null,
                // Plicometria una volta al mese, per chi la fa.
                BodyFatPct = s.BodyFat0 is not null && (w % 4 == 0 || w == s.Weeks)
                    ? Math.Round((s.BodyFat0.Value + (s.BodyFat1!.Value - s.BodyFat0.Value) * t) * 100, 1) : null,
                Notes = w == 0 ? "Prima visita" : null,
            });
        }
        db.Clients.Add(client);
        if (s.Diet is null || s.Training is null) return;

        // --- Piano alimentare: obiettivi dalla stima del fabbisogno, porzioni scalate sull'obiettivo ---
        var latest = client.Measurements.Last();
        var est = Nutrition.Estimate(s.Sex, latest.WeightKg, s.Height, client.BirthDate, s.Activity, s.Goal, _today, latest.BodyFatPct);
        var template = MealTemplate(s.Diet.Value);
        // Porzioni: prima le fonti proteiche fino all'obiettivo di proteine, poi cereali e legumi fino alle calorie.
        // Verdura, frutta e condimenti restano fissi.
        static bool IsProtein(Food f) => f.Category is FoodCategory.Protein or FoodCategory.Dairy;
        static bool IsCarb(Food f) => f.Category is FoodCategory.Grains or FoodCategory.Legumes;
        Macros Sum(Func<Food, bool> which, double pf = 1, double cf = 1) => template.Where(i => which(_foods[i.Food]))
            .Aggregate(Macros.Zero, (acc, i) => acc + Macros.Of(_foods[i.Food], i.Grams * (IsProtein(_foods[i.Food]) ? pf : IsCarb(_foods[i.Food]) ? cf : 1)));
        var proteinFactor = Math.Clamp((est.ProteinG - Sum(f => !IsProtein(f)).Protein) / Sum(IsProtein).Protein, 0.6, 2.0);
        var otherKcal = Sum(f => !IsCarb(f), proteinFactor).Kcal;
        var carbFactor = Math.Clamp((est.TargetKcal - otherKcal) / Sum(IsCarb).Kcal, 0.5, 2.5);
        var plan = new MealPlan
        {
            Client = client, Name = s.Goal switch
            {
                Goal.LoseWeight => "Piano ipocalorico · fase 2",
                Goal.GainMuscle => "Piano di crescita muscolare",
                _ => "Piano di mantenimento",
            },
            IsActive = true, StartDate = start.AddDays(28 > s.Weeks * 7 ? 0 : 28), UpdatedAt = _now.AddDays(-20),
            TargetKcal = est.TargetKcal, TargetProtein = est.ProteinG, TargetCarbs = est.CarbsG, TargetFat = est.FatG,
            Notes = "Nei giorni di allenamento l'obiettivo sale in base alla seduta registrata: aumentare soprattutto i carboidrati del pasto successivo.",
        };
        var pos = 0;
        foreach (var i in template)
        {
            var f = _foods[i.Food];
            var grams = IsProtein(f) ? Math.Round(i.Grams * proteinFactor / 5) * 5 : IsCarb(f) ? Math.Round(i.Grams * carbFactor / 5) * 5 : i.Grams;
            plan.Items.Add(new MealPlanItem { Meal = i.Meal, Food = _foods[i.Food], Grams = grams, Position = pos++ });
        }
        db.MealPlans.Add(plan);
        if (s.Weeks > 5)
            db.MealPlans.Add(new MealPlan
            {
                Client = client, Name = "Piano di avvio", IsActive = false, StartDate = start, UpdatedAt = _now.AddDays(-s.Weeks * 7),
                TargetKcal = est.TargetKcal + 100, TargetProtein = est.ProteinG - 10, TargetCarbs = est.CarbsG + 30, TargetFat = est.FatG,
                Items = template.Select((i, n) => new MealPlanItem { Meal = i.Meal, Food = _foods[i.Food], Grams = i.Grams, Position = n }).ToList(),
            });

        // --- Scheda di allenamento ---
        var workout = WorkoutTemplate(s.Training.Value);
        var wp = new WorkoutPlan
        {
            Client = client, Name = workout.Name, IsActive = true, StartDate = start, WeeksDuration = Math.Max(8, s.Weeks + 4),
            UpdatedAt = _now.AddDays(-s.Weeks * 7), Notes = workout.Notes,
        };
        var dayPos = 0;
        foreach (var (dayName, items) in workout.Days)
        {
            var day = new WorkoutDay { Name = dayName, Position = dayPos++ };
            var p = 0;
            foreach (var x in items)
                day.Exercises.Add(new WorkoutExercise
                {
                    Exercise = _ex[x.Exercise], Position = p++, Sets = x.Sets, Reps = x.Reps, RestSeconds = x.Rest,
                    TargetKg = x.Kg, Notes = x.Notes,
                });
            wp.Days.Add(day);
        }
        db.WorkoutPlans.Add(wp);

        // --- Allenamenti svolti: giorni fissi della settimana, carichi in progressione ogni due settimane ---
        int[] weekdays = wp.Days.Count switch { 2 => [1, 4], 3 => [0, 2, 4], _ => [0, 1, 3, 5] };
        var sessionIndex = 0;
        for (var d = start; d <= lastDay; d = d.AddDays(1))
        {
            var weekdayIdx = Array.IndexOf(weekdays, ((int)d.DayOfWeek + 6) % 7);
            if (weekdayIdx < 0) continue;
            var isLast = d == lastDay;
            if (!isLast && rnd.NextDouble() > s.Regularity) continue;
            var day = wp.Days[sessionIndex++ % wp.Days.Count];
            var week = (d.DayNumber - start.DayNumber) / 7;
            var session = new WorkoutSession
            {
                ClientId = 0, Title = day.Name, Date = d, DurationMinutes = 45 + rnd.Next(0, 5) * 5,
                Rpe = 6 + rnd.Next(0, 3), CreatedAt = _now, Notes = rnd.NextDouble() < 0.12 ? PickNote(rnd) : null,
            };
            foreach (var x in day.Exercises.OrderBy(x => x.Position))
            {
                var reps = FirstNumber(x.Reps);
                var baseKg = x.TargetKg ?? 0;
                // Si parte dall'85% del carico obiettivo e si sale di 2,5 kg ogni due settimane, fino al 105%.
                var kg = baseKg == 0 ? 0 : Math.Min(baseKg * 1.05, Math.Round(baseKg * 0.85 / 2.5) * 2.5 + 2.5 * (week / 2));
                for (var n = 1; n <= x.Sets; n++)
                    session.Sets.Add(new SessionSet
                    {
                        Exercise = x.Exercise, SetNumber = n, WeightKg = Math.Round(kg / 1.25) * 1.25,
                        Reps = Math.Max(1, reps + (n == x.Sets ? -rnd.Next(0, 2) : rnd.Next(0, 2))),
                    });
            }
            _pendingSessions.Add((client, session, day));
        }

        // --- Diario alimentare degli ultimi 14 giorni ---
        for (var d = _today.AddDays(-13); d <= lastDay; d = d.AddDays(1))
        {
            if (d < start) continue;
            if (d != lastDay && rnd.NextDouble() > s.Regularity) continue;
            var weekend = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            foreach (var meal in Enum.GetValues<MealType>())
            {
                if (d == _today && meal > MealType.Lunch) break; // oggi la giornata è ancora in corso
                if (meal is MealType.MorningSnack or MealType.AfternoonSnack && rnd.NextDouble() < 0.2) continue;
                if (weekend && meal == MealType.Dinner && rnd.NextDouble() < 0.5)
                {
                    LogFood(client, d, meal, rnd.NextDouble() < 0.6 ? "Pizza margherita" : "Pasta di semola", rnd.NextDouble() < 0.6 ? 330 : 120);
                    if (rnd.NextDouble() < 0.5) LogFood(client, d, meal, "Gelato alla crema", 100);
                    continue;
                }
                foreach (var i in plan.Items.Where(i => i.Meal == meal))
                    LogFood(client, d, meal, i.Food.Name, Math.Round(i.Grams * s.KcalBias * (0.85 + rnd.NextDouble() * 0.3) / 5) * 5);
            }
        }
    }

    private readonly List<(Client Client, WorkoutSession Session, WorkoutDay Day)> _pendingSessions = [];

    private void LogFood(Client client, DateOnly date, MealType meal, string food, double grams) =>
        _pendingLog.Add((client, new FoodLogEntry { Date = date, Meal = meal, Food = _foods[food], Grams = grams, CreatedAt = _now }));

    private readonly List<(Client Client, FoodLogEntry Entry)> _pendingLog = [];

    /// <summary>Sedute e diario si collegano a cliente e giorno della scheda per id: si salvano dopo, quando gli id sono noti.</summary>
    private async Task FlushPendingAsync()
    {
        foreach (var (client, session, day) in _pendingSessions)
        {
            session.ClientId = client.Id;
            session.WorkoutDayId = day.Id;
            db.Sessions.Add(session);
        }
        foreach (var (client, entry) in _pendingLog)
        {
            entry.ClientId = client.Id;
            db.FoodLog.Add(entry);
        }
        _pendingSessions.Clear();
        _pendingLog.Clear();
        await db.SaveChangesAsync();
    }

    private static int FirstNumber(string reps)
    {
        var digits = new string(reps.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out var n) ? n : 10;
    }

    private static string PickNote(Random rnd) => rnd.Next(4) switch
    {
        0 => "Ultima serie molto faticosa, ho ridotto il recupero.",
        1 => "Poco sonno stanotte, carichi tenuti invariati.",
        2 => "Ottime sensazioni, la prossima volta provo ad aumentare.",
        _ => "Leggero fastidio al ginocchio negli affondi, nessun dolore dopo.",
    };

    private sealed record TemplateItem(MealType Meal, string Food, double Grams);

    private static List<TemplateItem> MealTemplate(Diet diet)
    {
        var b = MealType.Breakfast; var ms = MealType.MorningSnack; var l = MealType.Lunch; var a = MealType.AfternoonSnack; var d = MealType.Dinner;
        return diet switch
        {
            Diet.Vegetarian =>
            [
                new(b, "Yogurt greco 0%", 170), new(b, "Fiocchi d'avena", 40), new(b, "Mirtilli", 80), new(b, "Semi di chia", 10),
                new(ms, "Banana", 120), new(ms, "Mandorle", 15),
                new(l, "Pasta integrale", 80), new(l, "Ceci cotti", 150), new(l, "Spinaci", 150), new(l, "Olio extravergine d'oliva", 10),
                new(a, "Fiocchi di latte", 150), new(a, "Gallette di riso", 20),
                new(d, "Tofu", 150), new(d, "Quinoa", 60), new(d, "Peperoni", 200), new(d, "Olio extravergine d'oliva", 10),
            ],
            Diet.HighCarb =>
            [
                new(b, "Latte parzialmente scremato", 200), new(b, "Fiocchi d'avena", 60), new(b, "Banana", 120), new(b, "Burro d'arachidi", 15),
                new(ms, "Pane integrale", 50), new(ms, "Prosciutto crudo sgrassato", 40),
                new(l, "Riso basmati", 100), new(l, "Petto di pollo", 150), new(l, "Zucchine", 200), new(l, "Olio extravergine d'oliva", 10),
                new(a, "Yogurt greco 0%", 170), new(a, "Miele", 15), new(a, "Mela", 150),
                new(d, "Salmone fresco", 150), new(d, "Patate", 300), new(d, "Insalata mista", 100), new(d, "Olio extravergine d'oliva", 10),
            ],
            _ =>
            [
                new(b, "Yogurt greco 0%", 170), new(b, "Fiocchi d'avena", 40), new(b, "Mirtilli", 80), new(b, "Noci", 10),
                new(ms, "Mela", 150), new(ms, "Mandorle", 15),
                new(l, "Pasta integrale", 70), new(l, "Petto di pollo", 130), new(l, "Zucchine", 200), new(l, "Olio extravergine d'oliva", 10),
                new(a, "Pane integrale", 40), new(a, "Bresaola", 40),
                new(d, "Merluzzo", 180), new(d, "Patate", 250), new(d, "Broccoli", 200), new(d, "Olio extravergine d'oliva", 10),
            ],
        };
    }

    private sealed record WorkoutItem(string Exercise, int Sets, string Reps, int Rest, double? Kg, string? Notes = null);
    private sealed record WorkoutTemplateSpec(string Name, string Notes, List<(string, List<WorkoutItem>)> Days);

    private static WorkoutTemplateSpec WorkoutTemplate(Training t) => t switch
    {
        Training.Recomposition => new("Ricomposizione corporea · forza", "Tre sedute a settimana. Aumentare il carico quando tutte le serie arrivano al massimo delle ripetizioni.",
        [
            ("A · Full body forza",
            [
                new("Squat con bilanciere", 4, "6-8", 120, 80, "Discesa controllata in 3 secondi"),
                new("Panca piana", 4, "6-8", 120, 65),
                new("Rematore con bilanciere", 3, "8-10", 90, 55),
                new("Plank", 3, "40 s", 45, null),
            ]),
            ("B · Spinta e core",
            [
                new("Military press", 3, "8-10", 90, 37.5),
                new("Affondi con manubri", 3, "10", 75, 16, "Per gamba"),
                new("Panca inclinata con manubri", 3, "10-12", 75, 22),
                new("Crunch inverso", 3, "15", 45, null),
            ]),
            ("C · Trazione e gambe",
            [
                new("Stacco rumeno", 4, "8", 120, 75),
                new("Lat machine", 3, "10", 90, 55),
                new("Leg press", 3, "12", 90, 150),
                new("Curl con manubri", 3, "12", 60, 12),
            ]),
        ]),
        Training.Hypertrophy => new("Ipertrofia · split 4 giorni", "Volume progressivo: aggiungere una serie ai fondamentali dalla quinta settimana.",
        [
            ("A · Glutei e femorali", [ new("Hip thrust", 4, "8-10", 120, 90), new("Stacco rumeno", 3, "10", 90, 55), new("Leg curl", 3, "12", 60, 30), new("Abductor machine", 3, "15", 45, 45) ]),
            ("B · Dorso e spalle", [ new("Lat machine", 4, "10", 90, 40), new("Pulley basso", 3, "12", 75, 35), new("Alzate laterali", 3, "15", 45, 6), new("Face pull", 3, "15", 45, 15) ]),
            ("C · Quadricipiti", [ new("Squat con bilanciere", 4, "8", 120, 55), new("Leg press", 3, "12", 90, 110), new("Leg extension", 3, "15", 60, 35), new("Plank", 3, "45 s", 45, null) ]),
            ("D · Petto e braccia", [ new("Panca inclinata con manubri", 4, "10", 90, 14), new("Croci ai cavi", 3, "12", 60, 10), new("Curl con manubri", 3, "12", 60, 8), new("Push down ai cavi", 3, "12", 60, 15) ]),
        ]),
        Training.Runner => new("Forza per la corsa", "Due sedute di forza oltre alle uscite di corsa. Nelle settimane di gara si fa solo la seduta A.",
        [
            ("A · Forza gambe", [ new("Squat con bilanciere", 3, "6", 120, 45), new("Affondi con manubri", 3, "8", 75, 10, "Per gamba"), new("Stacco rumeno", 3, "8", 90, 40), new("Pallof press", 3, "12", 45, 10) ]),
            ("B · Stabilità e core", [ new("Hip thrust", 3, "10", 90, 60), new("Piegamenti sulle braccia", 3, "10", 60, null), new("Plank", 3, "45 s", 45, null), new("Vogatore", 1, "10 min", 0, null, "Ritmo costante") ]),
        ]),
        _ => new("Avviamento all'allenamento", "Tecnica prima dei carichi. Recuperi ampi, nessuna serie a esaurimento.",
        [
            ("A · Total body", [ new("Leg press", 3, "12", 90, 60), new("Lat machine", 3, "12", 90, 30), new("Piegamenti sulle braccia", 3, "8-10", 60, null), new("Plank", 3, "30 s", 45, null) ]),
            ("B · Total body e cardio", [ new("Kettlebell swing", 3, "15", 60, 12), new("Pulley basso", 3, "12", 75, 25), new("Affondi con manubri", 2, "10", 75, 6), new("Cyclette a intervalli", 1, "15 min", 0, null, "30 s veloce / 60 s lento") ]),
        ]),
    };
}
