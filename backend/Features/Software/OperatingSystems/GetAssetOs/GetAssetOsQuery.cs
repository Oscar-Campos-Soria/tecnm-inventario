using Mediator;

namespace TecnmInventario.Api.Features.Software.OperatingSystems.GetAssetOs;

/// <summary>Sistemas operativos del equipo; sin historial, solo el vigente.</summary>
public sealed record GetAssetOsQuery(long AssetId, bool IncludeHistory) : IQuery<IReadOnlyList<GetAssetOsResponse>>;
