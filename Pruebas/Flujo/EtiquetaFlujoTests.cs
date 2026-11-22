using Abstracciones.Etiquetas;
using Abstracciones.Excepciones;
using Flujo.Etiquetas;
using Moq;

namespace Pruebas;

/// <summary>
/// Pruebas de las reglas del módulo Etiquetas. El DA es un simulacro (Moq).
/// </summary>
public class EtiquetaFlujoTests
{
    private readonly Mock<IEtiquetaDA> _da = new();
    private readonly EtiquetaFlujo _flujo;

    public EtiquetaFlujoTests()
    {
        _flujo = new EtiquetaFlujo(_da.Object);
    }

    [Fact]
    public async Task Crear_RecortaElNombreYDejaElColorEnMinuscula()
    {
        _da.Setup(d => d.ObtenerPorNombreAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync((Etiqueta?)null);
        _da.Setup(d => d.AgregarAsync(It.IsAny<Etiqueta>(), It.IsAny<CancellationToken>()))
           .ReturnsAsync((Etiqueta e, CancellationToken _) => { e.Id = 10; return e; });

        var resultado = await _flujo.CrearAsync(
            new EtiquetaCrearDto { Nombre = "  Facturación  ", Color = "#FF8800" }, CancellationToken.None);

        Assert.Equal("Facturación", resultado.Nombre);
        Assert.Equal("#ff8800", resultado.Color);
    }

    [Fact]
    public async Task Crear_ConNombreRepetido_LanzaConflictoYNoGuarda()
    {
        _da.Setup(d => d.ObtenerPorNombreAsync("Facturación", It.IsAny<CancellationToken>()))
           .ReturnsAsync(new Etiqueta { Id = 3, Nombre = "Facturación" });

        await Assert.ThrowsAsync<ConflictoException>(() =>
            _flujo.CrearAsync(new EtiquetaCrearDto { Nombre = "Facturación", Color = "#ff8800" }, CancellationToken.None));

        // Verifica además que NO se intentó guardar nada.
        _da.Verify(d => d.AgregarAsync(It.IsAny<Etiqueta>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Obtener_SiNoExiste_LanzaNoEncontrado()
    {
        _da.Setup(d => d.ObtenerPorIdAsync(99, It.IsAny<CancellationToken>())).ReturnsAsync((Etiqueta?)null);

        await Assert.ThrowsAsync<NoEncontradoException>(() => _flujo.ObtenerAsync(99, CancellationToken.None));
    }
}
