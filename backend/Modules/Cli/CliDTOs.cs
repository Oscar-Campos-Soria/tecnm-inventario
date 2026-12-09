using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Modules.Cli;

/// <summary>Genera el código de un solo uso con el que un ADMIN abre la CLI `tecnm` (se muestra una vez).</summary>
public sealed record CreateCliCodeCommand;

public sealed record CreateCliCodeResponse(string Code, DateTime ExpiresAt);
