using Abstracciones.Seguridad;
using Flujo.Seguridad;
using Moq;

namespace Pruebas;

/// <summary>
/// Pruebas del inicio de sesión. El DA y el generador de tokens son simulacros (Moq):
/// no hay base de datos ni se firma un JWT real.
/// </summary>
public class AutenticacionFlujoTests
{
    private readonly Mock<IUsuarioDA> _usuarios = new();
    private readonly Mock<IGeneradorToken> _generador = new();
    private readonly AutenticacionFlujo _flujo;

    public AutenticacionFlujoTests()
    {
        _flujo = new AutenticacionFlujo(_usuarios.Object, _generador.Object);
    }

    private static Usuario UsuarioActivo(string correo = "agente@soporte.local") => new()
    {
        Id = 2,
        Correo = correo,
        Nombre = "Agente de soporte",
        ClaveHash = HasherPassword.Hashear("Soporte2026!"),
        Rol = RolUsuario.Agente,
        Activo = true
    };

    [Fact]
    public async Task IniciarSesion_ConCredencialesCorrectas_DevuelveTokenYRol()
    {
        var usuario = UsuarioActivo();
        _usuarios.Setup(u => u.ObtenerPorCorreoAsync("agente@soporte.local", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(usuario);
        var expira = DateTime.UtcNow.AddMinutes(60);
        _generador.Setup(g => g.Generar(usuario)).Returns(("token-de-prueba", expira));

        var sesion = await _flujo.IniciarSesionAsync(
            new LoginDto { Correo = "agente@soporte.local", Password = "Soporte2026!" }, CancellationToken.None);

        Assert.Equal("token-de-prueba", sesion.Token);
        Assert.Equal("Agente", sesion.Rol);
        Assert.Equal("Agente de soporte", sesion.Nombre);
        _generador.Verify(g => g.Generar(usuario), Times.Once);
    }

    [Fact]
    public async Task IniciarSesion_ConCorreoInexistente_LanzaCredencialesInvalidas()
    {
        _usuarios.Setup(u => u.ObtenerPorCorreoAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                 .ReturnsAsync((Usuario?)null);

        await Assert.ThrowsAsync<CredencialesInvalidasException>(() =>
            _flujo.IniciarSesionAsync(new LoginDto { Correo = "nadie@soporte.local", Password = "Soporte2026!" }, CancellationToken.None));

        _generador.Verify(g => g.Generar(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task IniciarSesion_ConContrasenaIncorrecta_LanzaCredencialesInvalidas()
    {
        _usuarios.Setup(u => u.ObtenerPorCorreoAsync("agente@soporte.local", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(UsuarioActivo());

        await Assert.ThrowsAsync<CredencialesInvalidasException>(() =>
            _flujo.IniciarSesionAsync(new LoginDto { Correo = "agente@soporte.local", Password = "incorrecta" }, CancellationToken.None));
    }

    [Fact]
    public async Task IniciarSesion_ConUsuarioInactivo_LanzaCredencialesInvalidas()
    {
        var inactivo = UsuarioActivo();
        inactivo.Activo = false;
        _usuarios.Setup(u => u.ObtenerPorCorreoAsync("agente@soporte.local", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(inactivo);

        await Assert.ThrowsAsync<CredencialesInvalidasException>(() =>
            _flujo.IniciarSesionAsync(new LoginDto { Correo = "agente@soporte.local", Password = "Soporte2026!" }, CancellationToken.None));
    }

    [Fact]
    public async Task IniciarSesion_NormalizaElCorreoAntesDeConsultarElDA()
    {
        var usuario = UsuarioActivo();
        _usuarios.Setup(u => u.ObtenerPorCorreoAsync("agente@soporte.local", It.IsAny<CancellationToken>()))
                 .ReturnsAsync(usuario);
        _generador.Setup(g => g.Generar(usuario)).Returns(("token", DateTime.UtcNow.AddMinutes(60)));

        await _flujo.IniciarSesionAsync(
            new LoginDto { Correo = "  AGENTE@Soporte.Local  ", Password = "Soporte2026!" }, CancellationToken.None);

        // Se consultó con el correo ya limpio: sin espacios y en minúsculas.
        _usuarios.Verify(u => u.ObtenerPorCorreoAsync("agente@soporte.local", It.IsAny<CancellationToken>()), Times.Once);
    }
}
