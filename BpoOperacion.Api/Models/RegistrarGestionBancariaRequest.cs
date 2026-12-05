// Espacio de nombres de modelos de la API
namespace BpoOperacion.Api.Models;

// DTO de entrada (request) enviado desde React para registrar una nueva gestión bancaria
public class RegistrarGestionBancariaRequest
{
    // Documento del titular sobre el que se realiza la gestión
    public string Documento { get; set; } = string.Empty;

    // Canal de atención; por defecto "Voz" si no viene especificado
    public string Canal { get; set; } = "Voz";

    // Tipificación o detalle del trámite realizado por el asesor
    public string Tipificacion { get; set; } = string.Empty;

    // Estado inicial de la gestión; por defecto "EnCurso"
    public string EstadoGestion { get; set; } = "EnCurso";

    // Identificador del asesor que registra la gestión
    public string AsesorCodigo { get; set; } = string.Empty;
}