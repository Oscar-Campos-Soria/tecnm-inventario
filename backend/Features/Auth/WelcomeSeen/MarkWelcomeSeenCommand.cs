using Mediator;

namespace TecnmInventario.Api.Features.Auth.WelcomeSeen;

/// <summary>Marca como vista la pantalla informativa de primer ingreso del usuario actual (idempotente).</summary>
public sealed record MarkWelcomeSeenCommand : ICommand;
