using Abstracciones.Seguridad;

namespace Pruebas;

/// <summary>
/// Pruebas de la función pura de hash de contraseñas. No hace falta Moq ni base de datos:
/// entra un texto y sale (o se verifica) un hash, sin dependencias.
/// Patrón de cada prueba: Arrange (preparar) / Act (ejecutar) / Assert (verificar).
/// </summary>
public class HasherPasswordTests
{
    [Fact]
    public void Hashear_NoDevuelveLaContrasenaEnTextoPlano()
    {
        // Arrange
        const string password = "Soporte2026!";

        // Act
        var hash = HasherPassword.Hashear(password);

        // Assert
        Assert.NotEqual(password, hash);
        Assert.DoesNotContain(password, hash);
    }

    [Fact]
    public void Hashear_ConLaMismaContrasena_ProduceHashesDistintos()
    {
        // Arrange
        const string password = "Soporte2026!";

        // Act
        var primero = HasherPassword.Hashear(password);
        var segundo = HasherPassword.Hashear(password);

        // Assert
        // No son iguales porque cada llamada genera una sal aleatoria nueva: mismo password, distinto hash.
        // Eso es justo lo que impide comparar hashes entre usuarios o usar tablas precalculadas.
        Assert.NotEqual(primero, segundo);
    }

    [Fact]
    public void Verificar_ConLaContrasenaCorrecta_DevuelveTrue()
    {
        // Arrange
        const string password = "Soporte2026!";
        var hash = HasherPassword.Hashear(password);

        // Act
        var resultado = HasherPassword.Verificar(password, hash);

        // Assert
        Assert.True(resultado);
    }

    [Fact]
    public void Verificar_ConUnaContrasenaIncorrecta_DevuelveFalse()
    {
        // Arrange
        var hash = HasherPassword.Hashear("Soporte2026!");

        // Act
        var resultado = HasherPassword.Verificar("OtraClave2026!", hash);

        // Assert
        Assert.False(resultado);
    }

    [Fact]
    public void Verificar_ConUnHashCorrupto_DevuelveFalse()
    {
        // Arrange
        const string hashCorrupto = "abc";

        // Act
        var resultado = HasherPassword.Verificar("Soporte2026!", hashCorrupto);

        // Assert
        Assert.False(resultado);
    }
}
