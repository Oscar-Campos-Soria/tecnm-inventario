using System.Net;
using Npgsql;

namespace TecnmInventario.Api.Tests.Integration;

// Administrador local de la CLI (tecnm → Admin): entra con un código de un solo uso solo mientras LoginControl no esté
// configurado; al configurarlo se rechazan el enlace, la sesión abierta y su refresh. HTTP + PostgreSQL real.
[Trait("Category", "Integration")]
public sealed class LocalAdminTests : MaintenanceTestBase
{
    public LocalAdminTests(PostgresContainerFixture fixture)
        : base(fixture) { }

    private const string JwtSecret = "Jwt:Secret";

    [DockerFact]
    public async Task EntraUnaVez_YSeBloqueaAlConfigurarLoginControl()
    {
        var db = await CreateDatabaseAsync();
        var secret = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
        var code = await NewCodeAsync(db);
        string cookies;

        await using (var open = new ApiFactory(db.ConnectionString, new Dictionary<string, string?> { [JwtSecret] = secret }))
        {
            using var client = Fase52PerimetroTests.NewClient(open);
            var entered = await LoginAsync(client, code);
            Assert.DoesNotContain("error=", entered.Headers.Location!.ToString());
            cookies = string.Join("; ", entered.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));
            Assert.Equal(HttpStatusCode.OK, (await MeAsync(client, cookies)).StatusCode);

            Assert.Contains("local_vencido", (await LoginAsync(client, code)).Headers.Location!.ToString());
            Assert.Contains("local_vencido", (await LoginAsync(client, "ABC")).Headers.Location!.ToString());
            var expired = await NewCodeAsync(db);
            await db.ExecuteAsync("update inventario.cli_auth_codes set expires_at = now() - interval '1 second' where used_at is null");
            Assert.Contains("local_vencido", (await LoginAsync(client, expired)).Headers.Location!.ToString());
        }

        Assert.Equal(1, await db.ScalarAsync<long>("select count(*) from inventario.app_users where username = 'admin:local'"));
        Assert.Equal(1, await db.ScalarAsync<long>("select count(*) from inventario.audit_log where table_name = 'cli_auth_codes' and action = 'UPDATE'"));

        var fresh = await NewCodeAsync(db);
        await using var locked = new ApiFactory(db.ConnectionString, new Dictionary<string, string?>
        {
            [JwtSecret] = secret,
            ["Auth:LoginControl:BaseUrl"] = "https://login.test",
            ["Auth:AllowedEmailDomains:0"] = "test.local",
            ["Auth:AdminEmails:0"] = "admin@test.local",
            ["Auth:LoginControl:ModuleId"] = Guid.NewGuid().ToString(),
            ["Auth:LoginControl:ApiKey"] = new string('k', 64),
        });
        using var lockedClient = Fase52PerimetroTests.NewClient(locked);
        Assert.Contains("local_bloqueado", (await LoginAsync(lockedClient, fresh)).Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, (await MeAsync(lockedClient, cookies)).StatusCode);

        using var refresh = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refresh.Headers.Add("Cookie", cookies);
        refresh.Headers.Add("X-CSRF-Token", cookies.Split("; ").First(c => c.Contains("csrf", StringComparison.OrdinalIgnoreCase)).Split('=', 2)[1]);
        Assert.Equal(HttpStatusCode.Unauthorized, (await lockedClient.SendAsync(refresh)).StatusCode);
        Assert.Equal(0, await db.ScalarAsync<long>("select count(*) from inventario.refresh_tokens where revoked_at is null"));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string code) => client.GetAsync($"/api/auth/local-admin?code={code}");

    private static async Task<HttpResponseMessage> MeAsync(HttpClient client, string cookies)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Add("Cookie", cookies);
        return await client.SendAsync(request);
    }

    // El mismo SQL que ejecuta la CLI; aquí :'h' se sustituye por el literal del hash.
    private static async Task<string> NewCodeAsync(PostgresDatabase db)
    {
        var code = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        await using var connection = new NpgsqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            TecnmCli.Deployment.LocalAdminSql.Replace(":'h'", $"'{TecnmCli.Deployment.HashCode(code)}'"), connection);
        await command.ExecuteNonQueryAsync();
        return code;
    }
}
