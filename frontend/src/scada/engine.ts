import type {Node,Edge} from '@xyflow/react';
import {backend,type Device,type DeviceType,type Command} from '../api/backend';
import {aiEngine,type Algorithm} from '../api/aiEngine';
import {frames,algorithms} from '../api/visionFrames';
export type Kind='sensor'|'ai'|'condition'|'actuator'|'display';
export type Operator='gt'|'gte'|'lt'|'lte'|'eq'|'ne';
export type Config={kind:Kind;deviceId:string;field:string;source:'read'|'simulate';algorithm:Algorithm;frame:string;confidence:number;operator:Operator;threshold:string;action:string;parameter:string;title:string;[key:string]:unknown};
export type FlowNode=Node<Config,'scada'>;
export type Flow={name:string;nodes:FlowNode[];edges:Edge[]};
export type Log={nodeId:string;state:'running'|'completed'|'skipped'|'error';message:string;value?:unknown;time:string};
export const kinds:Kind[]=['sensor','ai','condition','actuator','display'];
export const operators:Operator[]=['gt','gte','lt','lte','eq','ne'];
export const defaults=(kind:Kind):Config=>({kind,deviceId:'',field:'',source:'read',algorithm:'vehicle-detection',frame:'intersection',confidence:.55,operator:'gt',threshold:'25',action:'',parameter:'40',title:''});
export const node=(id:string,kind:Kind,x:number,y:number,config:Partial<Config>={}):FlowNode=>({id,type:'scada',position:{x,y},data:{...defaults(kind),...config}});
export const edge=(source:string,target:string,handle='out'):Edge=>({id:source+'-'+handle+'-'+target,source,target,sourceHandle:handle,targetHandle:'in',type:'smoothstep'});
export const templates:Record<string,Flow>={
 climate:{name:'Climate automation',nodes:[node('sensor','sensor',40,105,{deviceId:'sensor-home-climate',field:'temperature_c'}),node('rule','condition',290,105,{operator:'gte',threshold:'25'}),node('fan','actuator',550,30,{deviceId:'actuator-home-fan',action:'set_speed',parameter:'40'}),node('off','actuator',550,220,{deviceId:'actuator-home-fan',action:'stop'}),node('display','display',290,315,{title:'Temperature reading'})],edges:[edge('sensor','rule'),edge('rule','fan','true'),edge('rule','off','false'),edge('sensor','display')]},
 vision:{name:'Vehicle detection alert',nodes:[node('ai','ai',40,100),node('rule','condition',290,100,{operator:'gt',threshold:'0'}),node('alert','actuator',550,30,{deviceId:'actuator-home-buzzer',action:'beep'}),node('off','actuator',550,220,{deviceId:'actuator-home-buzzer',action:'stop'}),node('display','display',290,315,{title:'Detected vehicles'})],edges:[edge('ai','rule'),edge('rule','alert','true'),edge('rule','off','false'),edge('ai','display')]},
 blank:{name:'Untitled workflow',nodes:[],edges:[]}
};
export const copyFlow=(f:Flow):Flow=>JSON.parse(JSON.stringify(f));
export function params(c:Config):Record<string,unknown>{const v=Number(c.parameter);if(c.action==='set_speed'){if(!c.parameter.trim()||!Number.isFinite(v)||v<0||v>100)throw Error('Speed must be 0–100%.');return {speed_pct:v}}if(c.action==='move_to'){if(!c.parameter.trim()||!Number.isFinite(v)||v<0||v>180)throw Error('Position must be 0–180 degrees.');return {position_deg:v}}if(c.action==='set_color'){if(!/^#[0-9a-fA-F]{6}$/.test(c.parameter))throw Error('Color must be #RRGGBB.');return {color:c.parameter}}return {}}
export function allowedLink(s:Config,t:Config,handle:string|null|undefined){return (s.kind==='sensor'||s.kind==='ai')&&handle==='out'&&(t.kind==='condition'||t.kind==='display')||s.kind==='condition'&&(handle==='true'||handle==='false')&&(t.kind==='actuator'||t.kind==='display')||s.kind==='actuator'&&handle==='out'&&t.kind==='display'}
export function validate(f:Flow,devices:Device[],types:DeviceType[]):string[]{
 const errors:string[]=[];const by=new Map(f.nodes.map(n=>[n.id,n]));const typesBy=new Map(types.map(t=>[t.type_id,t]));
 if(!f.nodes.length)return ['Add nodes to start a workflow.'];if(f.nodes.length>50||f.edges.length>100)errors.push('Limit: 50 nodes and 100 connections.');
 if(by.size!==f.nodes.length)errors.push('Duplicate node IDs.');
 for(const e of f.edges){const s=by.get(e.source),t=by.get(e.target);if(!s||!t||!allowedLink(s.data,t.data,e.sourceHandle))errors.push('Invalid connection: '+e.source+' → '+e.target);}
 for(const n of f.nodes){const c=n.data;const incoming=f.edges.filter(e=>e.target===n.id);const outgoing=f.edges.filter(e=>e.source===n.id);const source=c.kind==='sensor'||c.kind==='ai';
 if(source?incoming.length!==0:incoming.length!==1)errors.push(n.id+': '+(source?'source cannot have an input':'requires exactly one input.'));
 if(c.kind!=='display'&&c.kind!=='actuator'&&!outgoing.length)errors.push(n.id+': connect an output.');
 if(c.kind==='sensor'||c.kind==='actuator'){const d=devices.find(d=>d.device_id===c.deviceId);const t=d&&typesBy.get(d.type_id);if(!d||t?.kind!==c.kind)errors.push(n.id+': select a registered '+c.kind+'.');else if(c.kind==='sensor'&&(!c.field||!(c.field in d.state)))errors.push(n.id+': select a sensor field.');else if(c.kind==='actuator'){if(!t.commands.includes(c.action))errors.push(n.id+': select a supported action.');else try{params(c)}catch(e){errors.push(n.id+': '+(e as Error).message)}}}
 if(c.kind==='ai'&&(!algorithms.some(a=>a.id===c.algorithm)||!frames[c.frame]||!Number.isFinite(c.confidence)||c.confidence<0||c.confidence>1))errors.push(n.id+': invalid AI configuration.');
 if(c.kind==='condition'&&(!operators.includes(c.operator)||!c.threshold.trim()||(['gt','gte','lt','lte'].includes(c.operator)&&!Number.isFinite(Number(c.threshold)))))errors.push(n.id+': invalid condition threshold.');
 }
 return errors;
}
export function compare(value:unknown,op:Operator,threshold:string){if(op==='eq'||op==='ne'){const match=String(value).toLowerCase()===threshold.trim().toLowerCase()||(typeof value==='number'&&Number(threshold)===value);return op==='eq'?match:!match}if(typeof value!=='number'||!Number.isFinite(value))throw Error('Numeric comparison requires numeric input.');const t=Number(threshold);return op==='gt'?value>t:op==='gte'?value>=t:op==='lt'?value<t:value<=t}
const wait=(ms:number)=>new Promise<void>(r=>setTimeout(r,ms));
const terminal=['completed','rejected','expired','failed','cancelled','timed_out'];
export async function runFlow(f:Flow,write:boolean,signal:AbortSignal,log:(entry:Log)=>void){
 const values=new Map<string,{value:unknown;branch?:boolean;skipped?:boolean}>();const by=new Map(f.nodes.map(n=>[n.id,n]));let remaining=[...f.nodes];const emit=(n:FlowNode,state:Log['state'],message:string,value?:unknown)=>log({nodeId:n.id,state,message,value,time:new Date().toISOString()});
 if(write&&f.nodes.some(n=>n.data.kind==='actuator')){const mqtt=await backend.mqtt();if(!mqtt.connected||!mqtt.device_simulator_connected)throw Error('MQTT virtual simulator is not connected. No commands sent.')}
 while(remaining.length){if(signal.aborted)throw Error('Execution stopped before next node.');const i=remaining.findIndex(n=>f.edges.filter(e=>e.target===n.id).every(e=>values.has(e.source)));if(i<0)throw Error('Unresolved graph or cycle.');const n=remaining.splice(i,1)[0];const c=n.data;const incoming=f.edges.find(e=>e.target===n.id);const prior=incoming?values.get(incoming.source):undefined;
 if(prior?.skipped||(incoming&&by.get(incoming.source)?.data.kind==='condition'&&incoming.sourceHandle!==String(prior?.branch))){values.set(n.id,{value:null,skipped:true});emit(n,'skipped','Branch not taken');continue}
 emit(n,'running','Executing '+c.kind);
 try{
 let value:unknown=prior?.value;let branch:boolean|undefined;
 if(c.kind==='sensor'){const reading=c.source==='simulate'?(await backend.simulate(c.deviceId)).readings:(await backend.device(c.deviceId)).state;value=reading[c.field];if(value===undefined||value===null)throw Error('Selected field missing from backend response.');emit(n,'completed','Sensor '+c.field+' = '+String(value),value)}
 else if(c.kind==='ai'){const result=await aiEngine.infer(c.algorithm,{...frames[c.frame],confidence_threshold:c.confidence});value=result.target_count;emit(n,'completed','B returned '+value+' simulated detections',value)}
 else if(c.kind==='condition'){branch=compare(value,c.operator,c.threshold);emit(n,'completed','Condition '+(branch?'TRUE':'FALSE')+' ('+String(value)+')',branch)}
 else if(c.kind==='actuator'){const p=params(c);if(!write){emit(n,'completed','Dry run: would send '+c.action,p);value={dryRun:true,action:c.action,parameters:p}}else{if(signal.aborted)throw Error('Stopped before sending command.');let ack:Command=await backend.command(c.deviceId,c.action,p);emit(n,'running','Command submitted: '+ack.command_id);for(let j=0;j<20&&!terminal.includes(ack.status);j++){await wait(500);ack=await backend.commandStatus(ack.command_id)}if(ack.status!=='completed')throw Error('Command '+ack.command_id+' '+ack.status+'; verify acknowledgment before retrying.');value=ack.state;emit(n,'completed','MQTT acknowledged: '+c.action,value)}}
 else emit(n,'completed',c.title||'Output value',value);
 values.set(n.id,{value,branch});
 }catch(e){emit(n,'error',(e as Error).message);throw e}
 }
}
