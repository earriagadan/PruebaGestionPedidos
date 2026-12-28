using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using Pedidos.Contratos;

namespace GestionPedidos.Web.Components.Pedidos;

/// <summary>Datos en edición. El contrato es inmutable y no admite campos vacíos; el formulario necesita ambas cosas.</summary>
public sealed class PedidoFormulario
{
    public string Cliente { get; set; } = string.Empty;

    public List<ItemFormulario> Items { get; } = [new()];

    /// <summary>Nulo si los valores ingresados desbordan el cálculo; en ese caso la validación los rechaza.</summary>
    public decimal? Total
    {
        get
        {
            try
            {
                return Items.Sum(i => (i.Cantidad ?? 0) * (i.PrecioUnitario ?? 0));
            }
            catch (OverflowException)
            {
                return null;
            }
        }
    }

    public CrearPedidoRequest CrearRequest() => new()
    {
        Cliente = Cliente,
        Items = Items.ConvertAll(i => new ItemPedidoRequest
        {
            Producto = i.Producto,
            Cantidad = i.Cantidad ?? 0,
            PrecioUnitario = i.PrecioUnitario ?? 0
        }),
        Total = Total ?? 0
    };

    /// <summary>
    /// Valida con los mismos atributos del contrato que usa la API y devuelve los errores con sus mismos nombres de
    /// campo. DataAnnotationsValidator no sirve aquí porque no revisa los elementos de una lista.
    /// </summary>
    public static Dictionary<string, string[]> Validar(CrearPedidoRequest request)
    {
        var errores = new Dictionary<string, string[]>();
        Agregar(request, prefijo: "");
        for (var i = 0; i < request.Items.Count; i++)
        {
            Agregar(request.Items[i], $"items[{i}].");
        }

        return errores;

        void Agregar(object valor, string prefijo)
        {
            var resultados = new List<ValidationResult>();
            Validator.TryValidateObject(valor, new ValidationContext(valor), resultados, validateAllProperties: true);
            foreach (var grupo in resultados.GroupBy(r => r.MemberNames.First()))
            {
                errores[prefijo + JsonNamingPolicy.CamelCase.ConvertName(grupo.Key)] =
                    grupo.Select(r => r.ErrorMessage!).ToArray();
            }
        }
    }
}

public sealed class ItemFormulario
{
    public string Producto { get; set; } = string.Empty;

    public int? Cantidad { get; set; } = 1;

    public decimal? PrecioUnitario { get; set; }
}
