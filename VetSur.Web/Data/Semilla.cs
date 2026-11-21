using Microsoft.EntityFrameworkCore;
using VetSur.Web.Models;
using VetSur.Web.Services;

namespace VetSur.Web.Data;

public static class Semilla
{
    public static Task InicializarAsync(IUnidadDeTrabajo datos, TimeProvider reloj, bool demo, IConfiguration config) =>
        datos.EscribirAsync(async () =>
        {
            var usuarios = datos.Repositorio<Usuario>();
            if (await usuarios.Consulta.AnyAsync()) return false;
            if (!demo)
            {
                var clave = config["VetSur:ClaveInicial"];
                if (clave is null || clave.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(clave))
                    throw new InvalidOperationException("Define VetSur__ClaveInicial con 12 a 128 caracteres para crear la primera cuenta.");
                usuarios.Agregar(Cuenta("admin", "Administración", Rol.Administrador, clave));
            }
            else
            {
                const string clave = "VetSurDemo!2026";
                usuarios.Agregar(Cuenta("admin", "Valeria Torres", Rol.Administrador, clave));
                usuarios.Agregar(Cuenta("recepcion", "Lucía Vargas", Rol.Recepcionista, clave));
                usuarios.Agregar(Cuenta("veterinario", "Renzo Mendoza", Rol.Veterinario, clave));
                usuarios.Agregar(Cuenta("veterinaria", "Mariana Vidal", Rol.Veterinario, clave));
            }

            var razasPorNombre = new Dictionary<string, Raza>();
            var perro = CrearEspecie("Canino", "Mestizo", "Schnauzer miniatura", "Cocker spaniel", "Labrador", "Poodle", "Rottweiler");
            var gato = CrearEspecie("Felino", "Mestizo", "Común europeo", "Siamés", "Persa");
            CrearEspecie("Conejo", "Enano", "Belier");
            CrearEspecie("Cuy", "Peruana", "Andina");
            CrearEspecie("Hámster", "Sirio", "Ruso");
            CrearEspecie("Ave", "Canario", "Periquito");
            CrearEspecie("Tortuga", "Orejas rojas");
            if (!demo)
            {
                await datos.GuardarAsync();
                return true;
            }

            var utc = reloj.GetUtcNow().UtcDateTime;
            var hoy = Reglas.FechaLima(reloj);
            var propietarios = new[]
            {
                CrearPropietario("Carlos Huamán", "41527836", "987654321", "San Juan de Miraflores", "Av. Los Héroes 1250"),
                CrearPropietario("Patricia Alarcón", "45873210", "956321478", "Chorrillos", "Jr. Las Gaviotas 318"),
                CrearPropietario("David Paredes", "40218963", "945612378", "Chorrillos", "Av. Huaylas 742"),
                CrearPropietario("María Vega", "47396521", "932145876", "Villa El Salvador", "Sector 3, Grupo 12, Mz. B Lt. 8")
            };
            var rocky = CrearPaciente(1, "Rocky", perro, Sexo.Macho, 8.75m, 4, propietarios[0], "Schnauzer miniatura");
            var michi = CrearPaciente(2, "Michi", gato, Sexo.Hembra, 4.60m, 2, propietarios[1], "Siamés");
            var toby = CrearPaciente(3, "Toby", perro, Sexo.Macho, 13.80m, 4, propietarios[2], "Cocker spaniel");
            toby.Alergias = "Sensibilidad a la amoxicilina. Revisa los antecedentes antes de medicar.";
            var bella = CrearPaciente(4, "Bella", perro, Sexo.Hembra, 6.30m, 8, propietarios[3], "Poodle");
            await datos.GuardarAsync();
            var renzo = await usuarios.Consulta.SingleAsync(x => x.NombreUsuario == "veterinario");
            var mariana = await usuarios.Consulta.SingleAsync(x => x.NombreUsuario == "veterinaria");
            var citas = datos.Repositorio<Cita>();
            citas.Agregar(CrearCita(rocky, renzo, "Consulta general", 8, 30, EstadoCita.Confirmada));
            citas.Agregar(CrearCita(michi, mariana, "Control preventivo", 9, 0, EstadoCita.Programada));
            citas.Agregar(CrearCita(toby, renzo, "Control anual", 10, 0, EstadoCita.Programada));
            citas.Agregar(CrearCita(bella, mariana, "Revisión de seguimiento", 10, 30, EstadoCita.Programada));

            var atenciones = datos.Repositorio<Atencion>();
            atenciones.Agregar(CrearAtencion(toby, renzo, 32, 13.80m, "Control preventivo"));
            atenciones.Agregar(CrearAtencion(toby, mariana, 85, 13.60m, "Revisión anual"));
            atenciones.Agregar(CrearAtencion(toby, renzo, 167, 13.40m, "Control de peso"));
            atenciones.Agregar(CrearAtencion(toby, renzo, 240, 13.20m, "Otitis externa leve"));
            atenciones.Agregar(CrearAtencion(bella, mariana, 120, 6.40m, "Enfermedad periodontal grado I"));
            var vacunas = datos.Repositorio<Vacunacion>();
            vacunas.Agregar(CrearVacuna(toby, renzo, "Antirrábica", "RAB-2511A", -350, 4));
            vacunas.Agregar(CrearVacuna(toby, renzo, "Múltiple canina", "MUL-2510C", -360, -2));
            vacunas.Agregar(CrearVacuna(michi, mariana, "Triple felina", "TRF-2512F", -345, 7));
            vacunas.Agregar(CrearVacuna(bella, mariana, "Antirrábica", "RAB-2610B", -40, 325));
            await datos.GuardarAsync();
            return true;

            Especie CrearEspecie(string nombre, params string[] razas)
            {
                var especie = new Especie { Nombre = nombre };
                datos.Repositorio<Especie>().Agregar(especie);
                foreach (var raza in razas)
                {
                    var r = new Raza { Nombre = raza, Especie = especie };
                    razasPorNombre[nombre + "|" + raza] = r;
                    datos.Repositorio<Raza>().Agregar(r);
                }
                return especie;
            }
            Propietario CrearPropietario(string nombre, string documento, string celular, string distrito, string direccion)
            {
                var p = new Propietario { TipoDocumento = Documento.DNI, NumeroDocumento = documento, Celular = celular,
                    Distrito = distrito, Nombre = nombre, Direccion = direccion, ConsentimientoUtc = utc };
                datos.Repositorio<Propietario>().Agregar(p);
                return p;
            }
            Paciente CrearPaciente(int numero, string nombre, Especie especie, Sexo sexo, decimal peso, int edad, Propietario dueño, string raza)
            {
                var p = new Paciente { NumeroHistoria = numero, CodigoHistoria = $"HC-{numero:D6}", Nombre = nombre, Especie = especie,
                    Raza = razasPorNombre[especie.Nombre + "|" + raza],
                    Sexo = sexo, FechaNacimiento = hoy.AddYears(-edad), PesoKg = peso, Propietario = dueño, FechaRegistroUtc = utc.AddDays(-365) };
                datos.Repositorio<Paciente>().Agregar(p);
                return p;
            }
            Cita CrearCita(Paciente p, Usuario vet, string motivo, int h, int m, EstadoCita estado) =>
                new() { PacienteId = p.Id, VeterinarioId = vet.Id, FechaHora = hoy.ToDateTime(new TimeOnly(h, m)), Motivo = motivo,
                    Estado = estado, CreadaUtc = utc.AddDays(-3), ConfirmadaUtc = estado == EstadoCita.Confirmada ? utc.AddDays(-1) : null };
            Atencion CrearAtencion(Paciente p, Usuario vet, int dias, decimal peso, string diagnostico) =>
                new() { PacienteId = p.Id, VeterinarioId = vet.Id, FechaUtc = utc.AddDays(-dias), PesoKg = peso,
                    Temperatura = 38.6m, Anamnesis = "Consulta de control.",
                    Diagnostico = diagnostico, Tratamiento = "Seguimiento clínico." };
            Vacunacion CrearVacuna(Paciente p, Usuario vet, string nombre, string lote, int aplicada, int proxima) =>
                new() { PacienteId = p.Id, VeterinarioId = vet.Id, Nombre = nombre, Lote = lote,
                    FechaAplicacion = hoy.AddDays(aplicada), ProximaDosis = hoy.AddDays(proxima) };
        });

    private static Usuario Cuenta(string usuario, string nombre, Rol rol, string clave)
    {
        var u = new Usuario { NombreUsuario = usuario, Nombre = nombre, Rol = rol };
        u.Hash = AccesoService.Hasher.HashPassword(u, clave);
        return u;
    }
}
