using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Auth.CentralLogin;

/// <summary>
/// Receptor del inicio de sesión central (LoginControl). Una sola URL registrada, dos pasos:
/// con <c>ticket</c> manda al navegador a confirmar en LoginControl; con <c>code</c> + <c>state</c> canjea
/// el código desde el backend y abre la sesión del inventario. Siempre termina en redirección.
/// </summary>
public sealed record CentralLoginCommand(string? Ticket, string? Code, string? State)
    : ICommand<CentralLoginResponse>, ITransactionalCommand;

public sealed record CentralLoginResponse(string RedirectUrl);
