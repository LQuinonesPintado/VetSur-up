# Aprendizaje automático en la segunda entrega

La segunda entrega incorpora dos modelos de ML.NET (`Microsoft.ML` 3.0.1) que se entrenan en memoria al iniciar el servidor y se vuelven a entrenar automáticamente cada 24 horas (`EntrenamientoPeriodico`) para incorporar el historial nuevo de la clínica. Ambos son indicadores de apoyo: no bloquean citas, no cambian estados y no sustituyen el criterio del personal ni el diagnóstico veterinario. Si el entrenamiento falla o aún no termina, la agenda y la historia siguen operativas y omiten los indicadores.

## 1. Probabilidad de inasistencia a una cita

- **Algoritmo:** regresión logística binaria (L-BFGS, regularización L2), con salida de probabilidad calibrada.
- **Variables (`DatosRiesgoInasistencia`):** día de la semana, hora de Lima, horas de antelación entre la creación y el turno, confirmación, procedencia de una reprogramación y, como nuevo atributo, las citas cerradas e inasistencias previas del mismo paciente. Día y hora se codifican one-hot; las numéricas se estandarizan.
- **Etiqueta:** `Inasistencia` positiva y `Atendida` negativa. Se excluyen canceladas, reprogramadas y abiertas. En el historial real la confirmación solo cuenta si ocurrió antes del turno.
- **Integración:** `ModeloDeRiesgoML` reemplaza a `SinModeloDeRiesgo` como `IRiesgoInasistencia` en `Program.cs`. `AgendaService.RiesgosAsync` puntúa en lote las citas futuras abiertas del día. La agenda muestra el porcentaje en cada turno y, en el detalle, el nivel (bajo < 20 %, medio 20–40 %, alto ≥ 40 %) con una sugerencia de seguimiento.

## 2. Predisposición a enfermedades según raza e historial clínico

- **Algoritmo:** regresión logística multinomial (máxima entropía, L-BFGS) sobre diez grupos de enfermedad: dermatológica, otitis, gastrointestinal, articular, dental, cardíaca, urinaria y renal, endocrina y metabólica, respiratoria y ocular.
- **Variables (`PerfilClinico`):** especie, raza (combinada con la especie), sexo, esterilización, edad, etapa de vida según la especie, peso (logaritmo), número de antecedentes por grupo en la historia clínica y **mes de la consulta**. El mes se codifica de forma cíclica (seno y coseno, para que diciembre y enero queden cerca) y como estación de Lima (`Temporada`): verano de enero a marzo, otoño de abril a junio, invierno de julio a setiembre y primavera de octubre a diciembre. En el historial real se usa el mes de cada atención; en la historia clínica, el mes actual.
- **Etiqueta:** el diagnóstico de texto libre de cada atención se asigna a un grupo con `CategoriasClinicas.Clasificar` (palabras clave normalizadas, sin tildes). Las consultas de control sin enfermedad no se usan. Cada atención aporta una fila con los antecedentes registrados *antes* de ella.
- **Integración:** `ClinicaService.Predisposicion` arma el perfil del paciente y la historia clínica muestra a veterinarios y administración los tres grupos más probables, con su probabilidad y los antecedentes que la sustentan.

## Datos de entrenamiento

La clínica aún no tiene volumen histórico suficiente, por lo que el entrenamiento combina:

1. **Conjunto de referencia sintético y reproducible** (`DatosSinteticos`, semilla 2026): 4 000 citas y 5 000 perfiles. Reproduce tendencias descritas en la literatura veterinaria, por ejemplo otitis en cocker spaniel, displasia en labrador y rottweiler, pancreatitis y urolitiasis en schnauzer miniatura, enfermedad dental en poodle y conejos, o problemas urinarios y oculares en persas. Las proporciones son ilustrativas.
2. **Historial real del catálogo SQL Server:** citas cerradas y atenciones con diagnóstico clasificable. Cada fila real pesa 3 veces más que una sintética, así que el historial de la clínica domina conforme crece.

No se extraen identificadores, datos de contacto, motivos ni texto libre distinto del diagnóstico usado para la etiqueta.

## Evaluación

Cada entrenamiento reserva el 20 % de las filas para evaluar y luego ajusta el modelo publicado con todos los datos. Las métricas calculadas son:

| Modelo | Métricas |
| --- | --- |
| Inasistencia | tasa base, AUC ROC, AUC precisión-exhaustividad, F1 con umbral 0.5, log-loss y su reducción frente a la tasa base |
| Predisposición | exactitud micro y macro, acierto entre las 3 primeras, log-loss y su reducción frente a la distribución base |

Referencia con el conjunto sintético: AUC ≈ 0.70 para inasistencia y acierto top-3 ≈ 63 % para predisposición (10 grupos; el azar sería 30 %). `VetSur.Tests/AprendizajeTests.cs` verifica el clasificador de diagnósticos, la reproducibilidad de los datos, que ambos modelos superan su línea base y que el comportamiento es coherente: la confirmación reduce el riesgo, la raza orienta la predisposición, los antecedentes aumentan la recurrencia y la estación modifica el perfil (más riesgo respiratorio en invierno y dermatológico en verano). El conjunto sintético incluye esos efectos estacionales de forma ilustrativa.

## Reporte predictivo

La sección **Proyección clínica y de asistencia** de Reportes usa ambos modelos: ordena las citas abiertas de los próximos 7 días por riesgo de inasistencia, lista las mascotas activas con mayor predisposición en la estación actual y muestra una matriz con la probabilidad promedio de cada grupo de enfermedad por estación, útil para planificar campañas preventivas. Incluye una nota con el AUC de inasistencia y el acierto top-3 del último entrenamiento.

## Antes de un uso clínico real

- Acordar propósito, custodia y ventana de observación con el responsable de los datos.
- Validar solo con datos de la clínica, con partición cronológica, y revisar la calibración y las variaciones por especie o grupo cuando haya muestra suficiente.
- Ajustar el umbral de riesgo a la capacidad real de seguimiento de recepción.
- Revisar con el equipo veterinario el catálogo de grupos y las palabras clave del clasificador de diagnósticos.
