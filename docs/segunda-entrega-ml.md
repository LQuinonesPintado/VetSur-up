# Predicción de inasistencia en la segunda entrega

El objetivo propuesto es ordenar el seguimiento de turnos confirmados y programados por probabilidad de inasistencia. El personal conserva la decisión sobre contacto, agenda y atención. El primer incremento ejecuta `SinModeloDeRiesgo` y retorna `null`. La agenda omite el indicador cuando el adaptador no entrega un valor entre 0 y 1.

## Contrato e integración

- `IRiesgoInasistencia.EstimarAsync` recibe `DatosRiesgoInasistencia` y devuelve una probabilidad opcional. `AgendaService` lo invoca al consultar el detalle futuro de una cita abierta.
- Los campos son día de la semana, hora de Lima, horas entre la creación y el turno, indicador de confirmación e indicador de que proviene de una reprogramación.
- `Cita` conserva fecha programada, creación, confirmación, cierre y vínculo con el turno previo. Los horarios de agenda se guardan en hora de Lima y las marcas de eventos en UTC. Un turno reprogramado conserva su cierre anterior.
- Un adaptador de segunda entrega podrá cargar el modelo en el mismo proceso o consultar un servicio interno con un tiempo de espera limitado. Sustituir su registro en `Program.cs`. Ante modelo ausente, incompatible o fuera de servicio, devolver `null` y conservar la agenda operativa.
- La fecha y el momento de observación para la evaluación se fijarán antes de preparar el conjunto. Si se decide puntuar a 24 horas, reproducir el mismo corte al entrenar y al inferir. Incluir la confirmación únicamente cuando `ConfirmadaUtc` sea anterior al corte y conservar las citas ya creadas en ese instante.

## Preparación y evaluación

1. Acordar propósito, custodia y ventana de observación con el responsable de los datos. Extraer únicamente los cinco atributos, etiqueta y campos mínimos para validar temporalmente el conjunto. Excluir identificadores, contacto, motivos, diagnósticos y texto libre.
2. Etiquetar `Inasistencia` como positiva y `Atendida` como negativa. Excluir canceladas, reprogramadas y abiertas. Depurar inconsistencias de fecha, revisar el cierre manual y documentar el sesgo de selección.
3. Separar entrenamiento y evaluación cronológicamente. Evitar que versiones del mismo turno crucen particiones. Mantener fuera del conjunto de entrenamiento los datos ficticios.
4. Comparar con la proporción histórica y una regresión logística. Revisar precisión, exhaustividad, PR-AUC y calibración. Evaluar el umbral en función de la capacidad real de seguimiento y documentar variaciones por grupo cuando haya muestra suficiente.
5. Registrar versión del conjunto y modelo, resultados y umbral. Validar casos de caída, respuestas inválidas y tiempos de espera. Si el indicador resulta útil en piloto, exponer la probabilidad como ayuda de seguimiento sin bloquear ni cancelar citas.

El repositorio de esta entrega contiene el contrato, la integración del adaptador nulo y las marcas necesarias en SQL Server. La recolección de datos, el entrenamiento y la evaluación corresponden al segundo entregable.
