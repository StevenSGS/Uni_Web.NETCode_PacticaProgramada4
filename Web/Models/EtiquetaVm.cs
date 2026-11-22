namespace Web.Models;

/// <summary>
/// ViewModel de una etiqueta tal como la manda el API. Es la forma que ESTE proyecto necesita del JSON,
/// no una copia de EtiquetaDto: el contrato entre los dos proyectos es el JSON, no una clase compartida.
/// </summary>
public class EtiquetaVm
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Color { get; set; } = "#6c757d";
}
