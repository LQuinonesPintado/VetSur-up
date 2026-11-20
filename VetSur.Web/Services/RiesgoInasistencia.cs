namespace VetSur.Web.Services;

public sealed record DatosRiesgoInasistencia(int DiaSemana, int HoraLocal, double HorasDeAntelacion,
    bool Confirmada, bool ProcedeDeReprogramacion);

public interface IRiesgoInasistencia
{
    ValueTask<double?> EstimarAsync(DatosRiesgoInasistencia datos, CancellationToken cancellationToken);
}

public sealed class SinModeloDeRiesgo : IRiesgoInasistencia
{
    public ValueTask<double?> EstimarAsync(DatosRiesgoInasistencia datos, CancellationToken cancellationToken) =>
        ValueTask.FromResult<double?>(null);
}
