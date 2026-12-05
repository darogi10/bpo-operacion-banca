// Permite codificar/escapar texto de forma segura para insertarlo dentro de nodos o atributos XML
using System.Security;
// Aporta MediaTypeHeaderValue para indicar el tipo de contenido XML de la petición SOAP
using System.Net.Http.Headers;
// Aporta XDocument para construir y consultar/parsear documentos XML de manera moderna y segura
using System.Xml.Linq;

namespace BpoOperacion.Api.Services;

// Implementación del cliente SOAP usando HttpClient (gestionado por IHttpClientFactory) y XDocument
public class GenesysLegadoSoapClient : IGenesysLegadoSoapClient
{
    // Cliente HTTP inyectado con BaseAddress y Timeout ya configurados en Program.cs
    private readonly HttpClient _httpClient;

    // Logger para registrar eventos o advertencias técnicas sin exponer detalles sensibles al usuario
    private readonly ILogger<GenesysLegadoSoapClient> _logger;

    // Constructor que recibe HttpClient e ILogger por inyección de dependencias
    public GenesysLegadoSoapClient(
        HttpClient httpClient,
        ILogger<GenesysLegadoSoapClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    // Ejecuta la llamada SOAP hacia el endpoint de integración y devuelve un resultado controlado
    public async Task<ResultadoIntegracionGenesys> ConsultarEstadoInteraccionAsync(
        string documento,
        string canal,
        CancellationToken ct = default)
    {
        // Escapa los valores de entrada para evitar romper la estructura XML o inyectar etiquetas XML
        var documentoSeguro = SecurityElement.Escape(documento) ?? string.Empty;
        var canalSeguro = SecurityElement.Escape(canal) ?? "Voz";

        // Construye el sobre SOAP 1.1 estándar con su Envelope, Header/Body y namespaces
        var soapEnvelopeXml = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <soap:Envelope xmlns:xsi="http://www.w3.org/2001/XMLSchema-instance"
                           xmlns:xsd="http://www.w3.org/2001/XMLSchema"
                           xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
              <soap:Body>
                <ConsultarEstadoOperativoBanca xmlns="http://bpo.operacion.local/genesys-banca">
                  <documento>{documentoSeguro}</documento>
                  <canal>{canalSeguro}</canal>
                </ConsultarEstadoOperativoBanca>
              </soap:Body>
            </soap:Envelope>
            """;

        try
        {
            // Prepara el cuerpo HTTP con el XML SOAP y codificación UTF-8
            using var content = new StringContent(soapEnvelopeXml, System.Text.Encoding.UTF8);

            // Configura el Content-Type como text/xml (estándar habitual en servicios SOAP 1.1)
            content.Headers.ContentType = new MediaTypeHeaderValue("text/xml")
            {
                CharSet = "utf-8"
            };

            // Crea la petición POST hacia la ruta relativa del servicio SOAP sobre la BaseAddress
            using var request = new HttpRequestMessage(HttpMethod.Post, "/ws/GenesysAutorizadorBanca.asmx");

            // Añade la cabecera SOAPAction esperada por muchos servicios SOAP legados
            request.Headers.TryAddWithoutValidation(
                "SOAPAction",
                "\"http://bpo.operacion.local/genesys-banca/ConsultarEstadoOperativoBanca\""
            );

            // Asigna el cuerpo XML a la petición HTTP
            request.Content = content;

            // Envía la petición de forma asíncrona esperando las cabeceras y respetando CancellationToken
            using var response = await _httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                ct
            );

            // Si el servidor SOAP devolvió un código HTTP de error (ej. 500, 503, 404), activa contingencia controlada
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Respuesta HTTP no exitosa ({StatusCode}) desde servicio SOAP Genesys para canal {Canal}.",
                    (int)response.StatusCode,
                    canal
                );

                return new ResultadoIntegracionGenesys(
                    EstadoAutorizadorGenesys: "Contingencia",
                    DetalleIntegracion: $"Servicio SOAP respondió con estado HTTP {(int)response.StatusCode}. Se mantiene operación con datos locales.",
                    IntegracionDegradada: true
                );
            }

            // Lee el cuerpo XML de respuesta como string de forma asíncrona
            var xmlRespuesta = await response.Content.ReadAsStringAsync(ct);

            // Parsea el XML de respuesta con XDocument
            var docXml = XDocument.Parse(xmlRespuesta);

            // Busca el nodo <EstadoInteraccion> sin importar el prefijo de namespace XML
            var estadoNode = docXml
                .Descendants()
                .FirstOrDefault(n => n.Name.LocalName == "EstadoInteraccion");

            // Busca el nodo <Detalle> con la descripción devuelta por el sistema externo
            var detalleNode = docXml
                .Descendants()
                .FirstOrDefault(n => n.Name.LocalName == "Detalle");

            // Extrae el texto limpio del estado o asigna "Disponible" si el nodo no vino poblado
            var estado = estadoNode?.Value.Trim();
            if (string.IsNullOrWhiteSpace(estado))
            {
                estado = "Disponible";
            }

            // Extrae el detalle o usa un mensaje por defecto
            var detalle = detalleNode?.Value.Trim();
            if (string.IsNullOrWhiteSpace(detalle))
            {
                detalle = "Estado de interacción consultado correctamente vía SOAP.";
            }

            // Retorna el resultado exitoso (IntegracionDegradada = false)
            return new ResultadoIntegracionGenesys(
                EstadoAutorizadorGenesys: estado,
                DetalleIntegracion: detalle,
                IntegracionDegradada: false
            );
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            // Entra aquí cuando se vence el HttpClient.Timeout (ej. 5 segundos) sin que el usuario cancelara la petición
            _logger.LogWarning("Timeout al consultar el servicio SOAP Genesys para canal {Canal}.", canal);

            return new ResultadoIntegracionGenesys(
                EstadoAutorizadorGenesys: "TimeoutContingencia",
                DetalleIntegracion: "El servicio SOAP tardó más del tiempo límite configurado. Operación habilitada en contingencia.",
                IntegracionDegradada: true
            );
        }
        catch (Exception ex)
        {
            // Captura errores de red, DNS no resuelto o XML mal formado para no tumbar la consulta del asesor
            _logger.LogWarning(ex, "Falla en integración SOAP Genesys para canal {Canal}.", canal);

            return new ResultadoIntegracionGenesys(
                EstadoAutorizadorGenesys: "Contingencia",
                DetalleIntegracion: "No fue posible consultar el servicio SOAP externo. Se muestran datos base y gestiones registradas.",
                IntegracionDegradada: true
            );
        }
    }
}