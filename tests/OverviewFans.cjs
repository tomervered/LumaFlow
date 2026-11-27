// Exercise the actual UI handlers with simulated state; never connects to hardware.
const vm=require('node:vm'),fs=require('node:fs'),assert=require('node:assert/strict');
const nodes=new Map(),handlers={},commands=[];
const node=id=>{if(!nodes.has(id))nodes.set(id,{value:'',disabled:false,textContent:'',innerHTML:'',addEventListener:(kind,fn)=>handlers[kind]=fn});return nodes.get(id);};
const fans=[0,1].map(i=>({id:`/board/control/${i}`,name:`Fan ${i}`,hardware:'Fixture',role:i?'case':'cpu',connected:true,feedbackConfirmed:true,rpm:1000,rpmSensor:`/board/fan/${i}`,minimum:i?0:15,maximum:100,value:40,rule:null}));
const saved={source:'cpu',minimum:40,critical:90,points:[{temperature:30,speed:40},{temperature:80,speed:100}]};
const state={updated:new Date().toISOString(),isAdmin:true,fans,sensors:fans.map(f=>({id:f.rpmSensor,type:'Fan',value:1000,max:1000})),presets:{[fans[1].id]:saved}};
const context=vm.createContext({state,$:node,document:{activeElement:null},escapeHtml:String,presets:{balanced:[[30,40],[85,100]]},toast:()=>{},refresh:async()=>{},api:async(path,body)=>{commands.push({path,body});if(path==='fan')fans.find(f=>f.id===body.id).rule=body.rule.mode==='auto'?null:body.rule;}});
vm.runInContext(fs.readFileSync(require('node:path').join(__dirname,'../src/wwwroot/overview-fans.js'),'utf8'),context);
const run=code=>vm.runInContext(code,context);
const change=(id,value)=>handlers.change({target:{id,value}});
const apply=()=>handlers.click({target:{closest:()=>({id:'quick-fan-apply',disabled:false})}});
(async()=>{
 run('renderOverviewFans()');
 change('quick-fan-mode','rpm');
 assert.equal(commands.length,0,'Choosing RPM must not write hardware');
 await apply();assert.equal(commands.at(-1).body.rule.mode,'rpm');assert.equal(commands.at(-1).body.rule.minimum,15);assert.ok(commands.at(-1).body.rule.targetRpm>=200);assert.equal(node('#quick-fan-target').min,200);
 change('overview-fan-select',fans[1].id);change('quick-fan-mode','curve');
 assert.equal(commands.length,1,'Selecting a fan or curve must not write hardware');
 await apply();assert.equal(commands.at(-1).body.rule.mode,'curve');assert.equal(commands.at(-1).body.id,fans[1].id);assert.deepEqual(commands.at(-1).body.rule.points,saved.points);assert.equal(commands.at(-1).body.rule.source,'cpu');
 change('quick-fan-mode','rpm');assert.equal(node('#quick-fan-target').min,0);
 handlers.input({target:{id:'quick-fan-target',value:'0'}});await apply();assert.equal(commands.at(-1).body.rule.targetRpm,0);assert.equal(commands.at(-1).body.rule.minimum,0,'Explicit case-fan stop removes the saved higher minimum');
 run('renderOverviewFans()');assert.equal(node('#quick-fan-target').value,0,'Zero target survives refresh');
 change('overview-fan-select',fans[0].id);assert.equal(node('#quick-fan-mode').value,'rpm','Each fan retains its own applied mode');
 change('quick-fan-mode','auto');await apply();assert.equal(commands.at(-1).body.rule.mode,'auto');
 change('quick-fan-mode','curve');await apply();assert.equal(commands.at(-1).body.rule.points.length,2,'Unsaved fan gets Balanced points');
 console.log('PASS: Overview RPM, saved/default curves, firmware restore, per-fan modes and explicit Apply. No real hardware was written.');
})().catch(error=>{console.error(error);process.exitCode=1;});
