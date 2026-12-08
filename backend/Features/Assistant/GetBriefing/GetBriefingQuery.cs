using Mediator;

namespace TecnmInventario.Api.Features.Assistant.GetBriefing;

/// <summary>Resumen para quien atiende tickets (tickets.manage): lo que Tecsito le dice al abrir el chat y el número del botón.</summary>
public sealed record GetBriefingQuery : IQuery<GetBriefingResponse>;

public sealed record BriefingTicket(long TicketId, string Title, string RequesterName, DateTime CreatedAt, int Version, bool FromTecsito);

/// <summary>Unassigned: abiertos sin técnico. FromTecsito: de esos, los creados con Tecsito.</summary>
public sealed record GetBriefingResponse(int Unassigned, int FromTecsito, IReadOnlyList<BriefingTicket> Latest);
