import {backendBase,request,post} from './client';
export interface Device {device_id:string;type_id:string;scenario_id:string;name:string;state:Record<string,unknown>}
export interface DeviceType {type_id:string;kind:'sensor'|'actuator';display_name:string;unit:string;commands:string[]}
export interface Protocol {protocol_id:string;display_name:string;frequency_band:string;topologies:string[];typical_range_m:number[];simulated:boolean}
export interface Resource {resource_id:string;kind:string;display_name:string;enabled:boolean;execution_mode?:string;algorithm_name?:string;camera_id?:string;owner?:string;capabilities?:string[];source_type?:string;limits?:{max_concurrency:number;timeout_seconds:number}}
export interface MqttStatus {enabled:boolean;connected:boolean;device_simulator_connected:boolean;host:string;port:number;topic_root:string}
export interface NetworkNode {node_id:string;node_kind:'gateway'|'virtual_device';scenario_id:string;device_type?:string;protocol_id:string;ieee_address:string;simulation:boolean}
export interface NetworkLink {link_id:string;source:string;target:string;protocol_id:string;topology:string;status:string}
export interface Topology {schema_version:string;scenario_id:string;topology:string;simulation:boolean;nodes:NetworkNode[];links:NetworkLink[]}
export interface NetworkPacket {packet_id:string;device_id:string;protocol_id:string;ieee_address:string;direction:'device_to_gateway'|'gateway_to_device';latency_ms:number;rssi_dbm:number;delivery:string;occurred_at:string}
export interface NetworkStep {schema_version:string;scenario_id:string;simulation:boolean;packet_count:number;packets:NetworkPacket[]}
export interface Command {command_id:string;status:string;device_id:string;topic?:string;state?:Record<string,unknown>;error?:{code:string;message:string};occurred_at?:string}
export interface Telemetry {event_id:string;device_id:string;scenario_id:string;occurred_at:string;simulation:boolean;readings:Record<string,unknown>;quality:string;mqtt:{published:boolean;topic:string}}
export type TaskState='queued'|'running'|'succeeded'|'failed'|'cancelled'|'timed_out';
export interface TaskSnapshot {task_id:string;resource_id:string;algorithm_name:string;camera_id:string|null;scenario_id:string|null;state:TaskState;created_at:string;started_at:string|null;finished_at:string|null;execution_mode:string;result:unknown}
export interface TaskEvent {event_id:string;task_id:string;occurred_at:string;event:string;state:TaskState;progress?:number}
export interface TaskRequest {algorithm_name?:string;camera_id?:string;resource_id?:string;scenario_id?:string;input?:Record<string,unknown>;priority?:number}
export const backend={
 health:()=>request<{status:string}>(backendBase,'/health/ready'),
 devices:()=>request<{items:Device[];count:number}>(backendBase,'/api/v1/devices'),
 deviceTypes:()=>request<{items:DeviceType[];count:number}>(backendBase,'/api/v1/devices/types'),
 device:(id:string)=>request<Device>(backendBase,'/api/v1/devices/'+encodeURIComponent(id)),
 simulate:(id:string)=>post<Telemetry>(backendBase,'/api/v1/devices/'+encodeURIComponent(id)+'/simulate'),
 command:(id:string,action:string,parameters:Record<string,unknown>={})=>post<Command>(backendBase,'/api/v1/devices/'+encodeURIComponent(id)+'/commands',{action,parameters}),
 commandStatus:(id:string)=>request<Command>(backendBase,'/api/v1/devices/commands/'+encodeURIComponent(id)),
 protocols:()=>request<{items:Protocol[]}>(backendBase,'/api/v1/networks/protocols'),
 topology:(scenario:string)=>request<Topology>(backendBase,'/api/v1/networks/'+encodeURIComponent(scenario)+'/topology'),
 networkStep:(scenario:string)=>post<NetworkStep>(backendBase,'/api/v1/networks/'+encodeURIComponent(scenario)+'/simulate'),
 resources:()=>request<{items:Resource[]}>(backendBase,'/api/v1/resources'),
 mqtt:()=>request<MqttStatus>(backendBase,'/api/v1/mqtt/status'),
 createTask:(algorithm_name:string,camera_id:string,scenario_id:string)=>post<{task_id:string;state:string;events_url:string}>(backendBase,'/api/v1/ai/tasks',{algorithm_name,camera_id,scenario_id}),
 submitTask:(body:TaskRequest)=>post<{task_id:string;state:TaskState;created_at:string;events_url:string}>(backendBase,'/api/v1/ai/tasks',body),
 task:(id:string)=>request<TaskSnapshot>(backendBase,'/api/v1/ai/tasks/'+encodeURIComponent(id)),
 taskEvents:(id:string)=>new EventSource(backendBase+'/api/v1/ai/tasks/'+encodeURIComponent(id)+'/events')
};
