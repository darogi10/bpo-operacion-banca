// Aporta CommandType para especificar comandos SQL de texto o procedimientos almacenados
using System.Data;
// Aporta los métodos de extensión asíncronos de Dapper (QueryFirstOrDefaultAsync, QueryAsync, ExecuteScalarAsync)
using Dapper;
// Importa los DTOs del dominio bancario
using BpoOperacion.Api.Models;
// Driver oficial de Microsoft para conectarse a SQL Server
using Microsoft.Data.SqlClient;

namespace BpoOperacion.Api.Repositories;

// Implementación concreta del repositorio bancario con Dapper y consultas SQL parametrizadas
public class GestionBancariaRepository : IGestionBancariaRepository
{
    // Almacena la cadena de conexión leída desde la configuración
    private readonly string _connectionString;

    // Constructor con inyección de IConfiguration
    public GestionBancariaRepository(IConfiguration configuration)
    {
        // Obtiene la cadena "SqlServerConnection" o usa una por defecto apuntando a BpoOperacionBancaDb
        _connectionString = configuration.GetConnectionString("SqlServerConnection")
            ?? "Server=localhost;Database=BpoOperacionBancaDb;Trusted_Connection=True;TrustServerCertificate=True;";
    }

    // 1. CONSULTA DE UN SOLO REGISTRO: datos operativos del titular y producto bancario
    public async Task<ConsultaTitularBancaDto?> ObtenerTitularPorDocumentoAsync(
        string documento,
        CancellationToken ct = default)
    {
        // Consulta parametrizada (@Documento) sobre la tabla CuentasTarjetasOperacion
        // Nota: solo se leen Ultimos4Digitos, nunca el número completo de tarjeta (PAN)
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

        // Crea la conexión a SQL Server y garantiza su cierre/liberación asíncrona
        await using var connection = new SqlConnection(_connectionString);

        // Abre la conexión respetando el CancellationToken de la petición HTTP
        await connection.OpenAsync(ct);

        // Construye el CommandDefinition de Dapper con parámetros tipados y cancelación
        var command = new CommandDefinition(
            commandText: sql,
            parameters: new { Documento = documento },
            commandType: CommandType.Text,
            cancellationToken: ct
        );

        // Ejecuta la consulta y mapea la fila resultante a ConsultaTitularBancaDto (o null si no existe)
        return await connection.QueryFirstOrDefaultAsync<ConsultaTitularBancaDto>(command);
    }

    // 2. CONSULTA DE MÚLTIPLES REGISTROS: historial reciente de gestiones bancarias del titular
    public async Task<IReadOnlyList<GestionBancariaDto>> ObtenerHistorialGestionesAsync(
        string documento,
        int limite = 20,
        CancellationToken ct = default)
    {
        // Trae las últimas @Limite gestiones del documento aprovechando el índice compuesto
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

        // Abre una conexión asíncrona independiente para esta consulta
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        // Define el comando con @Documento y @Limite como parámetros seguros
        var command = new CommandDefinition(
            commandText: sql,
            parameters: new { Documento = documento, Limite = limite },
            commandType: CommandType.Text,
            cancellationToken: ct
        );

        // Ejecuta la consulta y convierte cada fila en un GestionBancariaDto
        var registros = await connection.QueryAsync<GestionBancariaDto>(command);

        // Materializa en una lista de solo lectura antes de devolver al servicio
        return registros.ToList();
    }

    // 3. INSERCIÓN CON RETORNO DE IDENTIFICADOR: registro de una nueva gestión del asesor
    public async Task<int> RegistrarGestionAsync(
        RegistrarGestionBancariaRequest request,
        CancellationToken ct = default)
    {
        // Inserta el registro usando SYSUTCDATETIME() en el servidor y retorna el Id recién generado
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

        // Abre la conexión hacia SQL Server
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(ct);

        // Pasa las propiedades del DTO request como parámetros SQL tipados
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

        // ExecuteScalarAsync<int> captura el valor entero retornado por OUTPUT INSERTED.Id
        return await connection.ExecuteScalarAsync<int>(command);
    }
}