// Importa las interfaces y clases de la capa de Repositorios (acceso a datos con Dapper)
using BpoOperacion.Api.Repositories;
// Importa las interfaces y clases de la capa de Servicios (lógica operativa e integración SOAP)
using BpoOperacion.Api.Services;

// Crea el builder de la aplicación web en .NET 8 (carga configuración, logging y contenedor de DI)
var builder = WebApplication.CreateBuilder(args);

// Nombre de la política CORS como constante para evitar errores de tipeo entre registro y uso
const string ReactPanelCorsPolicy = "ReactPanelCorsPolicy";

// Registra los controladores MVC/Web API para que el framework descubra las rutas [ApiController]
builder.Services.AddControllers();

// Habilita el descubrimiento de endpoints para herramientas como Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();

// Registra el generador de documentación interactiva Swagger UI
builder.Services.AddSwaggerGen();

// Configura CORS para que el frontend en React pueda consumir la API desde otro origen/puerto
builder.Services.AddCors(options =>
{
    // Define la política con nombre "ReactPanelCorsPolicy"
    options.AddPolicy(ReactPanelCorsPolicy, policy =>
    {
        // Permite peticiones únicamente desde el origen del servidor de desarrollo de React (Vite)
        policy.WithOrigins("http://localhost:5173")
              // Permite cualquier cabecera HTTP (necesario para enviar "Authorization: Bearer <token>" o "Content-Type")
              .AllowAnyHeader()
              // Permite cualquier método HTTP (GET, POST, PUT, DELETE, OPTIONS, etc.)
              .AllowAnyMethod();
    });
});

// Registra el repositorio con ciclo de vida Scoped: una instancia por cada petición HTTP entrante
builder.Services.AddScoped<IGestionBancariaRepository, GestionBancariaRepository>(); 

// Registra el servicio operativo con ciclo de vida Scoped: comparte el mismo ciclo de vida de la petición
builder.Services.AddScoped<IGestionOperativaService, GestionOperativaService>();

// Registra un HttpClient tipado mediante IHttpClientFactory para evitar agotamiento de puertos/sockets
builder.Services.AddHttpClient<IGenesysLegadoSoapClient, GenesysLegadoSoapClient>(client =>
{
    // Lee la URL base del servicio SOAP/legado desde configuración; usa un valor por defecto si falta
    var baseUrl = builder.Configuration["Integraciones:GenesysLegadoBaseUrl"]
                  ?? "https://servicio-genesys-legado.local";

    // Establece la URL base sobre la que se resolverán las rutas relativas del cliente SOAP
    client.BaseAddress = new Uri(baseUrl);

    // Limita el tiempo de espera a 5 segundos para proteger el SLA de atención del asesor
    client.Timeout = TimeSpan.FromSeconds(5);
});

// Construye la instancia final de la aplicación (WebApplication) con los servicios configurados
var app = builder.Build();

// Solo expone Swagger/SwaggerUI en entorno de desarrollo para no publicar documentación interna en producción
if (app.Environment.IsDevelopment())
{
    // Genera el documento OpenAPI/Swagger JSON
    app.UseSwagger();
    // Sirve la interfaz visual interactiva de Swagger en /swagger
    app.UseSwaggerUI();
}

// Aplica la política CORS en el pipeline de peticiones antes de llegar a los endpoints
app.UseCors(ReactPanelCorsPolicy);

// Redirige automáticamente las peticiones HTTP planas hacia HTTPS cuando aplique
app.UseHttpsRedirection();

// Si habilitas autenticación JWT (AddAuthentication().AddJwtBearer()), aquí iría: app.UseAuthentication();

// Evalúa políticas/atributos de autorización ([Authorize]) sobre el usuario autenticado
app.UseAuthorization();

// Mapea las rutas definidas en los controladores hacia el pipeline de enrutamiento
app.MapControllers();

// Arranca el servidor web y deja la aplicación escuchando peticiones entrantes
app.Run();