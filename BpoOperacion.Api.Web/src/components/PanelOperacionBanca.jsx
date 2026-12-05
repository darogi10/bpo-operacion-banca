import { useEffect, useState } from "react";
import {
  consultarResumenTitular,
  guardarTokenJwt,
  obtenerTokenJwt,
  registrarGestionBancaria,
} from "../services/bancaApi";

export default function PanelOperacionBanca() {
  // Estados de búsqueda y contexto de atención
  const [documento, setDocumento] = useState("79456123");
  const [canal, setCanal] = useState("Voz");
  const [asesorCodigo, setAsesorCodigo] = useState("BAN-108");

  // Estados de datos consolidados, carga y errores
  const [resumen, setResumen] = useState(null);
  const [cargando, setCargando] = useState(false);
  const [errorMsg, setErrorMsg] = useState("");
  const [sesionVencida, setSesionVencida] = useState(false);

  // Cronómetro simple para visualizar el tiempo transcurrido de la gestión frente al SLA objetivo
  const [segundosAtencion, setSegundosAtencion] = useState(0);

  // Estados del formulario de registro/tipificación de gestión
  const [tipificacion, setTipificacion] = useState("");
  const [estadoGestion, setEstadoGestion] = useState("EnCurso");
  const [guardandoGestion, setGuardandoGestion] = useState(false);
  const [mensajeExito, setMensajeExito] = useState("");

  // Incrementa cada segundo mientras haya un titular cargado en pantalla para apoyar el control visual de SLA
  useEffect(() => {
    if (!resumen) return;

    const intervalo = setInterval(() => {
      setSegundosAtencion((prev) => prev + 1);
    }, 1000);

    return () => clearInterval(intervalo);
  }, [resumen]);

  // Busca y consolida la información del titular sin dejar al asesor sin feedback
  async function manejarConsulta(e) {
    if (e) e.preventDefault();

    setErrorMsg("");
    setMensajeExito("");
    setSesionVencida(false);

    if (!documento.trim()) {
      setErrorMsg("Ingresa un documento para consultar al titular.");
      return;
    }

    setCargando(true);
    try {
      const data = await consultarResumenTitular(documento, canal);
      setResumen(data);
      setSegundosAtencion(0); // Reinicia el contador de atención al cargar un nuevo caso
    } catch (err) {
      // Si el backend devolvió 401, activa el aviso de sesión vencida para reautenticar sin perder contexto visual
      if (err?.code === "SESSION_EXPIRED") {
        setSesionVencida(true);
      }
      setErrorMsg(err?.message || "No fue posible consultar la información del titular.");
    } finally {
      setCargando(false);
    }
  }

  // Registra una nueva gestión y la agrega arriba del historial sin recargar toda la página
  async function manejarRegistroGestion(e) {
    e.preventDefault();
    setErrorMsg("");
    setMensajeExito("");

    if (!resumen) {
      setErrorMsg("Primero consulta un titular válido antes de registrar una gestión.");
      return;
    }

    if (!tipificacion.trim()) {
      setErrorMsg("Escribe la tipificación o resumen de la gestión.");
      return;
    }

    setGuardandoGestion(true);
    try {
      const creada = await registrarGestionBancaria({
        documento: resumen.documento,
        canal,
        tipificacion: tipificacion.trim(),
        estadoGestion,
        asesorCodigo: asesorCodigo.trim() || "BAN-108",
      });

      // Actualiza el historial en memoria al instante para respuesta ágil en operación
      setResumen((prev) => ({
        ...prev,
        historialGestiones: [creada, ...(prev?.historialGestiones || [])],
      }));

      setTipificacion("");
      setMensajeExito(`Gestión #${creada.id} registrada correctamente.`);
    } catch (err) {
      if (err?.code === "SESSION_EXPIRED") {
        setSesionVencida(true);
      }
      setErrorMsg(err?.message || "No se pudo guardar la gestión.");
    } finally {
      setGuardandoGestion(false);
    }
  }

  // Permite simular la asignación/renovación de un JWT de prueba para probar el flujo de sesión
  function manejarSimularToken() {
    guardarTokenJwt("demo.jwt.token.operacion.banca");
    setSesionVencida(false);
    setErrorMsg("");
    setMensajeExito("Token de sesión actualizado para pruebas.");
  }

  const slaSuperado = resumen ? segundosAtencion > resumen.slaObjetivoSegundos : false;
  const tieneToken = Boolean(obtenerTokenJwt());

  return (
    <div style={{ maxWidth: 980, margin: "24px auto", fontFamily: "system-ui, sans-serif", padding: "0 16px" }}>
      <header style={{ display: "flex", justifyContent: "space-between", alignItems: "center", gap: 12, flexWrap: "wrap" }}>
        <div>
          <h1 style={{ margin: 0 }}>Panel Operativo Banca — Contact Center</h1>
          <p style={{ margin: "4px 0 0", color: "#555" }}>
            Consulta consolidada, estado de integración (Genesys/SOAP), control de SLA y registro de gestiones
          </p>
        </div>

        <div style={{ display: "flex", alignItems: "center", gap: 8 }}>
          <span style={{ fontSize: 13 }}>
            JWT: <strong>{tieneToken ? "Activo" : "Sin token"}</strong>
          </span>
          <button type="button" onClick={manejarSimularToken}>
            {sesionVencida ? "Renovar sesión (JWT)" : "Configurar JWT prueba"}
          </button>
        </div>
      </header>

      {/* Aviso claro si la sesión expiró en mitad de la jornada */}
      {sesionVencida && (
        <div role="alert" style={{ marginTop: 16, padding: 12, background: "#fff3cd", border: "1px solid #ffc107", borderRadius: 6 }}>
          <strong>Sesión expirada:</strong> {errorMsg} Haz clic en <em>&quot;Renovar sesión (JWT)&quot;</em> para reanudar.
        </div>
      )}

      {/* Mensajes de error o confirmación */}
      {errorMsg && !sesionVencida && (
        <div role="alert" style={{ marginTop: 16, padding: 12, background: "#f8d7da", border: "1px solid #f5c2c7", borderRadius: 6 }}>
          {errorMsg}
        </div>
      )}

      {mensajeExito && (
        <div role="status" style={{ marginTop: 16, padding: 12, background: "#d1e7dd", border: "1px solid #badbcc", borderRadius: 6 }}>
          {mensajeExito}
        </div>
      )}

      {/* Barra de búsqueda rápida del titular */}
      <form onSubmit={manejarConsulta} style={{ display: "flex", gap: 8, marginTop: 16, flexWrap: "wrap" }}>
        <input
          type="text"
          value={documento}
          onChange={(e) => setDocumento(e.target.value)}
          placeholder="Documento del titular (ej. 79456123)"
          aria-label="Documento del titular"
          style={{ padding: 8, minWidth: 200 }}
        />

        <select value={canal} onChange={(e) => setCanal(e.target.value)} aria-label="Canal de atención" style={{ padding: 8 }}>
          <option value="Voz">Voz</option>
          <option value="Chat">Chat</option>
          <option value="Backoffice">Backoffice</option>
        </select>

        <input
          type="text"
          value={asesorCodigo}
          onChange={(e) => setAsesorCodigo(e.target.value)}
          placeholder="Código asesor"
          aria-label="Código asesor"
          style={{ padding: 8, width: 130 }}
        />

        <button type="submit" disabled={cargando} style={{ padding: "8px 16px" }}>
          {cargando ? "Consultando..." : "Consultar titular"}
        </button>
      </form>

      {/* Ficha consolidada del titular */}
      {resumen && (
        <section style={{ marginTop: 20, border: "1px solid #ddd", borderRadius: 8, padding: 16 }}>
          <div style={{ display: "flex", justifyContent: "space-between", flexWrap: "wrap", gap: 12 }}>
            <div>
              <h2 style={{ margin: 0 }}>{resumen.nombreTitular}</h2>
              <p style={{ margin: "4px 0 0", color: "#444" }}>
                Documento: <strong>{resumen.documento}</strong> | Producto: <strong>{resumen.tipoProducto}</strong> (•••• {resumen.ultimos4Digitos})
              </p>
            </div>

            <div style={{ textAlign: "right" }}>
              <div>
                Estado producto: <strong>{resumen.estadoProducto}</strong>
              </div>
              <div style={{ color: slaSuperado ? "#b02a37" : "#198754", fontWeight: 600 }}>
                Tiempo caso: {segundosAtencion}s / SLA: {resumen.slaObjetivoSegundos}s
              </div>
            </div>
          </div>

          {/* Alerta operativa si hay bloqueo preventivo o integración degradada */}
          {resumen.alertaOperativa && (
            <div style={{ marginTop: 12, padding: 10, background: "#fff3cd", borderRadius: 6 }}>
              <strong>Alerta operativa:</strong> {resumen.alertaOperativa}
            </div>
          )}

          {/* Estado de integración externa (Genesys / SOAP) */}
          <div style={{ marginTop: 12, padding: 10, background: "#f8f9fa", borderRadius: 6, fontSize: 14 }}>
            <strong>Integración Genesys/SOAP:</strong> {resumen.estadoAutorizadorGenesys}{" "}
            {resumen.integracionDegradada && <span>(Modo contingencia)</span>} — {resumen.detalleIntegracion}
          </div>

          {/* Formulario rápido para tipificar y guardar gestión */}
          <form onSubmit={manejarRegistroGestion} style={{ marginTop: 16, display: "flex", gap: 8, flexWrap: "wrap" }}>
            <input
              type="text"
              value={tipificacion}
              onChange={(e) => setTipificacion(e.target.value)}
              placeholder="Tipificación (ej. Validación bloqueo preventivo / Reclamo movimiento)"
              aria-label="Tipificación de gestión"
              style={{ padding: 8, flex: 1, minWidth: 260 }}
            />

            <select
              value={estadoGestion}
              onChange={(e) => setEstadoGestion(e.target.value)}
              aria-label="Estado de la gestión"
              style={{ padding: 8 }}
            >
              <option value="EnCurso">EnCurso</option>
              <option value="Escalada">Escalada</option>
              <option value="Cerrada">Cerrada</option>
            </select>

            <button type="submit" disabled={guardandoGestion} style={{ padding: "8px 14px" }}>
              {guardandoGestion ? "Guardando..." : "Registrar gestión"}
            </button>
          </form>

          {/* Historial reciente de gestiones */}
          <h3 style={{ marginTop: 20, marginBottom: 8 }}>Historial reciente de gestiones</h3>
          {resumen.historialGestiones?.length ? (
            <table style={{ width: "100%", borderCollapse: "collapse", fontSize: 14 }}>
              <thead>
                <tr style={{ borderBottom: "1px solid #ccc", textAlign: "left" }}>
                  <th style={{ padding: 8 }}>ID</th>
                  <th style={{ padding: 8 }}>Canal</th>
                  <th style={{ padding: 8 }}>Tipificación</th>
                  <th style={{ padding: 8 }}>Estado</th>
                  <th style={{ padding: 8 }}>Asesor</th>
                  <th style={{ padding: 8 }}>Fecha (UTC)</th>
                </tr>
              </thead>
              <tbody>
                {resumen.historialGestiones.map((g) => (
                  <tr key={g.id} style={{ borderBottom: "1px solid #eee" }}>
                    <td style={{ padding: 8 }}>{g.id}</td>
                    <td style={{ padding: 8 }}>{g.canal}</td>
                    <td style={{ padding: 8 }}>{g.tipificacion}</td>
                    <td style={{ padding: 8 }}>{g.estadoGestion}</td>
                    <td style={{ padding: 8 }}>{g.asesorCodigo}</td>
                    <td style={{ padding: 8 }}>{new Date(g.fechaCreacionUtc).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          ) : (
            <p style={{ color: "#666" }}>No hay gestiones registradas para este titular.</p>
          )}
        </section>
      )}
    </div>
  );
}