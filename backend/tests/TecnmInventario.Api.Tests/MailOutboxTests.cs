using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TecnmInventario.Api.Common.Mail;
using TecnmInventario.Api.Core.Entities;
using TecnmInventario.Api.Modules.Tickets;

namespace TecnmInventario.Api.Tests;

/// <summary>
/// Un título de ticket con saltos de línea no debe bloquear la bandeja de correo: MailMessage rechaza
/// CR/LF en el asunto, y antes esa excepción abortaba cada pasada dejando el correo primero para siempre.
/// </summary>
public class MailOutboxTests
{
    private static readonly MailOptions Enabled = new() { Enabled = true, User = "mesa@test.local", HelpdeskAddress = "mesa@test.local" };

    [Theory]
    [InlineData("Falla\nen el proyector")]
    [InlineData("Falla\ren el proyector")]
    [InlineData("Falla\r\nen el proyector")]
    public void CreateTicket_TituloConSaltoDeLinea_Rechazado(string title)
    {
        var result = new CreateTicketValidator().Validate(new CreateTicketCommand(1, null, title, null, null, null));

        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateTicketCommand.Title));
    }

    [Fact]
    public void CreateTicket_TituloNormal_Aceptado()
    {
        var result = new CreateTicketValidator().Validate(new CreateTicketCommand(1, null, "Falla en el proyector", null, null, null));

        Assert.True(result.IsValid);
    }

    [Fact]
    public async Task Encolar_AsuntoConCaracteresDeControl_SeGuardaEnUnaSolaLinea()
    {
        await using var context = TestDb.Create();
        var queue = new MailQueue(context, Options.Create(Enabled));

        await queue.EnqueueAsync("ana@test.local", "TK-000001 nuevo: Falla\r\nBcc: x@test.local\ten\u0000aula", "cuerpo", CancellationToken.None);

        var subject = Assert.Single(context.Set<MailOutbox>()).Subject;
        Assert.DoesNotContain(subject, char.IsControl);
        Assert.Equal("TK-000001 nuevo: Falla Bcc: x@test.local en aula", subject);
        // El asunto limpio debe poder construirse como MailMessage.
        using var _ = MailOutboxSender.CreateMessage(Enabled, "ana@test.local", subject, "cuerpo");
    }

    [Fact]
    public async Task Pasada_CorreoConAsuntoInvalido_NoBloqueaLaCola()
    {
        await using var context = TestDb.Create();
        // Fila heredada (encolada antes de la limpieza): el asunto trae un salto de línea.
        context.Set<MailOutbox>().AddRange(
            Pending("ana@test.local", "TK-000001 nuevo: Falla\nen el proyector"),
            Pending("luis@test.local", "TK-000002 nuevo: Sin red"));
        await context.SaveChangesAsync();
        var sent = new List<string>();

        await MailOutboxSender.SendPendingAsync(context, Enabled, (m, _) => { sent.Add(m.Subject); return Task.CompletedTask; },
            NullLogger.Instance, CancellationToken.None);

        var rows = await context.Set<MailOutbox>().OrderBy(m => m.MailOutboxId).ToListAsync();
        Assert.Equal(["TK-000002 nuevo: Sin red"], sent);
        Assert.Null(rows[0].SentAt);
        Assert.Equal(1, rows[0].Attempts);
        Assert.False(string.IsNullOrEmpty(rows[0].LastError));
        Assert.True(rows[0].NextAttemptAt > DateTime.UtcNow);
        Assert.NotNull(rows[1].SentAt);
    }

    [Fact]
    public async Task Pasada_ExcepcionInesperadaAlEnviar_SoloAfectaAEseCorreo()
    {
        await using var context = TestDb.Create();
        context.Set<MailOutbox>().AddRange(Pending("ana@test.local", "Uno"), Pending("luis@test.local", "Dos"));
        await context.SaveChangesAsync();

        await MailOutboxSender.SendPendingAsync(context, Enabled, (m, _) => m.Subject == "Uno"
                ? throw new ArgumentException("fallo inesperado")
                : Task.CompletedTask,
            NullLogger.Instance, CancellationToken.None);

        var rows = await context.Set<MailOutbox>().OrderBy(m => m.MailOutboxId).ToListAsync();
        Assert.Equal(1, rows[0].Attempts);
        Assert.Null(rows[0].SentAt);
        Assert.NotNull(rows[1].SentAt);
    }

    [Fact]
    public async Task Pasada_Cancelada_NoCuentaComoIntento()
    {
        await using var context = TestDb.Create();
        context.Set<MailOutbox>().Add(Pending("ana@test.local", "Uno"));
        await context.SaveChangesAsync();
        using var cts = new CancellationTokenSource();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => MailOutboxSender.SendPendingAsync(context, Enabled,
            (_, _) => { cts.Cancel(); throw new OperationCanceledException(cts.Token); },
            NullLogger.Instance, cts.Token));

        Assert.Equal(0, (await context.Set<MailOutbox>().SingleAsync()).Attempts);
    }

    private static MailOutbox Pending(string to, string subject) => new()
    {
        ToAddress = to,
        Subject = subject,
        Body = "cuerpo",
        NextAttemptAt = DateTime.UtcNow.AddMinutes(-1),
        CreatedAt = DateTime.UtcNow,
    };
}
