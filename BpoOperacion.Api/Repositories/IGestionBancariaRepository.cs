// Importa los DTOs de la campaña de banca / medios de pago
using BpoOperacion.Api.Models;

namespace BpoOperacion.Api.Repositories;

// Contrato del repositorio bancario para desacoplar la lógica de negocio del motor de BD
public interface IGestionBancariaRepository
{
    // Consulta los datos maestros del titular y su producto bancario por documento
    Task<ConsultaTitularBancaDto?> ObtenerTitularPorDocumentoAsync(
        string documento,
        CancellationToken ct = default);

    // Obtiene las gestiones bancarias recientes de un titular ordenadas de la más nueva a la más antigua
    Task<IReadOnlyList<GestionBancariaDto>> ObtenerHistorialGestionesAsync(
        string documento,
        int limite = 20,
        CancellationToken ct = default);

    // Inserta una nueva gestión en la tabla GestionesBanca y retorna el Id autogenerado
    Task<int> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default);
}