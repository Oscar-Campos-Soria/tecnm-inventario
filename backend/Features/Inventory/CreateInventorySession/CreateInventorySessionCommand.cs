using FluentValidation;
using Mediator;
using TecnmInventario.Api.Common.Behaviors;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Features.Locations.Shared;

namespace TecnmInventario.Api.Features.Inventory.CreateInventorySession;

public sealed record CreateInventorySessionCommand(string Name, long LocationId) : ICommand<CreateInventorySessionResponse>, ITransactionalCommand;
