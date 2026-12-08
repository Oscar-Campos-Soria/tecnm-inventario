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
    public void Arranque_SinDominios_Falla()
    {
        // El alta es siempre automática: sin dominios institucionales nadie podría entrar.
        var options = Configured();
        options.AllowedEmailDomains = [];

        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, options));

        Assert.Contains("Auth:AllowedEmailDomains", exception.Message);
    }

    [Fact]
    public void Arranque_DevStubFueraDeDevelopment_Falla()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false, Configured(o => o.DevStub = true)));

        Assert.Contains("DevStub", exception.Message);
    }

    [Fact]
    public void Arranque_DevStubFueraDeDevelopment_FallaAunSinBaseUrl()
        => Assert.Throws<InvalidOperationException>(() =>
            SecurityStartupValidator.ValidateExternalProviders(isDevelopment: false,
                new AuthOptions { LoginControl = { DevStub = true } }));

    [Fact]
    public void Arranque_DevStubEnDevelopment_NoFalla()
        => SecurityStartupValidator.ValidateExternalProviders(isDevelopment: true, Configured(o => o.DevStub = true));

    [Fact]
    public void Arranque_LoginControlHttpEnDevelopment_NoFalla()
        => SecurityStartupValidator.ValidateExternalProviders(isDevelopment: true, Configured(o => o.BaseUrl = "http://localhost:5000"));

    [Fact]
    public void DevStub_PorOmision_Apagado()
        => Assert.False(new AuthOptions().LoginControl.DevStub);
}
