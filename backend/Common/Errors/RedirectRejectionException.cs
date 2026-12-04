namespace TecnmInventario.Api.Common.Errors;

/// <summary>
/// Rechazo de un flujo de navegador (login federado o central) que debe terminar en
/// una redirección y no en un ProblemDetails. Se lanza para que <c>TransactionBehavior</c>
/// revierta la transacción; <c>ExceptionHandlingMiddleware</c> la convierte en 302 hacia
/// <see cref="Location"/>, ya fuera de la transacción.
/// </summary>
public sealed class RedirectRejectionException : Exception
{
    public RedirectRejectionException(string location, string reason)
        : base(reason)
    {
        Location = location;
    }

    /// <summary>URL absoluta construida por el handler (nunca a partir de datos del cliente).</summary>
    public string Location { get; }
}
