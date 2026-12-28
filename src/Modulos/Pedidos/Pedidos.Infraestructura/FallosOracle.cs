using Oracle.ManagedDataAccess.Client;

namespace Pedidos.Infraestructura;

/// <summary>Distingue una caída temporal de Oracle de un error de programación o de datos.</summary>
public static class FallosOracle
{
    private static readonly HashSet<int> CodigosNoDisponible =
    [
        1033, 1034, 1089, 1090, 1109,               // Instancia iniciando, detenida o cerrándose.
        3113, 3114, 3135,                           // Conexión perdida.
        12152, 12170, 12514, 12528, 12537, 12541,   // Listener o red.
        12543, 12545, 12547, 12570, 12571,
        50000, 50201                                // Driver: tiempo de espera agotado o servidor inalcanzable.
    ];

    public static bool EsNoDisponible(Exception? excepcion)
    {
        for (; excepcion is not null; excepcion = excepcion.InnerException)
        {
            if (excepcion is OracleException oracle && CodigosNoDisponible.Contains(oracle.Number))
            {
                return true;
            }
        }

        return false;
    }
}
