using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Modules.Profile;

public sealed class ProfileService
{
    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IValidationRunner _validation;
    private readonly ITransactionRunner _transactions;

    public ProfileService(
        TecnmInventarioDbContext context,
        ICurrentUserService currentUser,
        IValidationRunner validation,
        ITransactionRunner transactions)
    {
        _context = context;
        _currentUser = currentUser;
        _validation = validation;
        _transactions = transactions;
    }

    
    public async Task<GetProfileResponse> GetProfileAsync(
        GetProfileQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();

        var profile = await _context.AppUsers.AsNoTracking()
            .Where(u => u.UserId == userId && !u.IsDeleted)
            .Select(u => new { u.UserId, u.Username, u.Email, u.FirstName, u.LastName, RoleName = u.Role.Name })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new KeyNotFoundException("El usuario no existe.");

        return new GetProfileResponse(
            profile.UserId, profile.Username, profile.Email, profile.FirstName, profile.LastName, profile.RoleName);
    
    }

}
