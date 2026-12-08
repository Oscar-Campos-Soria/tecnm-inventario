using Mediator;
using TecnmInventario.Api.Features.Assistant.Shared;

namespace TecnmInventario.Api.Features.Assistant.AskAssistant;

/// <summary>Pregunta al asistente. Solo lee (herramientas = queries existentes); no escribe en la BD.</summary>
public sealed record AskAssistantCommand(Guid? ConversationId, string Question) : ICommand<AskAssistantResponse>;

/// <summary>Model: el que atendió esta respuesta según el gateway (null si no lo informó).</summary>
public sealed record AskAssistantResponse(Guid ConversationId, string Answer, IReadOnlyList<AssistantStep> Steps, string? Model = null);
