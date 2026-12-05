// URL base de la API .NET 8 (ajústala según el puerto configurado en launchSettings.json cuando uses modo real)
const API_BASE_URL = "https://bpo-operacion-banca.onrender.com";

// Interruptor principal:
// - true  => usa datos simulados en memoria para probar toda la UI en React sin depender del backend ni de la BD
// - false => hace peticiones HTTP reales contra la API de .NET 8
const USAR_MOCK = false;

// Clave utilizada para guardar el token JWT en localStorage
const TOKEN_STORAGE_KEY = "bpo_banca_jwt";

// Catálogo inicial simulado de titulares bancarios para probar distintos escenarios operativos
const MOCK_TITULARES = {
  // Escenario 1: titular con bloqueo preventivo activo y un historial inicial
  "79456123": {
    documento: "79456123",
    nombreTitular: "Andrés Felipe Mejía",
    tipoProducto: "Tarjeta Crédito Clásica",
    ultimos4Digitos: "4829",
    estadoProducto: "BloqueoPreventivo",
    slaObjetivoSegundos: 150,
    estadoAutorizadorGenesys: "InteraccionActiva",
    detalleIntegracion: "Interacción en curso en Genesys Cloud / autorizador respondiendo con normalidad.",
    integracionDegradada: false,
    alertaOperativa:
      "Producto en estado 'BloqueoPreventivo': validar protocolo de seguridad antes de gestionar.",
    consultadoEnUtc: new Date().toISOString(),
    historialGestiones: [
      {
        id: 101,
        documento: "79456123",
        canal: "Voz",
        tipificacion: "Verificación alerta transaccional en comercio",
        estadoGestion: "EnCurso",
        asesorCodigo: "BAN-108",
        fechaCreacionUtc: "2026-12-05T14:10:00Z",
      },
    ],
  },
  // Escenario 2: titular activo pero con servicio SOAP/Genesys en contingencia degradada
  "10223344": {
    documento: "10223344",
    nombreTitular: "Valentina Restrepo Gómez",
    tipoProducto: "Débito Cuenta Corriente",
    ultimos4Digitos: "9104",
    estadoProducto: "Activa",
    slaObjetivoSegundos: 120,
    estadoAutorizadorGenesys: "Contingencia",
    detalleIntegracion:
      "El servicio SOAP tardó más del tiempo límite configurado. Operación habilitada en contingencia.",
    integracionDegradada: true,
    alertaOperativa:
      "Integración externa en contingencia: verificar estado en consola alterna si el caso lo requiere.",
    consultadoEnUtc: new Date().toISOString(),
    historialGestiones: [
      {
        id: 204,
        documento: "10223344",
        canal: "Chat",
        tipificacion: "Consulta de movimiento en establecimiento",
        estadoGestion: "Cerrada",
        asesorCodigo: "BAN-112",
        fechaCreacionUtc: "2026-12-05T13:45:00Z",
      },
    ],
  },
};

// Contador incremental para asignar IDs simulados al registrar nuevas gestiones en modo mock
let siguienteIdMock = 300;

// Pequeña pausa simulada para apreciar los estados de carga ("Consultando..." / "Guardando...") en React
function esperarSimulado(ms = 350, signal) {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException("Petición cancelada", "AbortError"));
      return;
    }

    const timer = setTimeout(() => {
      cleanup();
      resolve();
    }, ms);

    const onAbort = () => {
      clearTimeout(timer);
      reject(new DOMException("Petición cancelada", "AbortError"));
    };

    const cleanup = () => {
      signal?.removeEventListener("abort", onAbort);
    };

    signal?.addEventListener("abort", onAbort, { once: true });
  });
}

// Lee el token JWT almacenado en el navegador
export function obtenerTokenJwt() {
  return localStorage.getItem(TOKEN_STORAGE_KEY) || "";
}

// Guarda el token JWT para pruebas o inicio/renovación de sesión
export function guardarTokenJwt(token) {
  localStorage.setItem(TOKEN_STORAGE_KEY, token);
}

// Elimina el token JWT cuando se cierra sesión o expira el token
export function limpiarSesionJwt() {
  localStorage.removeItem(TOKEN_STORAGE_KEY);
}

// Helper centralizado para peticiones HTTP reales hacia la API .NET 8
async function peticionApi(ruta, opciones = {}) {
  const token = obtenerTokenJwt();

  // Incluye Content-Type JSON y la cabecera Authorization: Bearer <JWT> si existe token
  const headers = {
    "Content-Type": "application/json",
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
    ...(opciones.headers || {}),
  };

  const respuesta = await fetch(`${API_BASE_URL}${ruta}`, {
    ...opciones,
    headers,
  });

  // 401 indica token vencido o ausente/inválido en backend
  if (respuesta.status === 401) {
    limpiarSesionJwt();
    const errorSesion = new Error(
      "Tu sesión venció durante la jornada. Inicia sesión nuevamente para continuar."
    );
    errorSesion.code = "SESSION_EXPIRED";
    throw errorSesion;
  }

  // Maneja otros códigos de error HTTP (400, 404, 500, etc.) extrayendo el mensaje del backend si viene
  if (!respuesta.ok) {
    let detalleError = `Error HTTP ${respuesta.status}`;
    try {
      const cuerpoError = await respuesta.json();
      if (cuerpoError?.mensaje) {
        detalleError = cuerpoError.mensaje;
      }
    } catch {
      // Mantiene el mensaje genérico si el cuerpo no es JSON
    }
    throw new Error(detalleError);
  }

  if (respuesta.status === 204) {
    return null;
  }

  return await respuesta.json();
}

// Consulta el resumen operativo consolidado del titular (datos base + SOAP/Genesys + historial)
export async function consultarResumenTitular(documento, canal = "Voz", signal) {
  const docLimpio = documento.trim();

  if (USAR_MOCK) {
    await esperarSimulado(350, signal);

    // Si el usuario borró el token JWT en el navegador (por ejemplo tras simular expiración), simula 401
    if (!obtenerTokenJwt()) {
      const errorSesion = new Error(
        "Tu sesión venció durante la jornada. Inicia sesión nuevamente para continuar."
      );
      errorSesion.code = "SESSION_EXPIRED";
      throw errorSesion;
    }

    const encontrado = MOCK_TITULARES[docLimpio];
    if (!encontrado) {
      throw new Error(
        `No se encontró información operativa para el documento '${docLimpio}'. Prueba con 79456123 o 10223344.`
      );
    }

    // Devuelve una copia actualizada con el canal elegido y la hora UTC actual
    return {
      ...encontrado,
      consultadoEnUtc: new Date().toISOString(),
      historialGestiones: [...encontrado.historialGestiones],
    };
  }

  const docEncoded = encodeURIComponent(docLimpio);
  const canalEncoded = encodeURIComponent(canal);
  return peticionApi(
    `/api/banca/operacion/titulares/${docEncoded}/resumen?canal=${canalEncoded}`,
    { method: "GET", signal }
  );
}

// Registra una nueva gestión bancaria y devuelve el registro creado
export async function registrarGestionBancaria(payload, signal) {
  if (USAR_MOCK) {
    await esperarSimulado(300, signal);

    if (!obtenerTokenJwt()) {
      limpiarSesionJwt();
      const errorSesion = new Error(
        "Tu sesión venció durante la jornada. Inicia sesión nuevamente para continuar."
      );
      errorSesion.code = "SESSION_EXPIRED";
      throw errorSesion;
    }

    const nuevaGestion = {
      id: siguienteIdMock++,
      documento: payload.documento,
      canal: payload.canal || "Voz",
      tipificacion: payload.tipificacion,
      estadoGestion: payload.estadoGestion || "EnCurso",
      asesorCodigo: payload.asesorCodigo || "BAN-108",
      fechaCreacionUtc: new Date().toISOString(),
    };

    // Guarda la gestión en el historial simulado del titular para persistir durante la sesión del navegador
    if (MOCK_TITULARES[payload.documento]) {
      MOCK_TITULARES[payload.documento].historialGestiones = [
        nuevaGestion,
        ...MOCK_TITULARES[payload.documento].historialGestiones,
      ];
    }

    return nuevaGestion;
  }

  return peticionApi("/api/banca/operacion/gestiones", {
    method: "POST",
    body: JSON.stringify(payload),
    signal,
  });
}