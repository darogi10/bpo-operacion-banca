// Agrupa los modelos/DTOs usados en la campaña operativa de banca / medios de pago
namespace BpoOperacion.Api.Models;

// DTO que representa una gestión histórica (llamada, chat o backoffice) de un titular
public class GestionBancariaDto
{
    // Identificador único autoincremental del registro en la tabla GestionesBanca
    public int Id { get; set; }

    // Documento de identidad del titular asociado a la gestión
    public string Documento { get; set; } = string.Empty;

    // Canal de contacto en el que se atendió el caso (ej. "Voz", "Chat", "Backoffice")
    public string Canal { get; set; } = string.Empty;

    // Tipificación bancaria del motivo o trámite (ej. "Bloqueo preventivo", "Reclamo cobro", "Consulta saldo/movimiento")
    public string Tipificacion { get; set; } = string.Empty;

    // Estado del caso (ej. "EnCurso", "Escalada", "Cerrada")
    public string EstadoGestion { get; set; } = string.Empty;

    // Código del asesor o supervisor que atendió y registró la gestión
    public string AsesorCodigo { get; set; } = string.Empty;

    // Fecha y hora en UTC en que quedó registrada la gestión para mantener auditoría consistente
    public DateTime FechaCreacionUtc { get; set; }
}