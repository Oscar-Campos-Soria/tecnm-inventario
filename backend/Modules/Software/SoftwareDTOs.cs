using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Pagination;

namespace TecnmInventario.Api.Modules.Software;

public sealed record CreateSoftwareCommand(string Name, string? Vendor, long? SoftwareTypeId);

public sealed record CreateSoftwareResponse(long SoftwareId, string Name, string? Vendor, int Version);

public sealed record DeleteSoftwareCommand(long SoftwareId, int ExpectedVersion);

public sealed record DeleteSoftwareResponse(long SoftwareId, bool Deleted);

public sealed record GetSoftwareQuery(int PageNumber, int PageSize, string? Search, long? SoftwareTypeId);

public sealed record GetSoftwareResponse(
    long SoftwareId,
    string Name,
    string? Vendor,
    long? SoftwareTypeId,
    string? SoftwareTypeName,
    int LicenseCount,
    int InstallCount,
    int Version);

public sealed record UpdateSoftwareCommand(
    long SoftwareId, int ExpectedVersion, string Name, string? Vendor, long? SoftwareTypeId);

public sealed record UpdateSoftwareResponse(long SoftwareId, string Name, string? Vendor, int Version);
