# Verificación de VetSur

Hay 69 pruebas unitarias, incluidas las de reglas de dominio, reportes y aprendizaje automático. Desde la raíz, ejecuta `dotnet test VetSur.Tests` con el runtime de ASP.NET Core 8 instalado.

## Prueba de usabilidad con recepción

El Anexo D del informe contiene el guion de capacitación de 30 minutos y la ficha de observación. La prueba usa una cuenta de recepción en un catálogo de demostración separado, por ejemplo `VetSurUsabilidad2022`. Tras iniciarlo por primera vez con VetSur, `usabilidad.sql` carga los tres propietarios ficticios del guion. Antes de cada sesión, el moderador asigna un turno futuro disponible con un veterinario.

## Pruebas de navegador

Usa un catálogo vacío reservado para las pruebas en SQL Server LocalDB. Este recorrido crea y cambia registros, atiende un turno ficticio, desactiva una cuenta creada por la prueba y provoca el bloqueo de la segunda cuenta veterinaria de la demostración. El catálogo de uso habitual es independiente.

En una terminal, desde la raíz, ejecuta el archivo publicado con otra cadena de conexión y puerto. Cambia el sufijo del catálogo cuando repitas el recorrido completo.

```powershell
$env:ConnectionStrings__VetSur = 'Server=(localdb)\MSSQLLocalDB;Database=VetSurPrueba01;Integrated Security=True;TrustServerCertificate=True'
..\VetSur.exe --no-browser --urls http://127.0.0.1:5191
```

Si el archivo está en otro directorio, usa su ruta. Opcionalmente inicia el proyecto con `dotnet run --project VetSur.Web -- --no-browser --urls http://127.0.0.1:5191`.

En otra terminal, dentro de `verificacion`:

```powershell
npm ci
npx playwright install chromium
npm test
npm run carga
```

Con `VETSUR_CHROME` puedes señalar un navegador Chromium instalado. Con `VETSUR_QA_URL` puedes indicar otro puerto de la aplicación de prueba. El directorio ignorado `capturas` recibe la evidencia visual y la ficha de impresión. La medición de carga usa 20 sesiones autenticadas y seis rutas con datos sintéticos. Reporta p95 y máximo de cada ruta.
