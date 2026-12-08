namespace TecnmInventario.Api.Features.Auth.GetProviders;

/// <param name="CentralLoginUrl">Portal de LoginControl si está configurado (el acceso empieza allí: el usuario abre el inventario desde su panel); null si no.</param>
/// <param name="DevLogins">Entradas de prueba del simulador de LoginControl; solo en Development con DevStub, null en cualquier otro caso.</param>
public sealed record GetProvidersResponse(string? CentralLoginUrl = null, IReadOnlyList<DevLogin>? DevLogins = null);

public sealed record DevLogin(string Label, string Email);
