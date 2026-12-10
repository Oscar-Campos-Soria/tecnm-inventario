using FluentValidation;
using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Audit;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Pagination;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Locations;

namespace TecnmInventario.Api.Modules.InventorySessions;

public sealed record AdjustInventoryRecordCommand(
    long InventorySessionId,
    long InventoryRecordId,
    int ExpectedVersion,
    string Adjustment,
    long? IncidentId);

public sealed record AdjustInventoryRecordResponse(long InventoryRecordId, string Adjustment, int Version);

public sealed record CancelInventorySessionCommand(long InventorySessionId, int ExpectedVersion, string Reason);

public sealed record CancelInventorySessionResponse(long InventorySessionId, string Status, int Version);

public sealed record CloseInventorySessionCommand(long InventorySessionId, int ExpectedVersion);

public sealed record CloseInventorySessionResponse(long InventorySessionId, string Status, int PendingMarkedNotFound, int Version);

public sealed record CreateInventorySessionCommand(string Name, long LocationId);

public sealed record CreateInventorySessionResponse(long InventorySessionId, string Name, int ExpectedAssets, int Version);

/// <param name="Status">Solo los renglones con ese resultado (InventoryRecordStatusCodes); sin valor, todos.</param>
public sealed record GetInventorySessionByIdQuery(long InventorySessionId, int PageNumber = 1, int PageSize = 20, string? Status = null);

public sealed record InventoryRecordItem(
    long InventoryRecordId,
    long AssetId,
    string InventoryCode,
    string AssetTypeName,
    // Estado y versión actuales del activo: la conciliación los necesita
    // (mover exige DISPONIBLE/ASIGNADO y expectedVersion).
    string AssetStatusCode,
    int AssetVersion,
    long? AssetCurrentLocationId,
    long? ExpectedLocationId,
    string? ExpectedLocationName,
    long? LocationFoundId,
    string? LocationFoundName,
    string Status,
    DateTime? CheckedAt,
    string? CheckedByUsername,
    string? Notes,
    string? Adjustment,
    long? IncidentId,
    int Version);

public sealed record InventorySessionDetail(
    long InventorySessionId,
    string Name,
    long? LocationId,
    string? LocationName,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    // Del conteo completo, no de la página ni del filtro.
    IReadOnlyDictionary<string, int> Summary,
    int ToReconcile,
    PagedResult<InventoryRecordItem> Records,
    int Version);

public sealed record GetInventorySessionsQuery(int PageNumber, int PageSize);

public sealed record InventorySessionSummary(
    long InventorySessionId,
    string Name,
    string? LocationName,
    string Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    int TotalRecords,
    int CheckedRecords,
    int FoundRecords,
    string? CreatedByUsername);

public sealed record MarkInventoryRecordNotFoundCommand(long InventorySessionId, long InventoryRecordId, int ExpectedVersion);

public sealed record MarkInventoryRecordNotFoundResponse(long InventoryRecordId, string Status, int Version);

/// <param name="InventoryCode">Lo que trae la etiqueta (QR, lector USB o tecleado).</param>
/// <param name="LocationFoundId">Dónde se encontró; sin valor, el área del conteo.</param>
public sealed record ScanInventoryAssetCommand(
    long InventorySessionId,
    string InventoryCode,
    long? LocationFoundId,
    string? Notes);

public sealed record ScanInventoryAssetResponse(
    long InventoryRecordId,
    long AssetId,
    string InventoryCode,
    string Status,
    // Ya estaba registrado como encontrado (escaneo repetido): no cambia nada.
    bool AlreadyChecked,
    string AssetStatusCode);
