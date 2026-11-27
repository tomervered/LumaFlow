import assert from 'node:assert/strict';
import {ApiClient} from '../src/wwwroot/core/api-client.js';
import {mergeHistory} from '../src/wwwroot/core/history-store.js';

let token='old',unauthorized=0,calls=[];
const json=(value,status=200)=>({ok:status<400,status,json:async()=>value});
let responses=[json({error:'expired'},401),json({token:'new'}),json({ok:true})];
const client=new ApiClient({getToken:()=>token,setToken:value=>token=value,onUnauthorized:()=>unauthorized++,isLocal:true,fetcher:async(url,options)=>{calls.push([url,options]);return responses.shift();}});
assert.deepEqual(await client.request('state'),{ok:true});
assert.equal(token,'new');assert.equal(calls.length,3);assert.equal(calls[2][1].headers.Authorization,'Bearer new');
responses=[json({error:'revoked'},401),json({token:'new'}),json({error:'revoked'},401)];
await assert.rejects(client.request('state'),/revoked/);assert.equal(unauthorized,1);
responses=[json({token:'phone'})];await client.claim('ticket');assert.equal(token,'phone');
responses=[json({error:'used'},400)];await assert.rejects(client.claim('ticket'),/used/);
responses=[json({ok:true})];await client.request('paired-devices/id',undefined,'DELETE');assert.equal(calls.at(-1)[1].method,'DELETE');
const previous=[{time:'2026-01-01T00:00:02Z',v:2},{time:'2026-01-01T00:00:01Z',v:1}];
const merged=mergeHistory(previous,[{time:'2026-01-01T00:00:02Z',v:3},{time:'2026-01-01T00:00:03Z',v:4}],2);
assert.deepEqual(merged.map(r=>r.v),[3,4]);assert.equal(previous[0].v,2);
console.log('PASS: bounded authentication retry, one-use pairing errors, HTTP method preservation, and immutable ordered history merge.');
