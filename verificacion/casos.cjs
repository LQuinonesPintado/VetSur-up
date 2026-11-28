const { chromium } = require("playwright");
const assert = require("node:assert/strict");
const path = require("node:path");

const baseURL = process.env.VETSUR_QA_URL || "http://127.0.0.1:5191";
const sample = path.join(__dirname, "capturas");
const password = "VetSurDemo!2026";
const lima = new Date(Date.now() - 5 * 3600 * 1000);
const iso = days => new Date(lima.getTime() + days * 86400000).toISOString().slice(0, 10);
const day = iso(3);
const expect = async (locator, message) => {
    await locator.first().waitFor({ state: "visible", timeout: 7000 });
    if (message) assert.match(await locator.first().innerText(), message);
};
const open = (p, url) => p.goto(baseURL + url, { waitUntil: "networkidle" });
const press = async (p, element) => {
    await element.click();
    await p.waitForLoadState("networkidle");
};
const selectLabel = async (p, selector, partial) => {
    const options = await p.locator(selector + " option").evaluateAll(os => os.map(o => ({ value:o.value, label:o.textContent })));
    const match = options.find(o => o.label.includes(partial));
    assert.ok(match, "Falta opción " + partial + " en " + selector);
    await p.locator(selector).selectOption(match.value);
    return match.value;
};
const token = p => p.locator('input[name="__RequestVerificationToken"]').last().inputValue();
const post = async (ctx, p, pathname, data) => ctx.request.post(baseURL + pathname, {
    form: { ...data, __RequestVerificationToken: await token(p) }, maxRedirects: 0
});
async function login(p, user, pass = password) {
    await open(p, "/acceso");
    await p.locator("#Usuario").fill(user);
    await p.locator("#Clave").fill(pass);
    await press(p, p.getByRole("button", { name: "Ingresar" }));
}

(async () => {
    const browser = await chromium.launch({
        ...(process.env.VETSUR_CHROME ? { executablePath: process.env.VETSUR_CHROME } : {}),
        headless: true
    });
    const admin = await browser.newContext({ viewport:{width:1440,height:900}, locale:"es-PE" });
    const reception = await browser.newContext({ locale:"es-PE" });
    const clinic = await browser.newContext({ viewport:{width:1440,height:900}, locale:"es-PE" });
    const a = await admin.newPage();
    const r = await reception.newPage();
    const v = await clinic.newPage();
    const errors = [];
    for (const p of [a,r,v]) {
        p.on("pageerror", e => errors.push(e.message));
        p.on("console", e => {
            if (e.type() === "error" && !e.text().includes("Failed to load resource") && !e.text().includes("favicon"))
                errors.push({path: p.url(), source:e.location(), error:e.text()});
        });
    }
    try {
        const salud = await admin.request.get(baseURL + "/salud");
        assert.equal(salud.status(), 200);
        assert.deepEqual(await salud.json(), { estado: "disponible" });
        await open(a, "/");
        assert.match(a.url(), /acceso/i);
        await a.screenshot({ path:path.join(sample,"01-acceso.png"), caret:"initial" });
        await login(a,"admin");
        await expect(a.getByRole("heading", { name:"Panel diario" }));
        await a.screenshot({ path:path.join(sample,"02-panel.png"), caret:"initial" });
        await open(a,"/agenda");
        await expect(a.getByRole("heading", { name:"Cronograma de atención" }));
        await expect(a.getByText("Rocky", { exact:true }));
        await a.screenshot({ path:path.join(sample,"03-agenda.png"), caret:"initial" });
        await open(a,"/historias/3/atencion");
        await expect(a.getByRole("heading", { name:"Acceso restringido" }));
        assert.match(a.url(), /restringido/);
        const antiforgery = await admin.request.post(baseURL + "/agenda/guardar", { form:{ Motivo:"sin ficha" }, maxRedirects:0 });
        assert.equal(antiforgery.status(),400);
        await open(a,"/usuarios/formulario");
        await a.locator("#Nombre").fill("Persona de prueba");
        await a.locator("#NombreUsuario").fill("qa.recepcion");
        await a.locator("#Clave").fill("Recepcion-QA!2026");
        await press(a,a.getByRole("button",{name:"Guardar cuenta"}));
        await expect(a.getByText("Cuenta actualizada."));
        await login(r,"qa.recepcion","Recepcion-QA!2026");
        await expect(r.getByRole("heading",{name:"Panel diario"}));
        await open(r,"/reportes");
        await expect(r.getByRole("heading",{name:"Acceso restringido"}));
        console.log("CU-01 acceso, creación de cuenta, antifalsificación y permisos");

        await open(r,"/propietarios/formulario");
        await r.locator("#NumeroDocumento").fill("700");
        await r.locator("#Nombre").fill("María Ávalos QA");
        await r.locator("#Celular").fill("900100100");
        await r.locator("#Direccion").fill("Dirección ficticia QA");
        await r.locator("#Distrito").selectOption("Chorrillos");
        await r.locator("#Consentimiento").check();
        await press(r,r.getByRole("button",{name:"Guardar propietario"}));
        await expect(r.locator('[data-valmsg-for="NumeroDocumento"]'),/8 dígitos/);
        await r.locator("#NumeroDocumento").fill("00008278");
        await press(r,r.getByRole("button",{name:"Guardar propietario"}));
        await expect(r.getByText("Propietario registrado.",{exact:false}));
        await open(r,"/propietarios?q=avAlos");
        await expect(r.getByText("María Ávalos QA"));
        await r.getByRole("link",{name:"María Ávalos QA",exact:true}).click();
        const propietarioUrl = new URL(r.url()).pathname;
        await r.getByRole("link",{name:"Editar propietario"}).click();
        await r.locator("#Celular").fill("900100101");
        await press(r,r.getByRole("button",{name:"Guardar propietario"}));
        await expect(r.getByText("900100101",{exact:true}));
        await open(r,"/propietarios/formulario");
        const dup = await post(reception,r,"/propietarios/guardar",{ TipoDocumento:"1", NumeroDocumento:"00008278",
            Nombre:"Duplicada QA", Celular:"900100102", Direccion:"Prueba", Distrito:"Chorrillos", Consentimiento:"true" });
        assert.equal(dup.status(),200);
        assert.match(await dup.text(), /Ya existe un propietario/);
        console.log("CU-02 validación, consentimiento, unicidad, edición y búsqueda sin tilde");

        await open(r,propietarioUrl);
        await r.getByRole("link",{name:"Registrar mascota"}).click();
        await r.locator("#Nombre").fill("Lúa QA");
        assert.equal(await r.getByLabel("Propietario",{exact:true}).inputValue(),"María Ávalos QA");
        await selectLabel(r,"#EspecieId","Canino");
        const razas = await r.locator("#RazaId option").evaluateAll(os => os.filter(o => !o.hidden && o.value).map(o => o.textContent));
        assert.ok(razas.includes("Labrador") && !razas.includes("Siamés"));
        await selectLabel(r,"#RazaId","Labrador");
        await r.locator("#PesoKg").fill("12.25");
        await r.locator("#Microchip").fill("123456789012345");
        await r.locator("#Alergias").fill("Alerta ficticia QA");
        await press(r,r.getByRole("button",{name:"Guardar mascota"}));
        await r.getByRole("row",{name:/Lúa QA/}).getByRole("link",{name:"Historia clínica"}).click();
        await expect(r.getByRole("heading",{name:"Lúa QA",exact:true}));
        const id = +new URL(r.url()).pathname.split("/").pop();
        const hc = await r.locator(".identity .pill.info").innerText();
        assert.match(hc,/^HC-\d{6}$/);
        await open(r,"/historias?q=lua");
        await expect(r.getByText("Lúa QA",{exact:true}));
        console.log("CU-03 alta, catálogo de razas, código automático y búsqueda de paciente");

        await open(r,"/agenda/formulario");
        await selectLabel(r,"#PacienteId","Lúa QA");
        const vet = await selectLabel(r,"#VeterinarioId","Renzo Mendoza");
        await r.locator("#Fecha").fill(day);
        await r.waitForFunction(() => [...document.querySelector('#Hora').options].some(o => o.value === "08:00"));
        await r.locator("#Hora").selectOption("08:00");
        await r.locator("#Motivo").fill("Control QA");
        await press(r,r.getByRole("button",{name:"Guardar cita"}));
        await expect(r.getByText("Cita programada."));
        const first = +new URL(r.url()).searchParams.get("seleccion");
        assert.ok(first > 0);
        await press(r,r.getByRole("button",{name:"Confirmar",exact:true}));
        await expect(r.locator(".pill.confirmada"), /Confirmada/);
        await open(r,"/agenda/formulario");
        const clash = await post(reception,r,"/agenda/guardar",{ PacienteId:"1", VeterinarioId:vet, Fecha:day, Hora:"08:00", Motivo:"Cruce QA" });
        assert.equal(clash.status(),200);
        assert.match(await clash.text(), /horario ya est/);
        const patientClash = await post(reception,r,"/agenda/guardar",{ PacienteId:id, VeterinarioId:vet, Fecha:day, Hora:"08:30", Motivo:"Turno duplicado" });
        assert.equal(patientClash.status(),200);
        assert.match(await patientClash.text(), /ya tiene una cita ese d/);
        const race = await Promise.all(["1","2"].map(pid => post(reception,r,"/agenda/guardar",
            { PacienteId:pid, VeterinarioId:vet, Fecha:day, Hora:"10:00", Motivo:"Prueba de carrera" })));
        assert.deepEqual(race.map(s=>s.status()).sort(),[200,302]);
        console.log("CU-04 horario, confirmación, solapamiento, doble cita y concurrencia");

        await open(r,"/agenda/"+first+"/reprogramar");
        await r.locator("#Hora").selectOption("09:00");
        await press(r,r.getByRole("button",{name:"Guardar nuevo turno"}));
        await expect(r.getByText("Cita reprogramada.",{exact:false}));
        const replacement = +new URL(r.url()).searchParams.get("seleccion");
        assert.notEqual(replacement,first);
        await expect(r.getByText("Este turno procede de una reprogramación."));
        await open(r,"/historias/"+id);
        await expect(r.getByText("Reprogramada",{exact:true}));
        await expect(r.getByText("Programada",{exact:true}));
        await r.locator('select[name="destino"]').selectOption("Fallecido");
        r.once("dialog", d=>d.accept());
        await press(r,r.getByRole("button",{name:"Actualizar estado"}));
        await expect(r.getByText("Cancelada",{exact:true}));
        await expect(r.getByText("Fallecido",{exact:true}));
        console.log("CU-08 reprogramación con trazabilidad y CU-03 cancelación por fallecimiento");

        await login(v,"veterinario");
        await open(v,"/historias/3");
        await expect(v.getByRole("heading",{name:"Toby",exact:true}));
        await expect(v.getByText("Alerta clínica",{exact:true}));
        await v.screenshot({ path:path.join(sample,"04-historia.png"),fullPage:true,caret:"initial" });
        await open(v,"/agenda?seleccion=3");
        const atender = v.getByRole("link",{name:"Atender",exact:true});
        await expect(atender);
        await atender.click();
        await v.locator("#Anamnesis").fill("Anamnesis sintética QA.");
        await v.locator("#Diagnostico").fill("Diagnóstico de control QA");
        await v.locator("#Tratamiento").fill("Registro sintético QA.");
        await v.locator("#PesoKg").fill("13.91");
        await v.locator("#Temperatura").fill("38.7");
        await press(v,v.getByRole("button",{name:"Guardar atención"}));
        await expect(v.getByText("Atención guardada en la historia clínica."));
        await expect(v.getByRole("heading",{name:"Diagnóstico de control QA"}));
        await expect(v.getByText("Atendida",{exact:true}));
        await expect(v.getByText("13.91 kg",{exact:true}));
        await open(v,"/vacunas/3/formulario");
        await v.locator("#Nombre").fill("Vacuna sintética QA");
        await v.locator("#Lote").fill("QA-011");
        await v.locator("#ProximaDosis").fill(iso(5));
        await press(v,v.getByRole("button",{name:"Guardar vacuna"}));
        await expect(v.getByText("Vacuna guardada."));
        await expect(v.getByText("Vacuna sintética QA",{exact:true}));
        console.log("CU-05 atención transaccional y vacunación. CU-06 historia y evolución");

        await open(v,"/historias/3/ficha");
        await expect(v.getByRole("heading",{name:"Ficha clínica de Toby"}));
        await expect(v.getByText("Diagnóstico: Diagnóstico de control QA"));
        await v.emulateMedia({media:"print"});
        await v.pdf({ path:path.join(sample,"ficha-demo.pdf"), printBackground:true, preferCSSPageSize:true });
        await v.emulateMedia({media:"screen"});
        await open(r,"/historias/3/ficha");
        await expect(r.getByRole("heading",{name:"Acceso restringido"}));
        console.log("CU-09 ficha impresa a PDF y permiso de exportación");

        await open(v,"/vacunas?estado=Vencidos");
        const ref = v.getByRole("row",{name:/Toby/}).getByRole("link",{name:"Registrar refuerzo"});
        await expect(ref);
        await ref.click();
        await expect(v.getByRole("heading",{name:"Registrar refuerzo"}));
        await v.locator("#Lote").fill("QA-REF-7");
        await press(v,v.getByRole("button",{name:"Guardar refuerzo"}));
        await expect(v.getByText("Refuerzo registrado y pendiente resuelto."));
        await open(v,"/vacunas?estado=Aplicados");
        await expect(v.getByRole("row",{name:/Toby/}));
        await open(v,"/vacunas?estado=Vencidos");
        await expect(v.getByText("No hay refuerzos con estos filtros."));
        console.log("CU-10 filtro vencidos, cierre enlazado y lista de aplicaciones");

        for(const group of ["Estado","Especie","Distrito","Veterinario"]){
            await open(a,"/reportes?desde="+iso(0)+"&hasta="+day+"&agrupar="+group);
            await expect(a.getByRole("heading",{name:"Reportes de gestión"}));
            await expect(a.getByRole("columnheader",{name:group,exact:true}).last());
            await expect(a.getByText("Total",{exact:true}));
        }
        await open(a,"/");
        await expect(a.getByRole("heading",{name:"Próximos refuerzos"}));
        await expect(a.getByText("Vacuna sintética QA",{exact:true}));
        console.log("CU-07 cuatro agrupaciones en reportes e indicadores del panel");

        await open(a,"/usuarios");
        const editQA = a.getByRole("row", { name:/qa\.recepcion/ }).getByRole("link",{name:"Editar cuenta"});
        await editQA.click();
        await a.locator("#Activo").uncheck();
        await press(a,a.getByRole("button",{name:"Guardar cuenta"}));
        await expect(a.getByText("Cuenta actualizada."));
        await open(r,"/propietarios");
        await expect(r.getByRole("heading",{name:"VetSur",exact:true}));
        const lock = await browser.newContext();
        const l = await lock.newPage();
        for(let i=0; i<5; i++) {
            await login(l,"veterinaria","clave-falsa");
            await expect(l.getByText("No se pudo iniciar sesión.",{exact:false}));
        }
        await login(l,"veterinaria");
        await expect(l.getByText("No se pudo iniciar sesión.",{exact:false}));
        await press(a,a.getByRole("button",{name:"Cerrar sesión"}));
        assert.match(a.url(),/acceso/);
        console.log("CU-01 revocación por baja, quinto intento y cierre de sesión");

        const mobile = await browser.newContext({viewport:{width:390,height:844},isMobile:true,hasTouch:true});
        const m = await mobile.newPage();
        await login(m,"admin");
        await open(m,"/agenda");
        await expect(m.getByRole("heading",{name:"Agenda de citas",exact:true}));
        assert.ok(await m.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
        await m.screenshot({path:path.join(sample,"05-movil.png"),fullPage:true,caret:"initial"});
        await m.getByRole("button",{name:"Abrir menú"}).click();
        await expect(m.getByRole("link",{name:"Historias clínicas"}));
        assert.deepEqual(errors,[]);
        console.log("Vista móvil y consola JavaScript verificadas");
    } catch(error) {
        for(const [key,p] of Object.entries({admin:a,recepcion:r,veterinario:v})) {
            console.error(key,p.url(),(await p.locator("body").innerText()).slice(0,1200));
        }
        console.error(error);
        process.exitCode = 1;
    } finally { await browser.close(); }
})();
