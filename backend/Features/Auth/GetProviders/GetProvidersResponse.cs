namespace TecnmInventario.Api.Features.Auth.GetProviders;

/// <param name="CentralLoginUrl">Portal de LoginControl si está configurado (el acceso empieza allí: el usuario abre el inventario desde su panel); null si no.</param>
public sealed record GetProvidersResponse(IReadOnlyList<string> Providers, string? CentralLoginUrl = null);
