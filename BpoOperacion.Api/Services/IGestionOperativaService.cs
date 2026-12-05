// Importa los DTOs de la campaña bancaria
using BpoOperacion.Api.Models;

namespace BpoOperacion.Api.Services;

// Contrato del servicio de aplicación que orquesta la consulta y el registro de gestiones
public interface IGestionOperativaService
{
    // Consolida datos del titular, historial reciente y estado SOAP/Genesys para un documento y canal
    Task<ConsultaTitularBancaDto?> ConsultarTitularOperacionAsync(
        string documento,
        string canal = "Voz",
        CancellationToken ct = default);

    // Valida y registra una nueva gestión bancaria, devolviendo el Id generado y el registro creado
    Task<GestionBancariaDto> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default);
}