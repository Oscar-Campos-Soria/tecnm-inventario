using Microsoft.EntityFrameworkCore;
using TecnmInventario.Api.Common.Security;
using TecnmInventario.Api.Data;

namespace TecnmInventario.Api.Tests;

/// <summary>
/// Subcheckpoint 5.2: AllowedHosts al arrancar (P4).
/// </summary>
public class Fase52ValidacionesTests
{
    [Theory]
    [InlineData("*")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("intranet.ejemplo.edu.mx;*")]
    public void Arranque_AllowedHostsAsteriscoFueraDeDevelopment_Falla(string? allowedHosts)
    {
        var exception = Assert.Throws<InvalidOperationException>(
            () => SecurityStartupValidator.ValidateAllowedHosts(isDevelopment: false, allowedHosts));

        Assert.Contains("AllowedHosts", exception.Message);
    }

    [Fact]
    public void Arranque_AllowedHostsExplicitoODevelopment_NoFalla()
    {
        SecurityStartupValidator.ValidateAllowedHosts(isDevelopment: false, "intranet.ejemplo.edu.mx;localhost");
        SecurityStartupValidator.ValidateAllowedHosts(isDevelopment: true, "*");
    }
}
