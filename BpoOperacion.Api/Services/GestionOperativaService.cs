using BpoOperacion.Api.Models;
using BpoOperacion.Api.Repositories;

namespace BpoOperacion.Api.Services;

public class GestionOperativaService : IGestionOperativaService
{
    private readonly IGestionBancariaRepository _repository;
    private readonly IGenesysLegadoSoapClient _soapClient;
    private readonly ILogger<GestionOperativaService> _logger;

    public GestionOperativaService(
        IGestionBancariaRepository repository,
        IGenesysLegadoSoapClient soapClient,
        ILogger<GestionOperativaService> logger)
    {
        _repository = repository;
        _soapClient = soapClient;
        _logger = logger;
    }

    public async Task<ConsultaTitularBancaDto?> ConsultarTitularOperacionAsync(
        string documento,
        string canal = "Voz",
        CancellationToken ct = default)
    {
        var documentoLimpio = documento.Trim();
        var canalLimpio = string.IsNullOrWhiteSpace(canal) ? "Voz" : canal.Trim();

        var titular = await _repository.ObtenerTitularPorDocumentoAsync(documentoLimpio, ct);
        if (titular is null)
        {
            return null;
        }

        var historialTask = _repository.ObtenerHistorialGestionesAsync(documentoLimpio, limite: 20, ct);
        var integracionTask = ConsultarIntegracionConContingenciaAsync(documentoLimpio, canalLimpio, ct);

        await Task.WhenAll(historialTask, integracionTask);

        var historial = await historialTask;
        var integracion = await integracionTask;

        var alerta = ConstruirAlertaOperativa(titular.EstadoProducto, integracion);

        titular.EstadoAutorizadorGenesys = integracion.EstadoAutorizadorGenesys;
        titular.DetalleIntegracion = integracion.DetalleIntegracion;
        titular.IntegracionDegradada = integracion.IntegracionDegradada;
        titular.AlertaOperativa = alerta;
        titular.ConsultadoEnUtc = DateTime.UtcNow;
        titular.HistorialGestiones = historial;

        return titular;
    }

    public async Task<GestionBancariaDto> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default)
    {
        var requestNormalizado = new RegistrarGestionBancariaRequest
        {
            Documento = request.Documento.Trim(),
            Canal = string.IsNullOrWhiteSpace(request.Canal) ? "Voz" : request.Canal.Trim(),
            Tipificacion = request.Tipificacion.Trim(),
            EstadoGestion = string.IsNullOrWhiteSpace(request.EstadoGestion) ? "EnCurso" : request.EstadoGestion.Trim(),
            AsesorCodigo = string.IsNullOrWhiteSpace(request.AsesorCodigo) ? "SIN-CODIGO" : request.AsesorCodigo.Trim()
        };

        var nuevoId = await _repository.RegistrarGestionAsync(requestNormalizado, ct);

        _logger.LogInformation(
            "Gestión bancaria registrada con Id {GestionId} para documento {Documento} en canal {Canal}.",
            nuevoId,
            requestNormalizado.Documento,
            requestNormalizado.Canal
        );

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

            return new ResultadoIntegracionGenesys(
                "Contingencia",
                "No fue posible consultar el servicio SOAP/Genesys. Operación habilitada en contingencia.",
                true
            );
        }
    }

    private static string? ConstruirAlertaOperativa(
        string estadoProducto,
        ResultadoIntegracionGenesys integracion)
    {
        var mensajes = new List<string>();

        if (string.Equals(estadoProducto, "BloqueoPreventivo", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(estadoProducto, "Suspendida", StringComparison.OrdinalIgnoreCase))
        {
            mensajes.Add($"Producto en estado '{estadoProducto}': validar protocolo de seguridad antes de gestionar.");
        }

        if (integracion.IntegracionDegradada)
        {
            mensajes.Add("Integración externa en contingencia: verificar estado en consola alterna si el caso lo requiere.");
        }

        return mensajes.Count > 0 ? string.Join(" | ", mensajes) : null;
    }
}