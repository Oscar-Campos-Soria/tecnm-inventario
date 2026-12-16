using System.Net;

namespace TecnmInventario.Api.Tests.Integration;

public sealed class InventoryHubTests
{
    [Fact]
    public async Task Hub_existe_y_sin_sesion_responde_401()
    {
        await using var factory = new ApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsync("/api/hubs/inventory/negotiate?negotiateVersion=1", null);

        // 401 (no el 404 del fallback de /api): el hub está mapeado y exige sesión.
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
