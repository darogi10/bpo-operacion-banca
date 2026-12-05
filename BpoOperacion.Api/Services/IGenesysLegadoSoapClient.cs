namespace BpoOperacion.Api.Services;

// Record inmutable que representa el resultado obtenido desde el servicio SOAP externo (Genesys / autorizador)
public record ResultadoIntegracionGenesys(
    // Estado reportado por la integración (ej. "InteraccionActiva", "EnEspera", "Contingencia")
    string EstadoAutorizadorGenesys,
    // Mensaje descriptivo de lo ocurrido en la integración externa
    string DetalleIntegracion,
    // Indica si el servicio respondió con falla, timeout o cayó en contingencia
    bool IntegracionDegradada
);

// Contrato del cliente SOAP para desacoplar el servicio operativo del protocolo XML/HTTP
public interface IGenesysLegadoSoapClient
{
    // Consulta en el servicio SOAP el estado de interacción/autorizador para un documento y canal dados
    Task<ResultadoIntegracionGenesys> ConsultarEstadoInteraccionAsync(
        string documento,
        string canal,
        CancellationToken ct = default);
}