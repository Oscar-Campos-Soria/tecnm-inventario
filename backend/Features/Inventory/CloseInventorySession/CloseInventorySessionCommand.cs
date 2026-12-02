using FluentValidation;
using Mediator;
using TecnmInventario.Api.Common.Behaviors;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Features.Inventory.CloseInventorySession;

public sealed record CloseInventorySessionCommand(long InventorySessionId, int ExpectedVersion) : ICommand<CloseInventorySessionResponse>, ITransactionalCommand;
