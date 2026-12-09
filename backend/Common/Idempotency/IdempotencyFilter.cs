using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Common.Idempotency;

/// <summary>
/// Con la cabecera <c>Idempotency-Key</c>, una mutación (POST/PUT/PATCH/DELETE) repetida con la misma clave
/// no se vuelve a ejecutar: mientras la primera sigue en curso responde 409 y, una vez terminada con éxito,
/// repite su status y cuerpo durante 24 h. Sin cabecera no hace nada.
/// </summary>
// shortcut: caché en memoria, una sola réplica; pasar a tabla idempotency_keys si se escala
public sealed class IdempotencyFilter(IMemoryCache cache, ICurrentUserService currentUser) : IAsyncActionFilter
{
    public const string HeaderName = "Idempotency-Key";
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);
    private static readonly object Gate = new();
    private static readonly object InProgress = new();

    private sealed record Stored(int StatusCode, object? Value);

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var request = context.HttpContext.Request;
        if (HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method)
            || string.IsNullOrWhiteSpace(request.Headers[HeaderName].ToString()))
        {
            await next();
            return;
        }

        var key = $"idem:{currentUser.UserId}:{request.Method}:{request.Path}:{request.Headers[HeaderName]}";
        object? existing;
        lock (Gate)
        {
            if (!cache.TryGetValue(key, out existing))
            {
                cache.Set(key, InProgress, Retention);
            }
        }

        if (existing is Stored stored)
        {
            context.Result = new ObjectResult(stored.Value) { StatusCode = stored.StatusCode };
            return;
        }

        if (existing is not null)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Conflicto",
                Detail = "La solicitud ya se está procesando.",
            }) { StatusCode = StatusCodes.Status409Conflict };
            return;
        }

        var executed = await next();
        var (status, value) = executed.Result switch
        {
            ObjectResult o => (o.StatusCode ?? StatusCodes.Status200OK, o.Value),
            StatusCodeResult s => (s.StatusCode, null),
            EmptyResult => (StatusCodes.Status200OK, null),
            _ => (0, null),
        };

        // Solo se repiten los éxitos; un fallo libera la clave para poder reintentar.
        if (executed.Exception is null && status is >= 200 and < 300)
        {
            cache.Set(key, new Stored(status, value), Retention);
        }
        else
        {
            cache.Remove(key);
        }
    }
}
