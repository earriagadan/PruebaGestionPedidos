namespace Pedidos.Dominio;

/// <summary>Límites de los montos, equivalentes a NUMBER(18,2) en Oracle.</summary>
internal static class Monto
{
    public const decimal Maximo = 9_999_999_999_999_999.99m;

    public static bool TieneMasDeDosDecimales(decimal valor) => decimal.Round(valor, 2) != valor;
}
