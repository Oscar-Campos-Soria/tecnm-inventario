namespace TecnmInventario.Api.Common.Errors;

/// <summary>Un servicio externo (LoginControl) no respondió o rechazó las credenciales del módulo. Se mapea a 503.</summary>
public class ExternalServiceUnavailableException(string message) : Exception(message);
