// Importa los DTOs de la campaña de banca / medios de pago
using BpoOperacion.Api.Models;
// Importa el contrato del servicio de orquestación operativa
using BpoOperacion.Api.Services;
// Aporta atributos y tipos base de ASP.NET Core Web API ([ApiController], [Route], ActionResult, etc.)
using Microsoft.AspNetCore.Mvc;

namespace BpoOperacion.Api.Controllers;

// Marca la clase como controlador Web API y habilita validación automática de modelo / enlace de parámetros
[ApiController]
// Define la ruta base de todos los endpoints de este controlador: /api/banca/operacion
[Route("api/banca/operacion")]
// Si quisieras exigir JWT en toda la API, aquí podrías poner [Authorize] una vez configurado AddAuthentication().AddJwtBearer()
public class OperacionController : ControllerBase
{
    // Servicio de aplicación inyectado por constructor
    private readonly IGestionOperativaService _operacionService;

    // Logger para registrar eventos relevantes de las peticiones HTTP
    private readonly ILogger<OperacionController> _logger;

    // Constructor con inyección de dependencias
    public OperacionController(
        IGestionOperativaService operacionService,
        ILogger<OperacionController> logger)
    {
        _operacionService = operacionService;
        _logger = logger;
    }

    // GET /api/banca/operacion/titulares/{documento}/resumen?canal=Voz
    // Obtiene la ficha consolidada del titular, estado del producto, estado SOAP/Genesys e historial reciente
    [HttpGet("titulares/{documento}/resumen")]
    // Documenta los posibles códigos de respuesta HTTP para Swagger/OpenAPI y consumidores
    [ProducesResponseType(typeof(ConsultaTitularBancaDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ConsultaTitularBancaDto>> ObtenerResumenTitular(
        [FromRoute] string documento,
        [FromQuery] string canal = "Voz",
        CancellationToken ct = default)
    {
        // Valida que el documento no venga vacío ni solo con espacios en blanco
        if (string.IsNullOrWhiteSpace(documento))
        {
            return BadRequest(new
            {
                mensaje = "El documento del titular es obligatorio para realizar la consulta."
            });
        }

        // Llama al servicio pasando el documento, el canal y el CancellationToken de la petición
        var resumen = await _operacionService.ConsultarTitularOperacionAsync(documento, canal, ct);

        // Si el titular no existe en la base de datos operativa, devuelve 404 Not Found
        if (resumen is null)
        {
            _logger.LogInformation("No se encontró titular con documento {Documento} en operación bancaria.", documento.Trim());
            return NotFound(new
            {
                mensaje = $"No se encontró información operativa para el documento '{documento.Trim()}'."
            });
        }

        // Devuelve 200 OK con el DTO consolidado en formato JSON
        return Ok(resumen);
    }

    // POST /api/banca/operacion/gestiones
    // Registra una nueva gestión realizada por el asesor durante o al cierre de la interacción
    [HttpPost("gestiones")]
    [ProducesResponseType(typeof(GestionBancariaDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<GestionBancariaDto>> RegistrarGestion(
        [FromBody] RegistrarGestionBancariaRequest request,
        CancellationToken ct = default)
    {
        // Validación básica de campos obligatorios antes de invocar al servicio y la base de datos
        if (string.IsNullOrWhiteSpace(request.Documento) || string.IsNullOrWhiteSpace(request.Tipificacion))
        {
            return BadRequest(new
            {
                mensaje = "Los campos 'documento' y 'tipificacion' son obligatorios para registrar la gestión."
            });
        }

        // Delega el registro al servicio operativo
        var gestionCreada = await _operacionService.RegistrarGestionAsync(request, ct);

        // Retorna 201 Created junto con el objeto creado y la ruta de referencia del resumen del titular
        return CreatedAtAction(
            actionName: nameof(ObtenerResumenTitular),
            routeValues: new { documento = gestionCreada.Documento, canal = gestionCreada.Canal },
            value: gestionCreada
        );
    }
}