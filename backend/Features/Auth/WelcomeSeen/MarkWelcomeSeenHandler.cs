using Mediator;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Auth.WelcomeSeen;

public sealed class MarkWelcomeSeenHandler : ICommandHandler<MarkWelcomeSeenCommand>
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;

    public MarkWelcomeSeenHandler(TecnmInventarioDbContext context, ICurrentUserService currentUser)
    {
        _context = context;
        _currentUser = currentUser;
    }

    public async ValueTask<Unit> Handle(MarkWelcomeSeenCommand command, CancellationToken cancellationToken)
    {
        // Solo la bandera; no toca version ni audita (no es dato del inventario).
        await _context.AppUsers
            .Where(u => u.UserId == _currentUser.UserId && !u.WelcomeSeen)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.WelcomeSeen, true), cancellationToken);
        return Unit.Value;
    }
}
