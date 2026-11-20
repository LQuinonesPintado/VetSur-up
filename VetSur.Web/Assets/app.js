"use strict";

const menu = document.querySelector("[data-menu]");
const sidebar = document.querySelector("#menu-lateral");
if (menu && sidebar) {
    function toggleMenu(open) {
        sidebar.classList.toggle("is-open", open);
        menu.setAttribute("aria-expanded", String(open));
        menu.setAttribute("aria-label", open ? "Cerrar menú" : "Abrir menú");
    }
    menu.addEventListener("click", () => toggleMenu(menu.getAttribute("aria-expanded") !== "true"));
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && menu.getAttribute("aria-expanded") === "true") {
            toggleMenu(false);
            menu.focus();
        }
    });
}

const button = document.querySelector("[data-password]");
const clave = document.querySelector("#Clave");
if (button && clave) {
    button.addEventListener("click", () => {
        const ver = clave.type === "password";
        clave.type = ver ? "text" : "password";
        button.setAttribute("aria-pressed", String(ver));
        button.setAttribute("aria-label", ver ? "Ocultar contraseña" : "Mostrar contraseña");
    });
}

const especie = document.querySelector("[data-species]");
const raza = document.querySelector("[data-breed]");
if (especie && raza) {
    function filtrarRazas() {
        for (const opcion of raza.options) {
            opcion.hidden = !!opcion.value && opcion.dataset.speciesId !== especie.value;
            opcion.disabled = opcion.hidden;
            if (opcion.selected && opcion.disabled) raza.value = "";
        }
    }
    especie.addEventListener("change", filtrarRazas);
    filtrarRazas();
}

const agenda = document.querySelector("[data-appointment]");
if (agenda) {
    const vet = agenda.elements.namedItem("VeterinarioId");
    const fecha = agenda.elements.namedItem("Fecha");
    const hora = agenda.elements.namedItem("Hora");
    const anterior = agenda.elements.namedItem("CitaAnteriorId");
    const feedback = agenda.querySelector("#slot-feedback");
    let solicitud;
    async function consultarHorarios() {
        solicitud?.abort();
        hora.replaceChildren(new Option("Selecciona el turno", ""));
        if (!vet.value || !fecha.value) {
            feedback.textContent = "Selecciona el veterinario y la fecha.";
            return;
        }
        solicitud = new AbortController();
        feedback.textContent = "Consultando horarios…";
        const query = new URLSearchParams({ veterinario: vet.value, fecha: fecha.value });
        if (anterior.value) query.set("anterior", anterior.value);
        try {
            const respuesta = await fetch("/agenda/horarios?" + query, { signal: solicitud.signal });
            if (!respuesta.ok || respuesta.redirected) throw new Error("Horarios no disponibles.");
            const datos = await respuesta.json();
            for (const slot of datos) hora.add(new Option(slot, slot));
            feedback.textContent = datos.length ? datos.length + " turnos disponibles." : "No quedan horarios libres para esta fecha.";
        } catch (error) {
            if (error.name !== "AbortError") feedback.textContent = "No se pudo consultar. Cambia la fecha o vuelve a iniciar sesión.";
        }
    }
    vet.addEventListener("change", consultarHorarios);
    fecha.addEventListener("change", consultarHorarios);
}

for (const button of document.querySelectorAll("[data-confirm]")) {
    button.addEventListener("click", event => {
        if (!window.confirm(button.dataset.confirm)) event.preventDefault();
    });
}
const status = document.querySelector("[data-confirm-state]");
if (status) {
    status.form.addEventListener("submit", event => {
        if (status.form.elements.destino.value === "Fallecido" &&
            !window.confirm("El estado Fallecido es definitivo y cancela las citas futuras. ¿Continuar?")) event.preventDefault();
    });
}
document.querySelector("[data-print]")?.addEventListener("click", () => window.print());
