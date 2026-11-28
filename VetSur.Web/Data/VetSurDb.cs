using Microsoft.EntityFrameworkCore;
using VetSur.Web.Models;

namespace VetSur.Web.Data;

public sealed class VetSurDb(DbContextOptions<VetSurDb> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder m)
    {
        m.HasDefaultSchema("dbo");
        m.Entity<Usuario>().ToTable("Usuario", t => t.HasCheckConstraint("CK_Usuario_Rol", "[Rol] BETWEEN 1 AND 3"));
        m.Entity<Propietario>().ToTable("Propietario");
        m.Entity<Especie>().ToTable("Especie");
        m.Entity<Raza>().ToTable("Raza");
        m.Entity<Paciente>().ToTable("Paciente", t => t.HasCheckConstraint("CK_Paciente_Peso", "[PesoKg] BETWEEN 0.05 AND 150"));
        m.Entity<Cita>().ToTable("Cita");
        m.Entity<Atencion>().ToTable("Atencion", t =>
        {
            t.HasCheckConstraint("CK_Atencion_Peso", "[PesoKg] BETWEEN 0.05 AND 150");
            t.HasCheckConstraint("CK_Atencion_Temperatura", "[Temperatura] BETWEEN 35 AND 43");
        });
        m.Entity<Vacunacion>().ToTable("Vacunacion", t =>
            t.HasCheckConstraint("CK_Vacunacion_Proxima", "[ProximaDosis] IS NULL OR [ProximaDosis] > [FechaAplicacion]"));

        m.UseCollation("Latin1_General_100_CI_AI");
        m.Entity<Usuario>().HasIndex(x => x.NombreUsuario).IsUnique();
        m.Entity<Propietario>().HasIndex(x => new { x.TipoDocumento, x.NumeroDocumento }).IsUnique();
        m.Entity<Especie>().HasIndex(x => x.Nombre).IsUnique();
        m.Entity<Raza>().HasIndex(x => new { x.EspecieId, x.Nombre }).IsUnique();
        m.Entity<Paciente>().HasIndex(x => x.CodigoHistoria).IsUnique();
        m.Entity<Paciente>().HasIndex(x => x.NumeroHistoria).IsUnique();
        m.Entity<Paciente>().HasIndex(x => x.Microchip).IsUnique();
        m.Entity<Paciente>().HasIndex(x => new { x.PropietarioId, x.Nombre, x.EspecieId }).IsUnique();
        m.Entity<Paciente>().Property(x => x.PesoKg).HasPrecision(6, 2);
        m.Entity<Atencion>().Property(x => x.PesoKg).HasPrecision(6, 2);
        m.Entity<Atencion>().Property(x => x.Temperatura).HasPrecision(4, 2);
        m.Entity<Atencion>().HasIndex(x => x.CitaId).IsUnique();
        m.Entity<Vacunacion>().HasIndex(x => x.RefuerzoDeId).IsUnique();
        m.Entity<Vacunacion>().HasIndex(x => x.ProximaDosis);
        m.Entity<Cita>().HasIndex(x => x.CitaAnteriorId).IsUnique();
        m.Entity<Cita>().HasIndex(x => new { x.VeterinarioId, x.FechaHora });
        m.Entity<Cita>().HasIndex(x => new { x.PacienteId, x.FechaHora });

        foreach (var fk in m.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
