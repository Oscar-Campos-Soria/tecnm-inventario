using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Ai;
using TecnmInventario.Api.Common.Authorization;
using TecnmInventario.Api.Common.Behaviors;
using TecnmInventario.Api.Common.Domain;
using TecnmInventario.Api.Common.Errors;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Data;
using TecnmInventario.Api.Modules.Tickets;

namespace TecnmInventario.Api.Modules.Assistant;

public sealed partial class AssistantService
{
    // Misma primera pregunta del mismo usuario: se responde sin el modelo (cada respuesta cuesta segundos y ~2-3 mil tokens).
    // shortcut: la respuesta puede tener hasta 5 min de antigüedad; si se nota, bajar CacheFor o invalidar al escribir.
    public static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Marca que la tarjeta de Tecsito agrega al final de la descripción al crear el ticket.
    /// shortcut: marca en el texto porque tickets no tiene columna de origen; si se agrega (propuesta en plans/pendientes-dic9.md), filtrar por ella.
    /// </summary>
    public const string TicketTag = "[Creado con Tecsito]";
    public const int LatestCount = 5;

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    private readonly IAiClient _ai;
    private readonly ConversationStore _conversations;
    private readonly AssistantOrchestrator _orchestrator;
    private readonly ICurrentUserService _currentUser;
    private readonly IMemoryCache _cache;
    private readonly ILogger<AssistantService> _logger;
    private readonly TecnmInventarioDbContext _context;
    private readonly IRolePermissionService _permissions;
    private readonly string _model;
    private readonly IValidationRunner _validation;

    public AssistantService(IAiClient ai, ConversationStore conversations, AssistantOrchestrator orchestrator,
        ICurrentUserService currentUser, IMemoryCache cache, ILogger<AssistantService> logger,
        TecnmInventarioDbContext context, IRolePermissionService permissions, IOptions<AiOptions> options,
        IValidationRunner validation)
    {
        _ai = ai;
        _conversations = conversations;
        _orchestrator = orchestrator;
        _currentUser = currentUser;
        _cache = cache;
        _logger = logger;
        _context = context;
        _permissions = permissions;
        _model = options.Value.Model;
        _validation = validation;
    }

    public async Task<AskAssistantResponse> AskAssistantAsync(AskAssistantCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var userId = _currentUser.UserId ?? throw new ForbiddenAccessException("Sesión no válida.");
        var role = _currentUser.RoleCode ?? throw new ForbiddenAccessException("Sesión no válida.");
        // Sin caracteres invisibles: lo que el modelo lee es lo mismo que la persona ve.
        var question = AiText.Clean(command.Question).Trim();
        if (question.Length == 0) throw new BusinessRuleViolationException("Escribe una pregunta.");
        if (!await _ai.IsAvailableAsync(cancellationToken))
            throw new BusinessRuleViolationException("El asistente IA no está disponible en este momento.");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var conversation = _conversations.GetOrStart(userId, command.ConversationId);
        // Una pregunta a la vez por conversación: la siguiente depende de la memoria de la anterior.
        await conversation.Lock.WaitAsync(cancellationToken);
        try
        {
            // Por usuario y rol (nunca se cruzan datos entre personas) y solo sin conversación previa: el seguimiento
            // ("¿y cuáles…?") depende de lo anterior.
            var key = conversation.Turns.Count == 0 ? $"assistant:answer:{userId}:{role}:{Spaces().Replace(AiText.Plain(question), " ")}" : null;
            if (key is not null && _cache.TryGetValue(key, out CachedAnswer? hit) && hit is not null)
            {
                conversation.Add(new ConversationTurn(question, hit.Work.Select(w => (JsonObject)w.DeepClone()).ToList(), hit.Answer));
                conversation.LastModel = hit.Model;
                _logger.LogInformation("Asistente: pregunta rol={Role} desde caché", role);
                await RecordUsageAsync(userId, role, hit.Model, hit.Steps, 0, 0, watch.ElapsedMilliseconds, fromCache: true, cancellationToken);
                return new AskAssistantResponse(conversation.Id, hit.Answer, hit.Steps, hit.Model, 0, true);
            }

            var (answer, steps, tokens, rounds, ms) = await _orchestrator.AskAsync(conversation, role, question, cancellationToken);
            // Un borrador (ticket o incidente) no se repite (se crearía dos veces) ni se guarda una respuesta con errores.
            if (key is not null && steps.All(s => s.Error is null && s.Tool is not ("proponer_ticket" or "proponer_incidente")))
                _cache.Set(key, new CachedAnswer(answer, steps, conversation.Turns[^1].Work.Select(w => (JsonObject)w.DeepClone()).ToList(), conversation.LastModel), CacheFor);
            await RecordUsageAsync(userId, role, conversation.LastModel, steps, tokens, rounds, ms, fromCache: false, cancellationToken);
            return new AskAssistantResponse(conversation.Id, answer, steps, conversation.LastModel, tokens);
        }
        catch (AiUnavailableException ex)
        {
            throw new BusinessRuleViolationException(ex.Message);
        }
        finally
        {
            conversation.Lock.Release();
        }
    }

    /// <summary>Una fila por pregunta (sin su texto). Si falla, solo se avisa: la respuesta ya está lista.</summary>
    private async Task RecordUsageAsync(long userId, string role, string? model, IReadOnlyList<AssistantStep> steps,
        int tokens, int rounds, long ms, bool fromCache, CancellationToken ct)
    {
        try
        {
            _context.AssistantUsages.Add(new AssistantUsage
            {
                UserId = userId, RoleCode = role, Tokens = tokens, Model = model is { Length: > 120 } ? model[..120] : model,
                Tools = string.Join(",", steps.Select(s => s.Tool).Distinct()) is { Length: > 0 } t ? (t.Length > 300 ? t[..300] : t) : null,
                Rounds = rounds, DurationMs = (int)Math.Min(ms, int.MaxValue), FromCache = fromCache, HadError = steps.Any(s => s.Error is not null),
            });
            await _context.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Asistente: no se pudo registrar el uso");
        }
    }

    private sealed record CachedAnswer(string Answer, IReadOnlyList<AssistantStep> Steps, IReadOnlyList<JsonObject> Work, string? Model);

    public async Task EndConversationAsync(EndConversationCommand command, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(command, cancellationToken);
        var userId = _currentUser.UserId ?? throw new ForbiddenAccessException("Sesión no válida.");
        if (!_conversations.Remove(userId, command.ConversationId))
            throw new KeyNotFoundException("La conversación no existe o ya expiró.");
    }

    public async Task<GetAssistantStatusResponse> GetAssistantStatusAsync(GetAssistantStatusQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var role = _currentUser.RoleCode ?? throw new ForbiddenAccessException("Sesión no válida.");
        var tools = await _orchestrator.AllowedToolsAsync(role, cancellationToken, _currentUser.UserId);
        return new GetAssistantStatusResponse(await _ai.IsAvailableAsync(cancellationToken), tools.Select(t => t.Name).ToList(), _model);
    }

    public async Task<GetBriefingResponse> GetBriefingAsync(GetBriefingQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        if (!await TicketAccess.IsManagerAsync(_permissions, _currentUser, cancellationToken))
            throw new ForbiddenAccessException("Solo quien atiende tickets puede ver este resumen.");

        var open = TicketStatusCodes.Open.ToArray();
        var unassigned = _context.Tickets.AsNoTracking().Where(t => t.AssignedTo == null && open.Contains(t.Status));
        var total = await unassigned.CountAsync(cancellationToken);
        var fromTecsito = await unassigned.CountAsync(t => t.Description != null && t.Description.Contains(TicketTag), cancellationToken);
        var latest = await unassigned.OrderByDescending(t => t.CreatedAt).Take(LatestCount)
            .Select(t => new
            {
                t.TicketId, t.Title, t.CreatedAt, t.Version,
                Requester = t.Requester.FirstName + " " + t.Requester.LastName,
                Mine = t.Description != null && t.Description.Contains(TicketTag),
            }).ToListAsync(cancellationToken);
        return new GetBriefingResponse(total, fromTecsito,
            latest.Select(t => new BriefingTicket(t.TicketId, t.Title, t.Requester.Trim(), t.CreatedAt, t.Version, t.Mine)).ToList());
    }

    public async Task<IReadOnlyList<CapabilityResponse>> GetCapabilitiesAsync(GetCapabilitiesQuery query, CancellationToken cancellationToken)
    {
        await _validation.ValidateAsync(query, cancellationToken);
        var role = _currentUser.RoleCode ?? throw new ForbiddenAccessException("Sesión no válida.");
        var catalog = await AiCatalog.LoadAsync(_context, cancellationToken);
        var tools = await _orchestrator.AllowedToolsAsync(role, cancellationToken, _currentUser.UserId);
        return tools.Select(t => new CapabilityResponse(t.Name, t.Summary, t.Description, t.Kind.ToString(), t.Permission, t.Source,
            Parameters(t.Parameters(catalog)))).ToList();
    }

    private static List<CapabilityParameter> Parameters(JsonObject schema)
    {
        var required = (schema["required"] as JsonArray ?? []).Select(n => n?.ToString()).ToHashSet();
        return (schema["properties"] as JsonObject ?? []).Select(p => new CapabilityParameter(
            p.Key,
            p.Value?["type"]?.ToString() ?? "string",
            required.Contains(p.Key),
            p.Value?["description"]?.ToString(),
            (p.Value?["enum"] as JsonArray)?.Select(v => v!.ToString()).ToList())).ToList();
    }
}
