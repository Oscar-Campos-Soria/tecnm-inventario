namespace TecnmInventario.Api.Modules.Assistant;

/// <summary>Pregunta al asistente. Solo lee (herramientas = queries existentes); no escribe en la BD.</summary>
public sealed record AskAssistantCommand(Guid? ConversationId, string Question);

/// <summary>Model: el que atendió esta respuesta según el gateway (null si no lo informó). Tokens: total de la pregunta con el router; 0 si salió de caché.</summary>
public sealed record AskAssistantResponse(Guid ConversationId, string Answer, IReadOnlyList<AssistantStep> Steps, string? Model = null, int Tokens = 0, bool FromCache = false);

/// <summary>Borra la memoria de una conversación (botón "nueva conversación"). Solo la del propio usuario.</summary>
public sealed record EndConversationCommand(Guid ConversationId);

/// <summary>¿El asistente responde y qué puede consultar este usuario? La pantalla oculta el botón si no responde.</summary>
public sealed record GetAssistantStatusQuery;

/// <summary>Model: combo configurado; la respuesta de cada mensaje trae el modelo real que atendió.</summary>
public sealed record GetAssistantStatusResponse(bool Enabled, IReadOnlyList<string> Tools, string? Model = null);

/// <summary>Resumen para quien atiende tickets (tickets.manage): lo que Tecsito le dice al abrir el chat y el número del botón.</summary>
public sealed record GetBriefingQuery;

public sealed record BriefingTicket(long TicketId, string Title, string RequesterName, DateTime CreatedAt, int Version, bool FromTecsito);

/// <summary>Unassigned: abiertos sin técnico. FromTecsito: de esos, los creados con Tecsito.</summary>
public sealed record GetBriefingResponse(int Unassigned, int FromTecsito, IReadOnlyList<BriefingTicket> Latest);

public sealed record CapabilityParameter(string Name, string Type, bool Required, string? Description, IReadOnlyList<string>? Values);

/// <summary>
/// Kind: Consulta (lee) o Borrador (prepara algo que el usuario confirma en pantalla). Permission null: cualquier
/// usuario del asistente. Source: queries que ejecuta (los handlers aplican sus validaciones y filtros por usuario).
/// </summary>
public sealed record CapabilityResponse(
    string Id,
    string Summary,
    string Description,
    string Kind,
    string? Permission,
    string Source,
    IReadOnlyList<CapabilityParameter> Parameters);

/// <summary>Registro de capacidades del asistente que el rol del usuario puede usar (generado de las herramientas).</summary>
public sealed record GetCapabilitiesQuery;
