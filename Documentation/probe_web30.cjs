const vm = require('node:vm'), fs = require('node:fs'), assert = require('node:assert/strict');
const template = 'WebGLTemplates/AzureDreamsPWA/';
const read = path => fs.readFileSync('Assets/' + path, 'utf8');
const run = (path, ctx) => vm.runInNewContext(read(path), ctx);
const tick = () => new Promise(setImmediate);
const api = {}, ctx = {URL, ArrayBuffer, Blob, LibraryManager:{library:api},
    mergeInto:Object.assign, UTF8ToString:x=>x, HEAPU8:new Uint8Array(1024)};
for (const name of ['AzureHdBrotli','AzureGallery','MobileDevice']) run('Plugins/WebGL/'+name+'.jslib',ctx);

async function brotli() {
    const state = ctx.AzureHdBrotli = api.$AzureHdBrotli;
    const w = state.worker = {postMessage(){},terminate(){this.terminated=true}};
    state.getWorker = async()=>w;
    for (const size of [256,256,17]) {
        api.AzureHdBrotliStart('https://example.org/w',0,1,256);
        await tick();
        const job = state.job;
        w.onmessage({data:new Uint8Array(size).fill(42)});
        assert.equal(api.AzureHdBrotliTake(0,256),Number(size===256));
        assert.equal(ctx.HEAPU8[255],42);
        assert.equal(state.job,null);
        assert.equal(job.raw,null);
        assert.equal(w.onmessage,null);
        assert.equal(w.onerror,null);
    }
    api.AzureHdBrotliStart('https://example.org/w',0,1,256);
    await tick();
    api.AzureHdBrotliCancel();
    assert(w.terminated);
    assert.equal(w.onmessage,null);
    assert.equal(api.AzureHdBrotliStatus(),-1);
}

async function shell() {
    let release,dispatch,delivery,write;
    const gate = new Promise(r=>release=r);
    const scope = 'https://example.org/';
    const response = {ok:true,type:'basic',clone:()=>({})};
    const cache = {put:()=>gate,match:async()=>42};
    const s = {URL,self:{registration:{scope},addEventListener(name,fn){if(name==='fetch')dispatch=fn}},
        fetch:async()=>response,caches:{open:async()=>cache}};
    run(template+'ServiceWorker.js',s);
    const request = {method:'GET',url:scope+'index.html?v=2',headers:new Headers()};
    const send = ()=>dispatch({request,waitUntil(p){write=p},respondWith(p){delivery=p}});
    send();
    let ready=false;
    write.then(()=>ready=true);
    await tick();
    assert(!ready);
    let delivered;
    delivery.then(r=>delivered=r);
    await tick();
    assert.equal(delivered,response);
    release();
    await write;
    cache.put = async()=>{throw Error('quota')};
    send();
    await write;
    assert.equal(await delivery,response);
    s.fetch = async()=>{throw Error('offline')};
    send();
    await write;
    assert.equal(await delivery,42);
}

async function startup() {
    const original = async()=>true;
    const window = {fetch:original,ReadableStream,Response};
    const s = {window,URL,performance,navigator:{language:'pt'},document:{getElementById:()=>null,baseURI:'https://example.org/'}};
    run(template+'mobile-startup.js',s);
    const startup = window.AzureMobileStartup;
    const html = read(template+'index.html');
    const code = html.slice(html.indexOf('script.onerror ='),html.indexOf('document.body.appendChild(script)'));
    for (const fail of [false,true]) {
        startup.install({dataUrl:'data'});
        assert.notEqual(window.fetch,original);
        const script={};
        vm.runInNewContext(code,{script,AzureMobileStartup:startup,canvas:{},config:{},alert(){},
            createUnityInstance:async()=>{if(fail) throw Error('loader')}});
        await script.onload();
        assert.equal(window.fetch,original);
    }
    startup.install({});
    const other = window.fetch = ()=>1;
    startup.finish();
    assert.equal(window.fetch,other);
}

async function mobile() {
    let now=0,requests=0;
    const events={};
    ctx.window={};
    ctx.performance={now:()=>now};
    ctx.document={visibilityState:'visible',addEventListener(k,v){events[k]=v}};
    ctx.navigator={wakeLock:{request:async()=>{requests++;throw Error('denied')}}};
    api.Azure_KeepScreenOn();
    await tick();
    events.pointerup({});
    await tick();
    events.touchend({});
    assert.equal(requests,2);
    now=30001;
    events.keydown({});
    await tick();
    assert.equal(requests,3);
    events.visibilitychange();
    await tick();
    assert.equal(requests,4);
    let blob;
    ctx.URL={createObjectURL(b){blob=b}};
    ctx.setTimeout=()=>{};
    ctx.document={body:{appendChild(){}},createElement:()=>({click(){},remove(){}})};
    for (const Memory of [ArrayBuffer,SharedArrayBuffer]) {
        ctx.HEAPU8=new Uint8Array(new Memory(6));
        ctx.HEAPU8.set([9,1,2,3,4,9]);
        api.AzureDownloadGallery(1,4,'image');
        ctx.HEAPU8.fill(0);
        assert.deepEqual([...new Uint8Array(await blob.arrayBuffer())],[1,2,3,4]);
    }
}
(async()=>{
    for (const test of [brotli,shell,startup,mobile]) {
        await test();
        console.log(test.name,'OK');
    }
})().catch(e=>{console.error(e);process.exitCode=1});
