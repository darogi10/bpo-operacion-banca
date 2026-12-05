// Espacio de nombres de modelos de BpoOperacion.Api
namespace BpoOperacion.Api.Models;

// DTO consolidado que entrega toda la información necesaria al asesor en una sola consulta
public class ConsultaTitularBancaDto
{
    // Documento de identidad del titular consultado en el panel
    public string Documento { get; set; } = string.Empty;

    // Nombre completo del titular para validar identidad durante la atención
    public string NombreTitular { get; set; } = string.Empty;

    // Tipo de producto bancario o línea (ej. "Tarjeta Crédito Clásica", "Débito", "Comercio POS")
    public string TipoProducto { get; set; } = string.Empty;

    // Últimos 4 dígitos del instrumento para referencia segura (nunca PAN completo ni CVV/PIN)
    public string Ultimos4Digitos { get; set; } = string.Empty;

    // Estado operativo del producto (ej. "Activa", "BloqueoPreventivo", "Suspendida")
    public string EstadoProducto { get; set; } = string.Empty;

    // Tiempo objetivo de atención (SLA) en segundos para este tipo de interacción
    public int SlaObjetivoSegundos { get; set; }

    // Estado reportado por la integración externa (telefonía Genesys / autorizador legado SOAP)
    public string EstadoAutorizadorGenesys { get; set; } = string.Empty;

    // Mensaje descriptivo de la respuesta del servicio externo o del mecanismo de contingencia
    public string DetalleIntegracion { get; set; } = string.Empty;

    // Indica si el servicio externo tuvo demora, error o contingencia y no debe bloquear toda la pantalla
    public bool IntegracionDegradada { get; set; }

    // Alerta visible para el asesor/supervisor (ej. bloqueo preventivo activo, riesgo de SLA o falla externa)
    public string? AlertaOperativa { get; set; }

    // Marca de tiempo en UTC de cuándo se realizó la consulta consolidada
    public DateTime ConsultadoEnUtc { get; set; }

    // Historial reciente de gestiones del titular en formato de solo lectura
    public IReadOnlyList<GestionBancariaDto> HistorialGestiones { get; set; } = [];
}