/*azure-keep*/(function(m){var stamp="00000000000000000000000000000000",name="AzureDreams-"+stamp,plain=m.cachedFetch,opened=null;
if(/^0+$/.test(stamp)||typeof caches==="undefined"||!m.readBodyWithProgress)return;
function key(address){try{var u=new URL(address,location.href)}catch(e){return null}
if(!/(^|\.)(struckd\.com|play\.unity\.com)$/.test(u.hostname))return null;
var p=u.pathname,i=p.search(/\/(streaming|StreamingAssets)\//);
if(i>=0)return"https://azure-dreams.invalid/s"+p.slice(p.indexOf("/",i+1));
return address===m.dataUrl||address===m.codeUrl?"https://azure-dreams.invalid/p"+p.slice(p.lastIndexOf("/")):null}
function store(){return opened||(opened=caches.keys().then(function(all){return Promise.all(all.map(function(n){return n.indexOf("AzureDreams-")===0&&n!==name?caches.delete(n):0}))}).then(function(){return caches.open(name)}))}
m.cachedFetch=function(url,init){var self=this,args=arguments,o=init||{},range=false;
if(o.headers)new Headers(o.headers).forEach(function(v,n){if(n.toLowerCase()==="range")range=true});
var id=typeof url!=="string"||range||o.method&&o.method!=="GET"?null:key(url);
if(!id)return plain.apply(self,args);
return store().then(function(c){return c.match(id,{ignoreVary:true}).then(function(hit){return{c:c,hit:hit}})}).catch(function(){return{}}).then(function(x){
if(x.hit)return m.readBodyWithProgress(x.hit,o.onProgress,o.enableStreamingDownload);
return fetch(url,o).then(function(r){if(x.c&&r.status===200)x.c.put(id,r.clone()).catch(function(){});
return m.readBodyWithProgress(r,o.onProgress,o.enableStreamingDownload)})})}})(M);
