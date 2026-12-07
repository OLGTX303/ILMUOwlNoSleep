import {aiBase,request,post} from './client';
export interface Box {x:number;y:number;width:number;height:number}
export interface VisionObject extends Box {object_id:string;label:string}
export interface VisionRequest {camera_id:string;frame_id:string;image_width:number;image_height:number;objects:VisionObject[];confidence_threshold?:number}
export interface VisionResult {status_code:number;message:string;target_count:number;results:{object_id:string;label:string;confidence:number;bbox:Box}[];execution_mode:'simulated'}
export type Algorithm='vehicle-detection'|'pedestrian-detection'|'traffic-sign-recognition';
export const aiEngine={health:()=>request<{status:string;execution_mode:string}>(aiBase,'/health/ready'),infer:(algorithm:Algorithm,input:VisionRequest)=>post<VisionResult>(aiBase,'/v1/inference/'+algorithm,input)};
