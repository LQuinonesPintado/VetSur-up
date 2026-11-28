using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace VetSur.Web.Data;

public sealed class EsquemaSqlServer(VetSurDb db) : IHealthCheck
{
    private enum Estado { Incompatible, Anterior, Vigente }

    private const string ConsultarEstado = """
        SELECT CASE
            WHEN (SELECT COUNT(*) FROM sys.tables
                  WHERE schema_id = SCHEMA_ID(N'dbo')
                    AND name IN (N'Usuario', N'Propietario', N'Especie', N'Raza',
                                 N'Paciente', N'Cita', N'Atencion', N'Vacunacion')) <> 8 THEN 0
            WHEN COL_LENGTH(N'dbo.Paciente', N'FechaBajaUtc') IS NULL THEN 1
            WHEN EXISTS (
                SELECT 1 FROM sys.columns
                WHERE object_id = OBJECT_ID(N'dbo.Paciente', N'U') AND name = N'FechaBajaUtc'
                  AND system_type_id = TYPE_ID(N'datetime2') AND is_nullable = 1
            ) THEN 2
            ELSE 0
        END AS [Value]
        """;

    public string GenerarScript() => """
        SET ANSI_NULLS ON;
        SET ANSI_PADDING ON;
        SET ANSI_WARNINGS ON;
        SET ARITHABORT ON;
        SET CONCAT_NULL_YIELDS_NULL ON;
        SET QUOTED_IDENTIFIER ON;
        SET NUMERIC_ROUNDABORT OFF;
        GO
        """ + "\n\n" + db.Database.GenerateCreateScript();

    public async Task PrepararAsync()
    {
        await db.Database.EnsureCreatedAsync();
        var estado = await ConsultarAsync(CancellationToken.None);
        if (estado == Estado.Anterior)
        {
            // Se comparte el mismo script con la instalación administrada por el equipo.
            using var recurso = typeof(EsquemaSqlServer).Assembly
                .GetManifestResourceStream("VetSur.ActualizarEsquema.sql")!;
            using var lector = new StreamReader(recurso);
            await db.Database.ExecuteSqlRawAsync(await lector.ReadToEndAsync());
            estado = await ConsultarAsync(CancellationToken.None);
        }

        if (estado != Estado.Vigente)
            throw new InvalidOperationException(
                "El catálogo debe estar dedicado a VetSur. Verifica las ocho tablas en dbo y el esquema de Paciente.");
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken)
        => await ConsultarAsync(cancellationToken) == Estado.Vigente
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy("El esquema de VetSur no está listo.");

    private async Task<Estado> ConsultarAsync(CancellationToken cancellationToken)
        => (Estado)await db.Database.SqlQueryRaw<int>(ConsultarEstado).SingleAsync(cancellationToken);
}
