import type {VisionObject,VisionRequest} from './aiEngine';
export type Frame=Omit<VisionRequest,'confidence_threshold'>;
export const algorithms=[
 {id:'vehicle-detection',name:'Vehicle detection',description:'Detect supported road vehicles.',labels:['car','motorcycle','bus','truck']},
 {id:'pedestrian-detection',name:'Pedestrian detection',description:'Identify person and pedestrian metadata.',labels:['person','pedestrian']},
 {id:'traffic-sign-recognition',name:'Traffic sign recognition',description:'Identify traffic control signs and signals.',labels:['stop','yield','speed_limit','no_entry','pedestrian_crossing','traffic_light']}
] as const;
const obj=(object_id:string,label:string,x:number,y:number,width:number,height:number):VisionObject=>({object_id,label,x,y,width,height});
export const frames:Record<string,Frame>={
 'intersection':{camera_id:'demo-intersection',frame_id:'intersection-001',image_width:960,image_height:540,objects:[obj('car-01','car',90,325,235,105),obj('bus-01','bus',450,290,305,130),obj('person-01','person',350,175,43,108),obj('pedestrian-02','pedestrian',795,195,40,102),obj('stop-01','stop',110,102,57,57),obj('light-01','traffic_light',855,70,34,88),obj('cycle-01','bicycle',650,170,65,40)]},
 'parking':{camera_id:'demo-parking',frame_id:'parking-001',image_width:960,image_height:540,objects:[obj('car-02','car',110,320,210,95),obj('truck-01','truck',570,290,260,125),obj('person-03','person',385,175,42,105),obj('speed-01','speed_limit',125,105,58,58),obj('no-entry-01','no_entry',820,110,57,57),obj('tiny-vehicle','car',485,235,9,7)]},
 'empty':{camera_id:'demo-intersection',frame_id:'empty-001',image_width:960,image_height:540,objects:[]}
};
export function parseFrame(raw:string):Frame{
 const v=JSON.parse(raw);
 if(!v||typeof v!=='object'||typeof v.camera_id!=='string'||!v.camera_id.trim()||typeof v.frame_id!=='string'||!v.frame_id.trim())throw Error('Camera ID and frame ID must be non-empty strings.');
 if(!Number.isInteger(v.image_width)||!Number.isInteger(v.image_height)||v.image_width<1||v.image_height<1||v.image_width>8192||v.image_height>8192)throw Error('Frame dimensions must be integers between 1 and 8192.');
 if(!Array.isArray(v.objects)||v.objects.length>100)throw Error('Provide an objects array with at most 100 entries.');
 const seen=new Set<string>();
 const objects=v.objects.map((o:VisionObject,i:number)=>{if(!o||typeof o.object_id!=='string'||!o.object_id.trim()||typeof o.label!=='string'||!o.label.trim())throw Error('Object '+(i+1)+' needs a unique ID and label.');if(seen.has(o.object_id))throw Error('Duplicate object ID: '+o.object_id);seen.add(o.object_id);
 if(![o.x,o.y,o.width,o.height].every(n=>typeof n==='number'&&Number.isFinite(n))||o.x<0||o.y<0||o.x>=v.image_width||o.y>=v.image_height||o.width<=0||o.height<=0)throw Error('Object '+(i+1)+' has invalid pixel coordinates.');
 return {object_id:o.object_id,label:o.label,x:o.x,y:o.y,width:o.width,height:o.height};});
 return {camera_id:v.camera_id,frame_id:v.frame_id,image_width:v.image_width,image_height:v.image_height,objects};
}
