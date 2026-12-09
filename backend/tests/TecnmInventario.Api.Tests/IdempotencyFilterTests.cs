using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using TecnmInventario.Api.Common.Idempotency;

namespace TecnmInventario.Api.Tests;

public class IdempotencyFilterTests
{
    private static ActionExecutingContext NewContext(string method, string? key)
    {
        var http = new DefaultHttpContext();
        http.Request.Method = method;
        http.Request.Path = "/api/assets";
        if (key is not null) http.Request.Headers[IdempotencyFilter.HeaderName] = key;
        return new ActionExecutingContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()), [], new Dictionary<string, object?>(), new object());
    }

    private static ActionExecutionDelegate Next(ActionExecutingContext ctx, IActionResult result, Action? onRun = null)
        => () =>
        {
            onRun?.Invoke();
            ctx.Result = result;
            return Task.FromResult(new ActionExecutedContext(ctx, [], new object()) { Result = result });
        };

    private static IdempotencyFilter NewFilter() => new(new MemoryCache(new MemoryCacheOptions()), new FakeCurrentUser());

    [Fact]
    public async Task Misma_clave_repite_status_y_cuerpo_sin_ejecutar_otra_vez()
    {
        var filter = NewFilter();
        var runs = 0;
        var first = NewContext("POST", "k1");
        await filter.OnActionExecutionAsync(first, Next(first, new ObjectResult("creado") { StatusCode = 201 }, () => runs++));

        var second = NewContext("POST", "k1");
        await filter.OnActionExecutionAsync(second, Next(second, new ObjectResult("otro"), () => runs++));

        var replay = Assert.IsType<ObjectResult>(second.Result);
        Assert.Equal(201, replay.StatusCode);
        Assert.Equal("creado", replay.Value);
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task Solicitud_en_curso_con_la_misma_clave_responde_409()
    {
        var filter = NewFilter();
        var first = NewContext("POST", "k2");
        var inFlight = filter.OnActionExecutionAsync(first, async () =>
        {
            var second = NewContext("POST", "k2");
            await filter.OnActionExecutionAsync(second, Next(second, new OkResult()));
            Assert.Equal(409, Assert.IsType<ObjectResult>(second.Result).StatusCode);
            return new ActionExecutedContext(first, [], new object()) { Result = new OkResult() };
        });
        await inFlight;
    }

    [Fact]
    public async Task Sin_cabecera_o_en_GET_no_hace_nada()
    {
        var filter = NewFilter();
        var runs = 0;
        foreach (var (method, key) in new[] { ("POST", (string?)null), ("GET", "k3") })
        {
            var ctx = NewContext(method, key);
            await filter.OnActionExecutionAsync(ctx, Next(ctx, new OkResult(), () => runs++));
            await filter.OnActionExecutionAsync(ctx, Next(ctx, new OkResult(), () => runs++));
        }

        Assert.Equal(4, runs);
    }
}
