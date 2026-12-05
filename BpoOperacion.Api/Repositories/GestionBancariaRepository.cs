// Aporta CommandType para especificar comandos SQL de texto o procedimientos almacenados
using System.Data;
// Aporta los métodos de extensión asíncronos de Dapper (QueryFirstOrDefaultAsync, QueryAsync, ExecuteScalarAsync)
using Dapper;
// Importa los DTOs del dominio bancario
using BpoOperacion.Api.Models;
// Driver oficial de Microsoft para conectarse a SQL Server
using Microsoft.Data.SqlClient;

namespace BpoOperacion.Api.Repositories;

// Implementación concreta del repositorio bancario con Dapper y respaldo en memoria cuando no hay SQL Server
public class GestionBancariaRepository : IGestionBancariaRepository
{
    // Almacena la cadena de conexión leída desde la configuración (puede ser null/vacía en entornos sin SQL Server)
    private readonly string? _connectionString;

    // Sincronización para el almacén en memoria cuando se opera sin base de datos SQL Server
    private static readonly object _syncLock = new();

    // Contador incremental de IDs para gestiones registradas en memoria
    private static int _siguienteIdMemoria = 300;

    // Catálogo base en memoria de titulares para pruebas sin SQL Server
    private static readonly Dictionary<string, ConsultaTitularBancaDto> _titularesMemoria = new()
    {
        ["79456123"] = new ConsultaTitularBancaDto(
            Documento: "79456123",
            NombreTitular: "Andrés Felipe Mejía",
            TipoProducto: "Tarjeta Crédito Clásica",
            Ultimos4Digitos: "4829",
            EstadoProducto: "BloqueoPreventivo",
            SlaObjetivoSegundos: 150
        ),
        ["10223344"] = new ConsultaTitularBancaDto(
            Documento: "10223344",
            NombreTitular: "Valentina Restrepo Gómez",
            TipoProducto: "Débito Cuenta Corriente",
            Ultimos4Digitos: "9104",
            EstadoProducto: "Activa",
            SlaObjetivoSegundos: 120
        )
    };

    // Historial inicial en memoria por documento
    private static readonly Dictionary<string, List<GestionBancariaDto>> _gestionesMemoria = new()
    {
        ["79456123"] =
        [
            new GestionBancariaDto(
                Id: 101,
                Documento: "79456123",
                Canal: "Voz",
                Tipificacion: "Verificación alerta transaccional en comercio",
                EstadoGestion: "EnCurso",
                AsesorCodigo: "BAN-108",
                FechaCreacionUtc: DateTime.Parse("2026-12-05T14:10:00Z").ToUniversalTime()
            )
        ],
        ["10223344"] =
        [
            new GestionBancariaDto(
                Id: 204,
                Documento: "10223344",
                Canal: "Chat",
                Tipificacion: "Consulta de movimiento en establecimiento",
                EstadoGestion: "Cerrada",
                AsesorCodigo: "BAN-112",
                FechaCreacionUtc: DateTime.Parse("2026-12-05T13:45:00Z").ToUniversalTime()
            )
        ]
    };

    // Constructor con inyección de IConfiguration
    public GestionBancariaRepository(IConfiguration configuration)
    {
        // Lee "SqlServerConnection" si está configurada; si no existe, queda null para activar el modo en memoria
        _connectionString = configuration.GetConnectionString("SqlServerConnection");
    }

    // Indica si tenemos una cadena de conexión explícita hacia un servidor distinto de localhost sin BD
    private bool TieneCadenaSqlConfigurada()
    {
        return !string.IsNullOrWhiteSpace(_connectionString)
            && !_connectionString.Contains("Server=localhost", StringComparison.OrdinalIgnoreCase);
    }

    // 1. CONSULTA DE UN SOLO REGISTRO: datos operativos del titular y producto bancario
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
                // Si el servidor SQL no es alcanzable en este entorno, cae limpiamente al respaldo en memoria
            }
        }

        lock (_syncLock)
        {
            return _titularesMemoria.TryGetValue(documento.Trim(), out var titular)
                ? titular
                : null;
        }
    }

    // 2. CONSULTA DE MÚLTIPLES REGISTROS: historial reciente de gestiones bancarias del titular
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
                // Respaldo en memoria si no hay conexión SQL activa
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

    // 3. INSERCIÓN CON RETORNO DE IDENTIFICADOR: registro de una nueva gestión del asesor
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
                // Respaldo en memoria si no hay conexión SQL activa
            }
        }

        lock (_syncLock)
        {
            var doc = request.Documento.Trim();
            var nuevoId = ++_siguienteIdMemoria;

            var nuevaGestion = new GestionBancariaDto(
                Id: nuevoId,
                Documento: doc,
                Canal: string.IsNullOrWhiteSpace(request.Canal) ? "Voz" : request.Canal,
                Tipificacion: request.Tipificacion,
                EstadoGestion: string.IsNullOrWhiteSpace(request.EstadoGestion) ? "EnCurso" : request.EstadoGestion,
                AsesorCodigo: string.IsNullOrWhiteSpace(request.AsesorCodigo) ? "BAN-108" : request.AsesorCodigo,
                FechaCreacionUtc: DateTime.UtcNow
            );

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