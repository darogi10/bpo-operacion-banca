# Etapa 1: compilación con el SDK de .NET 8
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

# Copia el archivo de proyecto y restaura dependencias NuGet
COPY ["BpoOperacion.Api.csproj", "./"]
RUN dotnet restore "./BpoOperacion.Api.csproj"

# Copia el resto del código fuente y compila en modo Release
COPY . .
RUN dotnet publish "./BpoOperacion.Api.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Etapa 2: imagen ligera solo con el runtime de ASP.NET Core 8
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app

# Render / plataformas cloud inyectan el puerto en la variable PORT (por defecto 8080)
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "BpoOperacion.Api.dll"]