// Importa DTOs de entrada y salida
using BpoOperacion.Api.Models;
// Importa el contrato del repositorio con Dapper
using BpoOperacion.Api.Repositories;

namespace BpoOperacion.Api.Services;

// Servicio que coordina repositorios e integraciones externas manteniendo el foco en SLA y resiliencia
public class GestionOperativaService : IGestionOperativaService
{
    // Repositorio para leer/escribir información de titulares y gestiones en SQL Server o en memoria
    private readonly IGestionBancariaRepository _repository;

    // Cliente SOAP para consultar el estado de interacción/autorizador (Genesys / legado)
    private readonly IGenesysLegadoSoapClient _soapClient;

    // Logger para registrar trazas operativas y advertencias sin romper el flujo
    private readonly ILogger<GestionOperativaService> _logger;

    // Inyección por constructor de dependencias registradas en Program.cs
    public GestionOperativaService(
        IGestionBancariaRepository repository,
        IGenesysLegadoSoapClient soapClient,
        ILogger<GestionOperativaService> logger)
    {
        _repository = repository;
        _soapClient = soapClient;
        _logger = logger;
    }

    // Consulta consolidada del titular para el panel de contact center
    public async Task<ConsultaTitularBancaDto?> ConsultarTitularOperacionAsync(
        string documento,
        string canal = "Voz",
        CancellationToken ct = default)
    {
        // Normaliza el documento eliminando espacios accidentales en los extremos
        var documentoLimpio = documento.Trim();

        // Normaliza el canal (ej. "Voz", "Chat", "Backoffice"); usa "Voz" si viene vacío
        var canalLimpio = string.IsNullOrWhiteSpace(canal) ? "Voz" : canal.Trim();

        // 1. Consulta primero los datos maestros del titular en base de datos
        var titular = await _repository.ObtenerTitularPorDocumentoAsync(documentoLimpio, ct);

        // Si el titular no existe, retornamos null para que el controlador responda 404 Not Found
        if (titular is null)
        {
            return null;
        }

        // 2. Dispara en paralelo la consulta del historial (BD) y el estado externo (SOAP)
        // Así reducimos el tiempo total de espera frente a la operación secuencial y cuidamos el SLA
        var historialTask = _repository.ObtenerHistorialGestionesAsync(documentoLimpio, limite: 20, ct);
        var integracionTask = ConsultarIntegracionConContingenciaAsync(documentoLimpio, canalLimpio, ct);

        // Espera a que ambas tareas terminen (respetando CancellationToken)
        await Task.WhenAll(historialTask, integracionTask);

        // Obtiene los resultados ya resueltos de ambas tareas
        var historial = await historialTask;
        var integracion = await integracionTask;

        // 3. Construye una alerta operativa clara si hay bloqueo preventivo o falla en la integración
        var alerta = ConstruirAlertaOperativa(titular.EstadoProducto, integracion);

        // 4. Completa los campos consolidados del DTO antes de enviarlo al controlador/React
        titular.EstadoAutorizadorGenesys = integracion.EstadoAutorizadorGenesys;
        titular.DetalleIntegracion = integracion.DetalleIntegracion;
        titular.IntegracionDegradada = integracion.IntegracionDegradada;
        titular.AlertaOperativa = alerta;
        titular.ConsultadoEnUtc = DateTime.UtcNow;
        titular.HistorialGestiones = historial;

        return titular;
    }

    // Registra una nueva gestión realizada por el asesor en la campaña bancaria
    public async Task<GestionBancariaDto> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default)
    {
        // Limpia y normaliza los campos de entrada antes de persistir
        var requestNormalizado = new RegistrarGestionBancariaRequest
        {
            Documento = request.Documento.Trim(),
            Canal = string.IsNullOrWhiteSpace(request.Canal) ? "Voz" : request.Canal.Trim(),
            Tipificacion = request.Tipificacion.Trim(),
            EstadoGestion = string.IsNullOrWhiteSpace(request.EstadoGestion) ? "EnCurso" : request.EstadoGestion.Trim(),
            AsesorCodigo = string.IsNullOrWhiteSpace(request.AsesorCodigo) ? "SIN-CODIGO" : request.AsesorCodigo.Trim()
        };

        // Inserta en base de datos vía Dapper y obtiene el Id generado
        var nuevoId = await _repository.RegistrarGestionAsync(requestNormalizado, ct);

        _logger.LogInformation(
            "Gestión bancaria registrada con Id {GestionId} para documento {Documento} en canal {Canal}.",
            nuevoId,
            requestNormalizado.Documento,
            requestNormalizado.Canal
        );

        // Devuelve el DTO completo de la gestión creada para que React actualice el historial al instante
        return new GestionBancariaDto
        {
            Id = nuevoId,
            Documento = requestNormalizado.Documento,
            Canal = requestNormalizado.Canal,
            Tipificacion = requestNormalizado.Tipificacion,
            EstadoGestion = requestNormalizado.EstadoGestion,
            AsesorCodigo = requestNormalizado.AsesorCodigo,
            FechaCreacionUtc = DateTime.UtcNow
        };
    }

    // Ejecuta la consulta SOAP y, si lanza excepción, devuelve estado de contingencia sin romper el SLA
    private async Task<ResultadoIntegracionGenesys> ConsultarIntegracionConContingenciaAsync(
        string documento,
        string canal,
        CancellationToken ct)
    {
        try
        {
            return await _soapClient.ConsultarEstadoInteraccionAsync(documento, canal, ct);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "Fallo al consultar integración SOAP/Genesys para documento {Documento} en canal {Canal}. Activando contingencia.",
                documento,
                canal
            );

            return new ResultadoIntegracionGenesys
            {
                EstadoAutorizadorGenesys = "Contingencia",
                DetalleIntegracion = "No fue posible consultar el servicio SOAP/Genesys. Operación habilitada en contingencia.",
                IntegracionDegradada = true
            };
        }
    }

    // Evalúa reglas operativas para alertar al asesor o supervisor sin detener la atención
    private static string? ConstruirAlertaOperativa(
        string estadoProducto,
        ResultadoIntegracionGenesys integracion)
    {
        var mensajes = new List<string>();

        // Si el producto tiene bloqueo preventivo o suspensión, el asesor debe aplicar protocolo de validación
        if (string.Equals(estadoProducto, "BloqueoPreventivo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(estadoProducto, "Suspendida", StringComparison.OrdinalIgnoreCase))
        {
            mensajes.Add($"Producto en estado '{estadoProducto}': validar protocolo de seguridad antes de gestionar.");
        }

        // Si el servicio externo (Genesys/SOAP) cayó en contingencia, se informa para evitar falsas suposiciones
        if (integracion.IntegracionDegradada)
        {
            mensajes.Add("Integración externa en contingencia: verificar estado en consola alterna si el caso lo requiere.");
        }

        return mensajes.Count > 0 ? string.Join(" | ", mensajes) : null;
    }
}