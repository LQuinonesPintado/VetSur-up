using VetSur.Web.Services.Aprendizaje;

namespace VetSur.Web.Services;

/// <param name="InasistenciasPrevias">Citas cerradas como inasistencia del mismo paciente antes del turno.</param>
/// <param name="CitasPrevias">Citas cerradas (atendidas o con inasistencia) del mismo paciente antes del turno.</param>
public sealed record DatosRiesgoInasistencia(int DiaSemana, int HoraLocal, double HorasDeAntelacion,
    bool Confirmada, bool ProcedeDeReprogramacion, int InasistenciasPrevias = 0, int CitasPrevias = 0);

public interface IRiesgoInasistencia
{
    ValueTask<double?> EstimarAsync(DatosRiesgoInasistencia datos, CancellationToken cancellationToken);
}

public sealed class SinModeloDeRiesgo : IRiesgoInasistencia
{
    public ValueTask<double?> EstimarAsync(DatosRiesgoInasistencia datos, CancellationToken cancellationToken) =>
        ValueTask.FromResult<double?>(null);
}

/// <summary>Adaptador de segunda entrega: regresión logística de ML.NET cargada en el mismo proceso.</summary>
public sealed class ModeloDeRiesgoML(ModelosClinicos modelos) : IRiesgoInasistencia
{
    public ValueTask<double?> EstimarAsync(DatosRiesgoInasistencia datos, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(modelos.Inasistencia(datos));
    }
}
