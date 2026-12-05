-- Crea la base de datos operativa para la campaña de banca / medios de pago
CREATE DATABASE BpoOperacionBancaDb;
GO

-- Cambia el contexto de ejecución a la base de datos recién creada
USE BpoOperacionBancaDb;
GO

-- Tabla maestra de consulta operativa de clientes/productos bancarios
CREATE TABLE CuentasTarjetasOperacion (
    -- Identificador interno autoincremental
    Id INT IDENTITY(1,1) PRIMARY KEY,
    -- Documento del titular o identificador de consulta (único para búsqueda rápida)
    Documento NVARCHAR(30) NOT NULL UNIQUE,
    -- Nombre completo del titular
    NombreTitular NVARCHAR(150) NOT NULL,
    -- Tipo de producto o línea (ej. "Tarjeta Crédito", "Débito Cuenta Corriente", "Comercio POS")
    TipoProducto NVARCHAR(60) NOT NULL,
    -- Últimos 4 dígitos de referencia (nunca guardar PAN completo ni CVV/PIN)
    Ultimos4Digitos NVARCHAR(4) NOT NULL,
    -- Estado operativo del producto (ej. "Activa", "BloqueoPreventivo", "Suspendida")
    EstadoProducto NVARCHAR(40) NOT NULL,
    -- Tiempo objetivo de atención (SLA) en segundos para la campaña
    SlaObjetivoSegundos INT NOT NULL DEFAULT 150
);

-- Tabla de auditoría y seguimiento de gestiones realizadas por asesores
CREATE TABLE GestionesBanca (
    -- Identificador único de cada gestión registrada
    Id INT IDENTITY(1,1) PRIMARY KEY,
    -- Documento del titular asociado a la gestión
    Documento NVARCHAR(30) NOT NULL,
    -- Canal de atención: Voz, Chat o Backoffice
    Canal NVARCHAR(30) NOT NULL,
    -- Tipificación bancaria (ej. "Consulta movimiento", "Bloqueo preventivo", "Reclamo cobro")
    Tipificacion NVARCHAR(120) NOT NULL,
    -- Estado de la gestión: EnCurso, Escalada o Cerrada
    EstadoGestion NVARCHAR(40) NOT NULL,
    -- Código del asesor o supervisor que registró la gestión
    AsesorCodigo NVARCHAR(50) NOT NULL,
    -- Fecha y hora de registro en UTC
    FechaCreacionUtc DATETIME2 NOT NULL DEFAULT SYSUTCDATETIME()
);

-- Índice compuesto para acelerar la consulta del historial reciente por documento
CREATE INDEX IX_GestionesBanca_Documento_Fecha
    ON GestionesBanca (Documento, FechaCreacionUtc DESC);

-- Datos de prueba iniciales para simular una consulta de operación bancaria
INSERT INTO CuentasTarjetasOperacion (
    Documento,
    NombreTitular,
    TipoProducto,
    Ultimos4Digitos,
    EstadoProducto,
    SlaObjetivoSegundos
)
VALUES (
    '79456123',
    'Andrés Felipe Mejía',
    'Tarjeta Crédito Clásica',
    '4829',
    'BloqueoPreventivo',
    150
);

-- Gestión inicial de ejemplo para el historial del titular
INSERT INTO GestionesBanca (
    Documento,
    Canal,
    Tipificacion,
    EstadoGestion,
    AsesorCodigo
)
VALUES (
    '79456123',
    'Voz',
    'Verificación alerta transaccional en comercio',
    'EnCurso',
    'BAN-108'
);
GO