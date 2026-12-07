import {useEffect,useState} from 'react';
import {twinApi,type TwinObject} from '../api/twin';

type Frame={frame_id:string;width:number;height:number;encoding:string;data:string;objects?:TwinObject[]};

// Live Unity virtual-camera player: EventSource of base64 JPEG frames from the twin bridge,
// with C's detections (pixel boxes, top-left origin) drawn over the image.
export default function CameraFeed({scene,camera}:{scene:string;camera:string}){
 const [f,setF]=useState<Frame|null>(null),[err,setErr]=useState(false);
 useEffect(()=>{const es=new EventSource(twinApi.cameraStream(scene,camera));es.addEventListener('frame',e=>{try{setF(JSON.parse((e as MessageEvent).data));setErr(false)}catch{/* skip bad frame */}});es.onerror=()=>setErr(true);return()=>es.close()},[scene,camera]);
 if(!f)return <p className="footnote">{err?'Stream unavailable; is Unity playing this scene?':'Waiting for Unity frames…'}</p>;
 return <div className="camera-feed">
  <img src={`data:${f.encoding};base64,${f.data}`} alt={'Live view from '+camera}/>
  {(f.objects||[]).map(o=><div key={o.object_id} className="camera-box" style={{left:o.x/f.width*100+'%',top:o.y/f.height*100+'%',width:o.width/f.width*100+'%',height:o.height/f.height*100+'%'}}><span>{o.label}{o.category?' · '+o.category:''}{o.distance_m!==undefined?' · '+o.distance_m+' m':''}</span></div>)}
  <small className="camera-meta">{f.frame_id} · {(f.objects||[]).length} targets · {f.width}×{f.height}</small>
 </div>;
}
