using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Modules.Assistant;

[ApiController]
[Route("api/assistant")]
[Authorize(Policy = "assistant.use")]
public class AssistantController : ControllerBase
{
    private readonly AssistantService _service;

    public AssistantController(AssistantService service)
    {
        _service = service;
    }

    [HttpGet("status")]
    public async Task<ActionResult<GetAssistantStatusResponse>> Status(CancellationToken cancellationToken)
        => Ok(await _service.GetAssistantStatusAsync(new GetAssistantStatusQuery(), cancellationToken));

    // Resumen proactivo y número del botón para quien atiende tickets (la pantalla lo consulta cada ~60 s).
    [HttpGet("briefing")]
    public async Task<ActionResult<GetBriefingResponse>> Briefing(CancellationToken cancellationToken)
        => Ok(await _service.GetBriefingAsync(new GetBriefingQuery(), cancellationToken));

    [HttpGet("capabilities")]
    public async Task<ActionResult<IReadOnlyList<CapabilityResponse>>> Capabilities(CancellationToken cancellationToken)
        => Ok(await _service.GetCapabilitiesAsync(new GetCapabilitiesQuery(), cancellationToken));

    [HttpPost("ask")]
    [EnableRateLimiting(RateLimitPolicies.AssistantAsk)]
    public async Task<ActionResult<AskAssistantResponse>> Ask(AskAssistantCommand command, CancellationToken cancellationToken)
        => Ok(await _service.AskAssistantAsync(command, cancellationToken));

    [HttpDelete("conversations/{conversationId:guid}")]
    public async Task<IActionResult> EndConversation(Guid conversationId, CancellationToken cancellationToken)
    {
        await _service.EndConversationAsync(new EndConversationCommand(conversationId), cancellationToken);
        return NoContent();
    }
}
