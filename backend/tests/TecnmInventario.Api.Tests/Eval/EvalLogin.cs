using System.Net;

namespace TecnmInventario.Api.Tests.Eval;

/// <summary>
/// Sesión de evaluación por LoginControl: la API de desarrollo con Auth:LoginControl:DevStub=true simula el contrato en
/// GET {api}/modules/dev-launch?email=...; el cliente sigue las redirecciones y se queda con las cookies de sesión.
/// El correo (p. ej. zz_ia_admin@test.local) decide el rol: los de Auth:AdminEmails entran como ADMIN, el resto como USUARIO_GENERAL.
/// </summary>
internal static class EvalLogin
{
    public static async Task<HttpClient> OpenAsync(string api, string email, TimeSpan timeout)
    {
        var cookies = new CookieContainer();
        var client = new HttpClient(new HttpClientHandler { CookieContainer = cookies }) { BaseAddress = new Uri(api), Timeout = timeout };
        using var launch = await client.GetAsync($"modules/dev-launch?email={Uri.EscapeDataString(email)}");
        var csrf = cookies.GetCookies(client.BaseAddress).FirstOrDefault(c => c.Name == "tecnm_csrf")?.Value;
        Assert.True(csrf is not null, $"Entrada de {email} por LoginControl (DevStub): HTTP {(int)launch.StatusCode}, sin sesión.");
        client.DefaultRequestHeaders.Add("X-CSRF-Token", csrf);
        return client;
    }
}
