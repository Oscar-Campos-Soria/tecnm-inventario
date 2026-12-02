using Mediator;
using TecnmInventario.Api.Common.Behaviors;

namespace TecnmInventario.Api.Features.Tickets.ResolveTicket;

public sealed record ResolveTicketCommand(
    long TicketId,
    int ExpectedVersion,
    string Resolution) : ICommand<ResolveTicketResponse>, ITransactionalCommand;
