using TecnmInventario.Api.Common.Security;

namespace TecnmInventario.Api.Tests;

/// <summary>
/// C2 (M1/M2): fuera de Development, LoginControl configurado (BaseUrl no vacío)
/// de forma insegura impide arrancar. Sin BaseUrl no está configurado y no exige nada.
/// </summary>
public class SecurityStartupLoginControlTests
{
    private static AuthOptions Configured(Action<AuthOptions.LoginControlOptions>? change = null)
    {
        var options = new AuthOptions { AllowedEmailDomains = ["ejemplo.test"] };
        options.LoginControl.BaseUrl = "https://login.ejemplo.test";
        options.LoginControl.ModuleId = "00000000-0000-0000-0000-0000000000c2";
        options.LoginControl.ApiKey = "clave-ficticia-de-prueba";
        change?.Invoke(options.LoginControl);
        return options;
    }

    [Fact]
    public void Arranque_LoginControlBienConfigurado_NoFalla()
        => SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, Configured());

    [Fact]
    public void Arranque_LoginControlSinBaseUrl_NoExigeNada()
        => SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, new AuthOptions());

    [Theory]
    [InlineData("http://login.ejemplo.test")]
    [InlineData("login.ejemplo.test")]
    [InlineData("ftp://login.ejemplo.test")]
    public void Arranque_LoginControlSinHttps_Falla(string baseUrl)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, Configured(o => o.BaseUrl = baseUrl)));

        Assert.Contains("Auth:LoginControl:BaseUrl", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Arranque_LoginControlSinApiKey_Falla(string apiKey)
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, Configured(o => o.ApiKey = apiKey)));

        Assert.Contains("Auth:LoginControl:ApiKey", exception.Message);
    }

    [Fact]
    public void Arranque_LoginControlSinModuleId_Falla()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, Configured(o => o.ModuleId = "")));

        Assert.Contains("Auth:LoginControl:ModuleId", exception.Message);
    }

    [Fact]
    public void Arranque_AltaAutomaticaSinDominios_Falla()
    {
        var options = Configured(o => o.AutoProvision = true);
        options.AllowedEmailDomains = [];

        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, options));

        Assert.Contains("Auth:AllowedEmailDomains", exception.Message);
    }

    [Fact]
    public void Arranque_SinAltaAutomaticaNiDominios_NoFalla()
    {
        // Sin dominios nadie se liga por correo (falla cerrado), pero el vínculo por UUID sigue sirviendo.
        var options = Configured(o => o.AutoProvision = false);
        options.AllowedEmailDomains = [];

        SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, options);
    }

    [Fact]
    public void Arranque_LoginControlHttpEnDevelopment_NoFalla()
        => SecurityStartupValidator.ValidateExternalProviders(isDevelopment: true, Configured(o => o.BaseUrl = "http://localhost:5000"));

    [Fact]
    public void AltaAutomatica_PorOmision_Apagada()
        => Assert.False(new AuthOptions().LoginControl.AutoProvision);
}
