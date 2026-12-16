using System.Security.Claims;
using FitPlan.Api.Auth;
using FitPlan.Api.Data;
using FitPlan.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace FitPlan.Api.Services;

/// <summary>
/// Unico punto che decide chi vede cosa: il professionista vede solo i propri clienti,
/// il cliente solo sé stesso. A chi non ha accesso si risponde 404, così non si scopre
/// nemmeno se un cliente esiste.
/// </summary>
public class AccessGuard(FitPlanDbContext db, TimeProvider clock)
{
    public async Task<Client> ClientAsync(ClaimsPrincipal p, int clientId, bool professionalOnly = false)
    {
        var userId = p.UserId();
        var client = await db.Clients.Include(c => c.User).Include(c => c.Professional)
            .FirstOrDefaultAsync(c => c.Id == clientId);
        var allowed = client is not null && (p.IsProfessional()
            ? client.ProfessionalId == userId
            : client.UserId == userId && !professionalOnly);
        if (!allowed)
        {
            if (client is not null && !p.IsProfessional() && client.UserId == userId)
                throw DomainException.Forbidden("Operazione riservata al professionista");
            throw DomainException.NotFound("Cliente");
        }
        return client!;
    }

    /// <summary>Le date di diario, misure e sedute non possono essere nel futuro né troppo indietro.</summary>
    public void EnsureValidLogDate(DateOnly date)
    {
        var today = DemoClock.Today(clock);
        if (date > today) throw DomainException.Invalid("La data non può essere nel futuro");
        if (date < today.AddYears(-2)) throw DomainException.Invalid("La data è troppo lontana nel passato");
    }

    public DateOnly Today => DemoClock.Today(clock);
}
