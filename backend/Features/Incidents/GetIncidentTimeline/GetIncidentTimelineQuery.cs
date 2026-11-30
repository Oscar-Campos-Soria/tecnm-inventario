using Mediator;
using TecnmInventario.Api.Features.History.Shared;

namespace TecnmInventario.Api.Features.Incidents.GetIncidentTimeline;

public sealed record GetIncidentTimelineQuery(long IncidentId) : IQuery<IReadOnlyList<ActivityEvent>>;
