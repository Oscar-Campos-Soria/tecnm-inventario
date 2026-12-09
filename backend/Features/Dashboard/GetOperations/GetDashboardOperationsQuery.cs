using Mediator;

namespace TecnmInventario.Api.Features.Dashboard.GetOperations;

/// <summary>Foto operativa para el panel de ADMIN: tickets, garantías y mantenimientos próximos.</summary>
public sealed record GetDashboardOperationsQuery : IQuery<GetDashboardOperationsResponse>;
