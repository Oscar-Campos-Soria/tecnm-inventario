using System.Security.Cryptography;
using Mediator;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Auth.Shared;

namespace TecnmInventario.Api.Features.Cli.CreateCliCode;

public sealed class CreateCliCodeHandler : ICommandHandler<CreateCliCodeCommand, CreateCliCodeResponse>
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    // Sin 0/O/1/I/L: se teclea o dicta sin confusión.
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";

    private readonly TecnmInventarioDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditLogService _auditLog;
    private readonly TimeProvider _time;

    public CreateCliCodeHandler(
        TecnmInventarioDbContext context, ICurrentUserService currentUser, IAuditLogService auditLog, TimeProvider time)
    {
        _context = context;
        _currentUser = currentUser;
        _auditLog = auditLog;
        _time = time;
    }

    public async ValueTask<CreateCliCodeResponse> Handle(CreateCliCodeCommand command, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var code = new string(Enumerable.Range(0, 8).Select(_ => Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)]).ToArray());
        var now = _time.GetUtcNow().UtcDateTime;

        var row = new CliAuthCode
        {
            UserId = userId,
            CodeHash = AuthSessionIssuer.HashToken(code),
            ExpiresAt = now + Lifetime,
            CreatedAt = now
        };
        _context.CliAuthCodes.Add(row);
        await _context.SaveChangesAsync(cancellationToken);

        // Nunca el código ni su hash en la auditoría.
        await _auditLog.LogAsync("cli_auth_codes", row.CliAuthCodeId, "INSERT", null,
            new { row.UserId, row.ExpiresAt }, cancellationToken);

        return new CreateCliCodeResponse(code, row.ExpiresAt);
    }
}
