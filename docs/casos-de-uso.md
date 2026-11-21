# Casos de uso de VetSur

La matriz original enumera doce flujos del sistema y detalla CU-03, CU-05 y CU-07. Esta revisión reúne flujos relacionados en siete casos base, mantiene RF-01 a RF-18 y añade tres casos para un total de diez. Los identificadores CU de esta revisión reemplazan las referencias del modelo anterior. Los casos de uso del negocio CUN-01 a CUN-06 conservan su propia numeración.

## CU-01 Acceder y administrar cuentas

**Actor.** Personal autenticado y, para gestión de usuarios, administrador.
**Entrada.** Cuenta activa para ingresar. Administrador autenticado para mantener cuentas.
**Flujo.** Ingresar usuario y contraseña, abrir el panel y cerrar sesión. En Usuarios, el administrador crea o edita cuenta, rol, contraseña y estado.
**Alternativa.** Mensaje genérico ante acceso fallido. El quinto fallo bloquea 15 minutos. Una baja o cambio de perfil invalida sesiones activas.
**Salida.** Sesión válida de acuerdo al rol o cuenta actualizada. RF-01, RF-18.

## CU-02 Gestionar propietarios

**Actor.** Recepcionista o administrador. Veterinario en consulta.
**Entrada.** Acceso autorizado. Para un alta, consentimiento del titular.
**Flujo.** Buscar por documento, nombre o celular y filtrar por distrito. Registrar o editar tipo y número de documento, nombres, contacto y dirección.
**Alternativa.** Documento duplicado, datos inválidos o falta de consentimiento. El formulario indica dónde corregir.
**Salida.** Propietario disponible para asociar mascotas. RF-02, RF-03.

## CU-03 Gestionar pacientes

**Actor.** Recepcionista y administrador para alta y edición. Todos los perfiles para búsqueda y estado.
**Entrada.** Propietario registrado y especie disponible para el alta.
**Flujo.** Completar la ficha, elegir raza de la especie y guardar. Buscar por paciente, historia, microchip o propietario y filtrar por especie y estado.
**Alternativa.** Rechazar chip duplicado, edad o peso inválidos, raza incompatible y duplicados del mismo titular. El estado Fallecido es irreversible y cancela los turnos futuros.
**Salida.** Historia HC correlativa y ficha actualizada. RF-04 a RF-07, RF-15.

## CU-04 Gestionar la agenda

**Actor.** Recepcionista y administrador. Veterinario consulta turnos y atiende mediante CU-05.
**Entrada.** Paciente activo, veterinario activo y turno futuro para programar.
**Flujo.** Consultar agenda por fecha, veterinario y estado. Elegir un turno libre de 30 minutos, guardar el motivo y confirmar, cancelar o marcar inasistencia según transición y hora.
**Alternativa.** Rechazar horas fuera del rango o cruces, otra cita del paciente ese día y cambios de estado sin transición válida.
**Salida.** Agenda actualizada y turno trazable. RF-08 a RF-11.

## CU-05 Registrar actividad clínica

**Actor.** Veterinario.
**Entrada.** Paciente no fallecido. Si hay cita, debe estar abierta, asignada al veterinario y ser del día de hoy o anterior.
**Flujo.** Registrar anamnesis, peso, temperatura, diagnóstico y tratamiento. Para una vacuna, completar nombre, fecha aplicada, lote y próxima dosis cuando corresponda.
**Alternativa.** Validar rangos y orden de fechas. Si la cita no cumple la condición, la operación completa se rechaza.
**Salida.** Atención o vacuna en la historia. Una atención actualiza el peso y cierra la cita vinculada en la misma transacción. RF-12, RF-13.

## CU-06 Consultar la historia clínica

**Actor.** Personal con sesión iniciada.
**Entrada.** Paciente registrado.
**Flujo.** Buscar al paciente en Historias clínicas y abrir su ficha. Revisar identificación, propietario, alertas, atenciones, vacunaciones, citas y evolución de peso.
**Alternativa.** La pantalla identifica secciones vacías. Si el paciente no existe, devuelve un mensaje de navegación.
**Salida.** Vista consolidada y ordenada de la historia. RF-14.

## CU-07 Consultar el panel y los reportes

**Actor.** Personal autenticado en panel y administrador en reportes.
**Entrada.** Sesión vigente. En reportes, un rango correcto y un criterio de agrupación.
**Flujo.** Consultar citas y actividad del día, pacientes activos y refuerzos próximos. En Reportes elegir fechas para obtener tasas de asistencia, inasistencia, cancelación, reprogramación y confirmación; rotación de pacientes y carga por veterinario; el diagrama de Gantt de un día; la distribución por estado, veterinario, especie, distrito, día o franja horaria; y la proyección de inasistencias y de predisposición estacional. Opcionalmente exportar las citas en CSV.
**Alternativa.** Informar períodos vacíos, fechas invertidas o criterios no válidos.
**Salida.** Indicadores diarios y recuento por grupo. RF-16, RF-17.

## CU-08 Reprogramar una cita

**Actor.** Recepcionista o administrador.
**Entrada.** Turno futuro programado o confirmado, con paciente activo.
**Flujo.** Abrir la cita, pulsar Reprogramar, seleccionar otro horario o veterinario y guardar. El turno original queda Reprogramado y el nuevo se crea con vínculo al anterior.
**Alternativa.** Si vence el turno, cambia de estado, se repite el horario o el nuevo bloque se ocupa, la operación se rechaza y se conserva el turno anterior.
**Salida.** Un turno anterior trazable y un nuevo turno Programado. RF-08 a RF-11.

## CU-09 Imprimir o guardar la ficha clínica

**Actor.** Administrador o veterinario.
**Entrada.** Paciente registrado y sesión autorizada.
**Flujo.** Abrir la historia, elegir Imprimir ficha y usar el diálogo del navegador para imprimir o guardar como PDF. La vista incluye alertas y antecedentes con el código HC.
**Alternativa.** Si el perfil carece de permiso, la ruta queda restringida. Cancelar el diálogo conserva el registro.
**Salida.** Ficha imprimible o PDF local generado por el navegador. Extensión de RF-14.

## CU-10 Dar seguimiento a refuerzos

**Actor.** Personal autenticado para consulta. Veterinario aplica el refuerzo.
**Entrada.** Dosis previa con próxima fecha. Para cerrar un pendiente, el paciente no debe estar fallecido.
**Flujo.** Buscar por mascota, código HC o vacuna y filtrar próximos, vencidos, pendientes o aplicados. El veterinario registra fecha y lote de la nueva dosis vinculada con la anterior.
**Alternativa.** Si la dosis ya se resolvió o la fecha es inválida, el sistema rechaza el registro.
**Salida.** Refuerzo aplicado, con vínculo único a la dosis anterior y próxima fecha opcional. Extensión de RF-13 y RF-16.
