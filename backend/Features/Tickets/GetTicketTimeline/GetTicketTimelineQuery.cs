using Mediator;
using TecnmInventario.Api.Features.History.Shared;

namespace TecnmInventario.Api.Features.Tickets.GetTicketTimeline;

public sealed record GetTicketTimelineQuery(long TicketId) : IQuery<IReadOnlyList<ActivityEvent>>;
