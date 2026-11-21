# VetSur

Aplicación web local para el registro de pacientes de una clínica veterinaria de Lima Sur. Usa C#, ASP.NET Core MVC sobre .NET 8, Entity Framework Core y SQL Server. El [informe académico integrado](docs/Informe-integrado-VetSur-PC04.pdf) incluye la matriz de trazabilidad y las especificaciones de [los diez casos de uso](docs/casos-de-uso.md).

## Ejecutar la demostración en Windows

1. En Windows x64, comprueba que SQL Server Express LocalDB esté instalado. La instancia predeterminada es `MSSQLLocalDB`. También puedes usar otra instancia SQL Server mediante la configuración indicada más abajo.
2. Ejecuta `VetSur.exe`. Incluye el entorno de ejecución de .NET y abre el navegador en `http://127.0.0.1:5187`. Deja la consola abierta durante el uso.
3. Entra con `admin`, `recepcion`, `veterinario` o `veterinaria`. La contraseña de demostración de los cuatro perfiles es `VetSurDemo!2026`.

El primer inicio crea el catálogo separado `VetSurDemo` y carga datos ficticios. El SQL persiste entre reinicios. La semilla se aplica solo si el catálogo carece de usuarios. Para conservar los datos y evitar una aplicación concurrente sobre el arranque inicial, abre una sola instancia del ejecutable por catálogo. Ctrl+C en la consola detiene el servidor.

## Abrir en VS Code

Abre la raíz del repositorio con `code .`. Instala la extensión C# recomendada y usa F5 con **VetSur local**. Se requiere un SDK capaz de compilar .NET 8. El perfil compila un proceso autocontenido de Windows x64.

Desde una terminal con el SDK y el runtime de ASP.NET Core 8:

```powershell
dotnet run --project VetSur.Web -- --no-browser
dotnet test VetSur.Tests
```

Para reconstruir el ejecutable autónomo:

```powershell
dotnet publish VetSur.Web -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:AssemblyName=VetSur -o dist
```

## Recorrido de la aplicación

| Caso | Pantalla o acción |
| --- | --- |
| CU-01 Acceder y administrar cuentas | Acceso y Usuarios |
| CU-02 Gestionar propietarios | Propietarios |
| CU-03 Gestionar pacientes | Propietarios → ficha del propietario → mascotas; estado en la historia |
| CU-04 Gestionar la agenda | Agenda de citas |
| CU-05 Registrar actividad clínica | Nueva atención y Registrar vacuna |
| CU-06 Consultar la historia clínica | Historias clínicas |
| CU-07 Consultar el panel y los reportes | Inicio / Panel y Reportes |
| CU-08 Reprogramar una cita | Detalle de un turno futuro abierto |
| CU-09 Imprimir o guardar la ficha clínica | Historia → Imprimir ficha → Imprimir / Guardar PDF |
| CU-10 Dar seguimiento a refuerzos | Vacunaciones y Registrar refuerzo |

Recepción y administración mantienen propietarios, pacientes y agenda. Solo el personal veterinario registra la actividad clínica. Administración gestiona cuentas y reportes. Administración y veterinaria pueden imprimir la ficha.

## SQL Server y configuración

- `ConnectionStrings__VetSur` reemplaza la conexión. Usa un catálogo exclusivo del proyecto con un usuario autorizado. La inicialización de demostración y de clínica deben usar catálogos distintos.
- `VetSur__Demo=false` permite crear un catálogo sin datos de ejemplo ni credenciales de demostración. Para su primer arranque incluye `VetSur__ClaveInicial` como variable temporal del proceso. La cuenta inicial se llama `admin`.
- La ejecución de demostración se vincula a la interfaz local. Para un despliegue de clínica configura HTTPS y el entorno de hospedaje antes de habilitar el acceso. No uses el catálogo de demostración con datos reales.
- `docs/esquema.sql` contiene el DDL generado por EF Core. La aplicación crea el esquema vacío de forma automática. Para evolucionar un catálogo existente en el siguiente incremento, agrega migraciones de EF y prueba el respaldo y la restauración.
- `docs/Respaldo-VetSur.ps1` ejecuta y verifica un respaldo SQL y conserva 30 días en el destino. Para un entorno de clínica, prográmalo usando la cuenta que tenga acceso a la instancia y concede al motor SQL permisos de escritura sobre el directorio elegido.

## Arquitectura y segunda entrega

`Controllers` y `Views` forman la presentación MVC. `Services` conserva las reglas, autorización de negocio y orquestación. `Data` concentra el contexto, Repository y Unit of Work. La agenda evita cruces concurrentes mediante un bloqueo transaccional; la atención y la reprogramación confirman los cambios relacionados en una sola transacción.

La segunda entrega agrega aprendizaje automático con ML.NET: la agenda estima la **probabilidad de inasistencia** de cada cita futura abierta y la historia clínica muestra la **predisposición del paciente a grupos de enfermedad** según especie, raza, edad, peso y antecedentes. La predisposición también considera el **mes y la estación** de la consulta. Los modelos se entrenan al iniciar el servidor y se actualizan cada 24 horas con el historial de la clínica. **Reportes** reúne tasas de atención, rotación de pacientes, carga por veterinario, un diagrama de Gantt de la atención diaria, la proyección de inasistencias y la predisposición estacional, y exporta las citas del período en CSV. Los detalles, los datos y la evaluación están en [segunda-entrega-ml.md](docs/segunda-entrega-ml.md). El informe registra las verificaciones ejecutadas y las que requieren un entorno de aceptación.

Los pictogramas de la interfaz provienen de Bootstrap Icons. Su licencia MIT está en `docs/LICENSE-bootstrap-icons.txt`.

## Repetir la verificación integrada

Consulta [la guía de verificación](verificacion/README.md) para ejecutar los diez casos en Chromium con datos ficticios y repetir la medición local de concurrencia.
