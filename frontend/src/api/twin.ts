import {request,post} from './client';
export type Param={type:string;minimum?:number;maximum?:number;enum?:unknown[];maxLength?:number};
export type TwinAction={name:string;description:string;parameters:{type:string;properties:Record<string,Param>;required?:string[]}};
export type TwinDevice={device_id:string;kind:string;name:string;location?:string;description?:string;online:boolean;state:Record<string,unknown>;telemetry:Record<string,unknown>;last_seen_seconds:number|null;actions:TwinAction[]};
export type TwinCamera={device_id:string;frame_id:string;image_ref:string;width:number;height:number;fresh:boolean;[key:string]:unknown};
export type TwinScene={scenario_id:string;broker_connected:boolean;online:boolean;devices:TwinDevice[];cameras:TwinCamera[];mode:string};
export type TwinAck={command_id:string;status:string;message?:string;acks?:string[]};
const base=(import.meta.env.VITE_TWIN_URL||'/twin-bridge').replace(/\/$/,'');
export const twinApi={scene:(id:string)=>request<TwinScene>(base,'/scenes/'+encodeURIComponent(id)),command:(scene:string,device_id:string,action:string,parameters:Record<string,unknown>)=>post<TwinAck>(base,'/scenes/'+encodeURIComponent(scene)+'/commands',{device_id,action,parameters}),ack:(id:string)=>request<TwinAck>(base,'/commands/'+encodeURIComponent(id))};
