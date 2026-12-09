using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Modules.Users;

public sealed record CentralStudent(string? EnrollmentNumber, string? CareerName, int? Semester);

public sealed record CentralPerson(
    Guid Id, string? FirstNames, string? PaternalLastName, string? MaternalLastName,
    string? GoogleEmail, string? MicrosoftEmail, CentralStudent? Student);

/// <summary>Consulta de usuarios de LoginControl (servidor a servidor, mismas credenciales que el canje del login).</summary>
public sealed class LoginControlDirectoryClient(
    IHttpClientFactory httpClients, IOptions<AuthOptions> options, ILogger<LoginControlDirectoryClient> logger)
{
    public const string UnavailableMessage = "No se pudo consultar LoginControl. Inténtalo más tarde.";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private sealed record UsersEnvelope(List<CentralPerson>? Users);

    /// <summary>email (con @) → by-email; sin espacios y con dígito → matrícula; si no → fullName normalizado.</summary>
    public static string PathFor(string q)
    {
        q = q.Trim();
        if (q.Contains('@')) return QueryHelpers.AddQueryString("/api/modules/users/by-email", "email", q);
        if (!q.Any(char.IsWhiteSpace) && q.Any(char.IsDigit)) return $"/api/modules/users/by-enrollment/{Uri.EscapeDataString(q)}";
        var fullName = string.Concat(q.Where(c => !char.IsWhiteSpace(c))).ToLowerInvariant();
        return QueryHelpers.AddQueryString("/api/modules/users", "fullName", fullName);
    }

    public async Task<IReadOnlyList<CentralPerson>> SearchAsync(string q, CancellationToken cancellationToken)
    {
        var path = PathFor(q);
        if (path.StartsWith("/api/modules/users?", StringComparison.Ordinal))
            return (await GetAsync<UsersEnvelope>(path, cancellationToken))?.Users ?? [];
        var one = await GetAsync<CentralPerson>(path, cancellationToken);
        return one is null ? [] : [one];
    }

    public Task<CentralPerson?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
        => GetAsync<CentralPerson>($"/api/modules/users/{id}", cancellationToken);

    // 404 = null. Cualquier otro fallo (red, timeout, 5xx, 400/401/403, sin configurar) = 503 sin detalles.
    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        var central = options.Value.LoginControl;
        if (!central.IsConfigured)
        {
            logger.LogWarning("Directorio LoginControl: Auth:LoginControl sin configurar");
            throw new ExternalServiceUnavailableException(UnavailableMessage);
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(Timeout);
            using var request = new HttpRequestMessage(HttpMethod.Get, central.BaseUrl.TrimEnd('/') + path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", central.ApiKey);
            request.Headers.Add("X-Module-Id", central.ModuleId);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await httpClients.CreateClient("CentralLogin").SendAsync(request, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Directorio LoginControl respondió {Status}", (int)response.StatusCode);
                throw new ExternalServiceUnavailableException(UnavailableMessage);
            }

            return await response.Content.ReadFromJsonAsync<T>(Json, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or NotSupportedException)
        {
            if (cancellationToken.IsCancellationRequested) throw;
            logger.LogWarning("Directorio LoginControl falló: {Error}", ex.GetType().Name);
            throw new ExternalServiceUnavailableException(UnavailableMessage);
        }
    }
}
