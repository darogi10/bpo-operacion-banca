using System.Data;
using Dapper;
using BpoOperacion.Api.Models;
using Microsoft.Data.SqlClient;

namespace BpoOperacion.Api.Repositories;

public class GestionBancariaRepository : IGestionBancariaRepository
{
    private readonly string? _connectionString;
    private static readonly object _syncLock = new();
    private static int _siguienteIdMemoria = 300;

    private static readonly Dictionary<string, ConsultaTitularBancaDto> _titularesMemoria = new()
    {
        ["79456123"] = new ConsultaTitularBancaDto
        {
            Documento = "79456123",
            NombreTitular = "Andrés Felipe Mejía",
            TipoProducto = "Tarjeta Crédito Clásica",
            Ultimos4Digitos = "4829",
            EstadoProducto = "BloqueoPreventivo",
            SlaObjetivoSegundos = 150
        },
        ["10223344"] = new ConsultaTitularBancaDto
        {
            Documento = "10223344",
            NombreTitular = "Valentina Restrepo Gómez",
            TipoProducto = "Débito Cuenta Corriente",
            Ultimos4Digitos = "9104",
            EstadoProducto = "Activa",
            SlaObjetivoSegundos = 120
        }
    };

    private static readonly Dictionary<string, List<GestionBancariaDto>> _gestionesMemoria = new()
    {
        ["79456123"] =
        [
            new GestionBancariaDto
            {
                Id = 101,
                Documento = "79456123",
                Canal = "Voz",
                Tipificacion = "Verificación alerta transaccional en comercio",
                EstadoGestion = "EnCurso",
                AsesorCodigo = "BAN-108",
                FechaCreacionUtc = DateTime.Parse("2026-12-05T14:10:00Z").ToUniversalTime()
            }
        ],
        ["10223344"] =
        [
            new GestionBancariaDto
            {
                Id = 204,
                Documento = "10223344",
                Canal = "Chat",
                Tipificacion = "Consulta de movimiento en establecimiento",
                EstadoGestion = "Cerrada",
                AsesorCodigo = "BAN-112",
                FechaCreacionUtc = DateTime.Parse("2026-12-05T13:45:00Z").ToUniversalTime()
            }
        ]
    };

    public GestionBancariaRepository(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("SqlServerConnection");
    }

    private bool TieneCadenaSqlConfigurada()
    {
        return !string.IsNullOrWhiteSpace(_connectionString)
            && !_connectionString.Contains("Server=localhost", StringComparison.OrdinalIgnoreCase);
    }

    private static ConsultaTitularBancaDto ClonarTitular(ConsultaTitularBancaDto origen)
    {
        return new ConsultaTitularBancaDto
        {
            Documento = origen.Documento,
            NombreTitular = origen.NombreTitular,
            TipoProducto = origen.TipoProducto,
            Ultimos4Digitos = origen.Ultimos4Digitos,
            EstadoProducto = origen.EstadoProducto,
            SlaObjetivoSegundos = origen.SlaObjetivoSegundos
        };
    }

    public async Task<ConsultaTitularBancaDto?> ObtenerTitularPorDocumentoAsync(
        string documento,
        CancellationToken ct = default)
    {
        if (TieneCadenaSqlConfigurada())
        {
            try
            {
                const string sql = """
                    SELECT TOP (1)
                        Documento,
                        NombreTitular,
                        TipoProducto,
                        Ultimos4Digitos,
                        EstadoProducto,
                        SlaObjetivoSegundos
                    FROM CuentasTarjetasOperacion
                    WHERE Documento = @Documento;
                    """;

                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync(ct);

                var command = new CommandDefinition(
                    commandText: sql,
                    parameters: new { Documento = documento },
                    commandType: CommandType.Text,
                    cancellationToken: ct
                );

                return await connection.QueryFirstOrDefaultAsync<ConsultaTitularBancaDto>(command);
            }
            catch (SqlException)
            {
            }
        }

        lock (_syncLock)
        {
            return _titularesMemoria.TryGetValue(documento.Trim(), out var titular)
                ? ClonarTitular(titular)
                : null;
        }
    }

    public async Task<IReadOnlyList<GestionBancariaDto>> ObtenerHistorialGestionesAsync(
        string documento,
        int limite = 20,
        CancellationToken ct = default)
    {
        if (TieneCadenaSqlConfigurada())
        {
            try
            {
                const string sql = """
                    SELECT TOP (@Limite)
                        Id,
                        Documento,
                        Canal,
                        Tipificacion,
                        EstadoGestion,
                        AsesorCodigo,
                        FechaCreacionUtc
                    FROM GestionesBanca
                    WHERE Documento = @Documento
                    ORDER BY FechaCreacionUtc DESC, Id DESC;
                    """;

                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync(ct);

                var command = new CommandDefinition(
                    commandText: sql,
                    parameters: new { Documento = documento, Limite = limite },
                    commandType: CommandType.Text,
                    cancellationToken: ct
                );

                var registros = await connection.QueryAsync<GestionBancariaDto>(command);
                return registros.ToList();
            }
            catch (SqlException)
            {
            }
        }

        lock (_syncLock)
        {
            if (!_gestionesMemoria.TryGetValue(documento.Trim(), out var lista))
            {
                return Array.Empty<GestionBancariaDto>();
            }

            return lista
                .OrderByDescending(g => g.FechaCreacionUtc)
                .ThenByDescending(g => g.Id)
                .Take(limite)
                .ToList();
        }
    }

    public async Task<int> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default)
    {
        if (TieneCadenaSqlConfigurada())
        {
            try
            {
                const string sql = """
                    INSERT INTO GestionesBanca (
                        Documento,
                        Canal,
                        Tipificacion,
                        EstadoGestion,
                        AsesorCodigo,
                        FechaCreacionUtc
                    )
                    OUTPUT INSERTED.Id
                    VALUES (
                        @Documento,
                        @Canal,
                        @Tipificacion,
                        @EstadoGestion,
                        @AsesorCodigo,
                        SYSUTCDATETIME()
                    );
                    """;

                await using var connection = new SqlConnection(_connectionString);
                await connection.OpenAsync(ct);

                var command = new CommandDefinition(
                    commandText: sql,
                    parameters: new
                    {
                        request.Documento,
                        request.Canal,
                        request.Tipificacion,
                        request.EstadoGestion,
                        request.AsesorCodigo
                    },
                    commandType: CommandType.Text,
                    cancellationToken: ct
                );

                return await connection.ExecuteScalarAsync<int>(command);
            }
            catch (SqlException)
            {
            }
        }

        lock (_syncLock)
        {
            var doc = request.Documento.Trim();
            var nuevoId = ++_siguienteIdMemoria;

            var nuevaGestion = new GestionBancariaDto
            {
                Id = nuevoId,
                Documento = doc,
                Canal = string.IsNullOrWhiteSpace(request.Canal) ? "Voz" : request.Canal,
                Tipificacion = request.Tipificacion,
                EstadoGestion = string.IsNullOrWhiteSpace(request.EstadoGestion) ? "EnCurso" : request.EstadoGestion,
                AsesorCodigo = string.IsNullOrWhiteSpace(request.AsesorCodigo) ? "BAN-108" : request.AsesorCodigo,
                FechaCreacionUtc = DateTime.UtcNow
            };

            if (!_gestionesMemoria.TryGetValue(doc, out var lista))
            {
                lista = [];
                _gestionesMemoria[doc] = lista;
            }

            lista.Add(nuevaGestion);
            return nuevoId;
        }
    }
}