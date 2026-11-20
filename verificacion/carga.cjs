const {request}=require("playwright");
const assert=require("node:assert/strict");
const address=process.env.VETSUR_QA_URL || "http://127.0.0.1:5191";
const paths=["/","/pacientes","/agenda","/historias/3","/vacunas","/reportes"];
(async()=>{
    const clients=await Promise.all(Array.from({length:20},()=>request.newContext({baseURL:address})));
    try{
        for(const client of clients){
            const login=await client.get("/acceso");
            const match=(await login.text()).match(/name="__RequestVerificationToken"[^>]+value="([^"]+)"/);
            assert.ok(match);
            const signed=await client.post("/acceso",{form:{Usuario:"admin",Clave:"VetSurDemo!2026",__RequestVerificationToken:match[1]},maxRedirects:0});
            assert.equal(signed.status(),302);
        }
        for(const path of paths){
            const times=await Promise.all(clients.map(async c=>{
                const start=performance.now();
                const res=await c.get(path,{maxRedirects:0});
                assert.equal(res.status(),200);
                await res.body();
                return performance.now()-start;
            }));
            times.sort((a,b)=>a-b);
            console.log(path,"n="+times.length,"p95="+Math.round(times[18])+"ms","máx="+Math.round(times[19])+"ms");
            assert.ok(times.every(t=>t<2000), path);
        }
    }finally{await Promise.all(clients.map(c=>c.dispose()));}
})().catch(e=>{console.error(e);process.exitCode=1;});
