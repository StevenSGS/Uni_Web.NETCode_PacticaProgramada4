using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Abstracciones.Seguridad;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;

namespace Pruebas.Integracion;

/// <summary>
/// Arranca el API EN MEMORIA con WebApplicationFactory (sin red y sin base de datos real).
/// La cadena de conexión es falsa y Base:MigrarAlIniciar va en false, así que el DbContext nunca
/// se conecta. El DA de usuarios se sustituye por un simulacro para no depender de SQL Server.
/// </summary>
public class ApiEnMemoria : WebApplicationFactory<Program>
{
    public Mock<IUsuarioDA> Usuarios { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Mismos nombres de configuración que API/appsettings.json, con valores válidos para la prueba.
        builder.UseSetting("ConnectionStrings:SistemaSoporte", "Server=(local);Database=Pruebas;Trusted_Connection=True");
        builder.UseSetting("Base:MigrarAlIniciar", "false");
        builder.UseSetting("Seguridad:Exigir", "true");
        builder.UseSetting("Jwt:Emisor", "SistemaSoporte");
        builder.UseSetting("Jwt:Audiencia", "SistemaSoporte.Clientes");
        builder.UseSetting("Jwt:Clave", "clave-solo-para-las-pruebas-de-integracion-2026");
        builder.UseSetting("Almacenamiento:Tickets", "Memoria");

        builder.ConfigureTestServices(servicios =>
        {
            // El login consulta IUsuarioDA: se reemplaza el de SQL por el simulacro.
            servicios.RemoveAll<IUsuarioDA>();
            servicios.AddScoped(_ => Usuarios.Object);
        });
    }
}

public class ApiIntegracionTests : IClassFixture<ApiEnMemoria>
{
    private readonly ApiEnMemoria _api;

    public ApiIntegracionTests(ApiEnMemoria api) => _api = api;

    [Fact]
    public async Task Login_ConCredencialesIncorrectas_Devuelve401ConProblemDetails()
    {
        // Arrange: el DA no encuentra el correo, igual que si no existiera en la base.
        _api.Usuarios
            .Setup(u => u.ObtenerPorCorreoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Usuario?)null);
        var cliente = _api.CreateClient();

        // Act
        var respuesta = await cliente.PostAsJsonAsync("/api/auth/login",
            new { correo = "nadie@soporte.local", password = "incorrecta" });

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
        Assert.Equal("application/problem+json", respuesta.Content.Headers.ContentType?.MediaType);

        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Credenciales inválidas", problema.GetProperty("title").GetString());
        Assert.Equal(401, problema.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problema.GetProperty("detail").GetString()));
    }

    [Fact]
    public async Task RutaProtegida_SinToken_Devuelve401()
    {
        // Arrange
        var cliente = _api.CreateClient();

        // Act
        var respuesta = await cliente.GetAsync("/api/etiquetas");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }
}
