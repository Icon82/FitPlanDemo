using FitPlan.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Data;

public class FitPlanDbContext(DbContextOptions<FitPlanDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Measurement> Measurements => Set<Measurement>();
    public DbSet<Food> Foods => Set<Food>();
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<MealPlanItem> MealPlanItems => Set<MealPlanItem>();
    public DbSet<FoodLogEntry> FoodLog => Set<FoodLogEntry>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<WorkoutPlan> WorkoutPlans => Set<WorkoutPlan>();
    public DbSet<WorkoutDay> WorkoutDays => Set<WorkoutDay>();
    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();
    public DbSet<WorkoutSession> Sessions => Set<WorkoutSession>();
    public DbSet<SessionSet> SessionSets => Set<SessionSet>();

    protected override void ConfigureConventions(ModelConfigurationBuilder c)
    {
        // Enum salvati come testo: il database resta leggibile e l'ordine dei valori può cambiare.
        c.Properties<UserRole>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<Sex>().HaveConversion<string>().HaveMaxLength(10);
        c.Properties<ActivityLevel>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<Goal>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<MealType>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<FoodCategory>().HaveConversion<string>().HaveMaxLength(20);
        c.Properties<MuscleGroup>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
            e.Property(u => u.Email).HasMaxLength(200);
            e.Property(u => u.FullName).HasMaxLength(120);
            e.Property(u => u.Title).HasMaxLength(120);
        });

        b.Entity<Client>(e =>
        {
            e.HasOne(c => c.User).WithMany().HasForeignKey(c => c.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Professional).WithMany().HasForeignKey(c => c.ProfessionalId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(c => c.UserId).IsUnique();
            e.Property(c => c.Notes).HasMaxLength(2000);
        });

        b.Entity<Measurement>(e =>
        {
            e.HasIndex(m => new { m.ClientId, m.Date });
            e.Property(m => m.Notes).HasMaxLength(500);
        });

        b.Entity<Food>(e =>
        {
            e.Property(f => f.Name).HasMaxLength(120);
            e.HasIndex(f => f.Name);
        });

        b.Entity<MealPlan>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(120);
            e.Property(p => p.Notes).HasMaxLength(2000);
            e.HasMany(p => p.Items).WithOne().HasForeignKey(i => i.MealPlanId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<MealPlanItem>().HasOne(i => i.Food).WithMany().OnDelete(DeleteBehavior.Restrict);

        b.Entity<FoodLogEntry>(e =>
        {
            e.HasIndex(f => new { f.ClientId, f.Date });
            e.HasOne(f => f.Food).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Client>().WithMany().HasForeignKey(f => f.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Exercise>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Equipment).HasMaxLength(60);
        });

        b.Entity<WorkoutPlan>(e =>
        {
            e.Property(p => p.Name).HasMaxLength(120);
            e.Property(p => p.Notes).HasMaxLength(2000);
            e.HasMany(p => p.Days).WithOne().HasForeignKey(d => d.WorkoutPlanId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<WorkoutDay>(e =>
        {
            e.Property(d => d.Name).HasMaxLength(80);
            e.HasMany(d => d.Exercises).WithOne().HasForeignKey(x => x.WorkoutDayId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<WorkoutExercise>(e =>
        {
            e.Property(x => x.Reps).HasMaxLength(20);
            e.Property(x => x.Notes).HasMaxLength(300);
            e.HasOne(x => x.Exercise).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<WorkoutSession>(e =>
        {
            e.Property(s => s.Title).HasMaxLength(80);
            e.Property(s => s.Notes).HasMaxLength(1000);
            e.HasIndex(s => new { s.ClientId, s.Date });
            e.HasOne<Client>().WithMany().HasForeignKey(s => s.ClientId).OnDelete(DeleteBehavior.Cascade);
            // Se la scheda viene modificata, lo storico resta: si perde solo il collegamento al giorno.
            e.HasOne<WorkoutDay>().WithMany().HasForeignKey(s => s.WorkoutDayId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(s => s.Sets).WithOne().HasForeignKey(x => x.WorkoutSessionId).OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<SessionSet>().HasOne(x => x.Exercise).WithMany().OnDelete(DeleteBehavior.Restrict);
    }
}
