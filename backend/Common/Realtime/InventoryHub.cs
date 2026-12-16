using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace TecnmInventario.Api.Common.Realtime;

/// <summary>
/// Avisos en tiempo real al navegador (SignalR). Solo el servidor envía: el cliente no
/// tiene métodos que invocar. Evento "assetChanged"(assetId) tras mover, asignar o
/// devolver un equipo; la pantalla vuelve a pedir sus datos por la API (con sus permisos).
/// </summary>
[Authorize]
public sealed class InventoryHub : Hub
{
    public const string Path = "/api/hubs/inventory";
    public const string AssetChanged = "assetChanged";
}
