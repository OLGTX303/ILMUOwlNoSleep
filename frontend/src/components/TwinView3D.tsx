import {useEffect,useRef,useState} from 'react';
import * as THREE from 'three';
import {OrbitControls} from 'three/examples/jsm/controls/OrbitControls.js';
import {GLTFLoader} from 'three/examples/jsm/loaders/GLTFLoader.js';
import {DRACOLoader} from 'three/examples/jsm/loaders/DRACOLoader.js';
import {RoomEnvironment} from 'three/examples/jsm/environments/RoomEnvironment.js';
import {CSS2DObject,CSS2DRenderer} from 'three/examples/jsm/renderers/CSS2DRenderer.js';
import type {TwinCamera,TwinDevice} from '../api/twin';

// 3D scenario view: the real Unity scene (Twin/Export Web 3D -> public/twin3d/{scenario}.glb, Draco meshes)
// plus live device markers from the twin bridge. glTF export mirrors Unity's X axis, so markers use (-x, y, z).
const base=import.meta.env.BASE_URL;
type Ctx={markers:THREE.Group;cams:THREE.Group;look:(pos:THREE.Vector3,dir:THREE.Vector3,fov:number)=>void;home?:()=>void;viewing?:string};
// Unity pose -> three.js (X mirrored like the glTF export). Unity applies yaw then pitch; roll is not used by the twin cameras.
function pose(c:TwinCamera){
 const p=c.camera_pose;if(!p)return null;
 const x=p.rotation_deg.x*Math.PI/180,y=p.rotation_deg.y*Math.PI/180;
 const fov=c.intrinsics?.fy?2*Math.atan(c.intrinsics.cy/c.intrinsics.fy)*180/Math.PI:60;
 return {pos:new THREE.Vector3(-p.position.x,p.position.y,p.position.z),dir:new THREE.Vector3(-Math.sin(y)*Math.cos(x),-Math.sin(x),Math.cos(y)*Math.cos(x)),fov,aspect:c.width/c.height};
}
// Every camera's frustum, except the one being looked through (its detection boxes stay, over the matching objects).
const showFrustums=(g:THREE.Group,except?:string)=>g.children.forEach(v=>{const f=v.getObjectByName('frustum');if(f)f.visible=v.name!==except});
// Rough real-world size per detected class, for the 3D detection boxes (metres).
const SIZE:Record<string,[number,number,number]>={car:[2,1.5,4.6],truck:[2.5,2.6,6],bus:[2.6,3.2,11],traffic_light:[.6,3.2,.6],parcel:[.45,.35,.45],person:[.6,1.8,.6]};

// still: a snapshot of the scene alone (no markers, camera views, labels or orbit), drawn once and on resize.
export default function TwinView3D({scenario,devices=[],cameras=[],viewFrom,still=false}:{scenario:string;devices?:TwinDevice[];cameras?:TwinCamera[];viewFrom?:{id:string;n:number};still?:boolean}){
 const host=useRef<HTMLDivElement>(null),ctx=useRef<Ctx|null>(null),[progress,setProgress]=useState(0),[state,setState]=useState<'loading'|'ready'|'missing'>('loading');
 useEffect(()=>{
  const el=host.current;if(!el)return;
  let disposed=false,frame=0;
  const renderer=new THREE.WebGLRenderer({antialias:true,preserveDrawingBuffer:still});renderer.setPixelRatio(Math.min(2,devicePixelRatio));renderer.toneMapping=THREE.ACESFilmicToneMapping;renderer.toneMappingExposure=1.05;
  const labels=new CSS2DRenderer();labels.domElement.className='twin3d-labels';
  el.prepend(labels.domElement);el.prepend(renderer.domElement);
  const scene=new THREE.Scene();scene.background=new THREE.Color('#dfe8ea');
  const pmrem=new THREE.PMREMGenerator(renderer),env=pmrem.fromScene(new RoomEnvironment(),.04).texture;scene.environment=env;
  const sun=new THREE.DirectionalLight('#fff6e8',1.4);sun.position.set(-30,50,20);scene.add(sun);
  const camera=new THREE.PerspectiveCamera(42,1,.1,2000);
  const controls=new OrbitControls(camera,renderer.domElement);controls.enableDamping=true;controls.maxPolarAngle=Math.PI*.48;controls.enabled=!still;
  const markers=new THREE.Group(),cams=new THREE.Group();scene.add(markers,cams);
  const look=(pos:THREE.Vector3,dir:THREE.Vector3,fov:number)=>{camera.position.copy(pos);controls.target.copy(pos).addScaledVector(dir,12);camera.fov=fov;camera.updateProjectionMatrix()};
  ctx.current={markers,cams,look};
  const draw=()=>{controls.update();renderer.render(scene,camera);labels.render(scene,camera)};
  const size=()=>{const w=el.clientWidth,h=el.clientHeight;camera.aspect=w/h;camera.updateProjectionMatrix();renderer.setSize(w,h);labels.setSize(w,h);if(still)draw()};
  const ro=new ResizeObserver(size);ro.observe(el);size();
  const loop=()=>{frame=requestAnimationFrame(loop);draw()};if(!still)loop();
  const draco=new DRACOLoader().setDecoderPath(base+'draco/');
  new GLTFLoader().setDRACOLoader(draco).load(`${base}twin3d/${scenario}.glb`,gltf=>{
   if(disposed)return;
   scene.add(gltf.scene);
   // Frame on objects, not the ground plane or far scenery: skip meshes wider than 40 m.
   const bounds=new THREE.Box3(),b=new THREE.Box3(),v=new THREE.Vector3();
   gltf.scene.traverse(o=>{if((o as THREE.Mesh).isMesh){b.setFromObject(o);if(Math.max(...b.getSize(v).toArray())<40)bounds.union(b)}});
   if(bounds.isEmpty())bounds.setFromObject(gltf.scene);
   const centre=bounds.getCenter(new THREE.Vector3()),r=Math.max(6,bounds.getSize(v).length()*.72);
   const home=()=>{controls.target.copy(centre);camera.position.set(centre.x-r*.55,centre.y+r*.7,centre.z+r*.85);camera.fov=42;camera.far=r*30;camera.updateProjectionMatrix();if(ctx.current){ctx.current.viewing=undefined;showFrustums(ctx.current.cams)}};
   home();if(ctx.current)ctx.current.home=home;
   if(still)draw();
   setState('ready');
  },e=>{if(e.total)setProgress(Math.round(e.loaded/e.total*100))},()=>{if(!disposed)setState('missing')});
  return()=>{disposed=true;cancelAnimationFrame(frame);ro.disconnect();controls.dispose();draco.dispose();
   scene.traverse(o=>{const m=o as THREE.Mesh;if(!m.isMesh)return;m.geometry.dispose();(Array.isArray(m.material)?m.material:[m.material]).forEach(x=>{Object.values(x).forEach(t=>{if(t instanceof THREE.Texture)t.dispose()});x.dispose()})});
   env.dispose();pmrem.dispose();renderer.dispose();renderer.domElement.remove();labels.domElement.remove();ctx.current=null};
 },[scenario,still]);
 // Live markers, rebuilt on each bridge snapshot: green = fresh Unity telemetry, grey = indexed only.
 useEffect(()=>{
  const g=ctx.current?.markers;if(!g||still)return;
  g.traverse(o=>{if(o instanceof CSS2DObject)o.element.remove()});
  g.children.forEach(o=>{const m=o as THREE.Mesh;m.geometry?.dispose();(m.material as THREE.Material)?.dispose()});g.clear();
  for(const d of devices){if(!d.position)continue;
   const pin=new THREE.Mesh(new THREE.SphereGeometry(.12,16,12),new THREE.MeshBasicMaterial({color:d.online?'#1fa463':'#8d999b'}));
   pin.position.set(-d.position.x,d.position.y+.35,d.position.z);
   const tag=document.createElement('span');tag.className='twin3d-tag'+(d.online?' is-online':'');
   tag.append(document.createElement('i'),d.name||d.device_id);tag.title=`${d.device_id} · ${d.kind}${d.network?' · '+d.network.protocol:''}`;
   const label=new CSS2DObject(tag);label.position.set(0,.3,0);pin.add(label);g.add(pin);
  }
 },[devices,state]);
 // Each Unity camera: its field of view as a frustum, and what it detects as boxes at the objects' world positions.
 useEffect(()=>{
  const g=ctx.current?.cams;if(!g||still)return;
  g.traverse(o=>{const m=o as THREE.LineSegments;m.geometry?.dispose();(m.material as THREE.Material|undefined)?.dispose?.()});g.clear();
  for(const c of cameras){const p=pose(c);if(!p)continue;
   const view=new THREE.Group();view.name=c.device_id;
   const pc=new THREE.PerspectiveCamera(p.fov,p.aspect,.3,9);pc.position.copy(p.pos);pc.lookAt(p.pos.clone().add(p.dir));pc.updateMatrixWorld();
   const helper=new THREE.CameraHelper(pc);helper.name='frustum';helper.visible=ctx.current?.viewing!==c.device_id;const amber=new THREE.Color('#f0a53a');helper.setColors(amber,amber,amber,amber,amber);helper.update();view.add(helper);
   for(const o of c.objects||[]){const w=(o as {world?:{x:number;y:number;z:number}}).world;if(!w)continue;
    const [sx,sy,sz]=SIZE[o.label]||[.8,.8,.8];
    const box=new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(sx,sy,sz)),new THREE.LineBasicMaterial({color:'#2fd48f'}));
    box.position.set(-w.x,w.y+(SIZE[o.label]?sy/2-.5:0),w.z);view.add(box)}
   g.add(view)}
 },[cameras,state]);
 // "View from camera": put the 3D view where the Unity camera stands, with its field of view, to compare with the live frame.
 useEffect(()=>{
  const x=ctx.current,c=cameras.find(k=>k.device_id===viewFrom?.id),p=c&&pose(c);if(!x||!p||!c||still)return;
  x.viewing=c.device_id;showFrustums(x.cams,c.device_id);x.look(p.pos,p.dir,p.fov);
  host.current?.scrollIntoView({behavior:'smooth',block:'center'});
  // eslint-disable-next-line react-hooks/exhaustive-deps
 },[viewFrom,state]);
 return <div className={'twin3d'+(still?' is-still':'')} ref={host} role={still?'img':'region'} aria-label={still?`Snapshot of the ${scenario} Unity scene`:`3D model of the ${scenario} Unity scene with live device markers. Drag to orbit, scroll to zoom, right-drag to pan.`}>
  {state==='ready'&&!still&&<><div className="twin3d-legend" aria-label="Legend"><span className="is-online"><i/>Reporting</span><span><i/>Silent</span>{cameras.length>0&&<><span className="is-camera"><i/>Camera view</span><span className="is-detection"><i/>Detection</span></>}</div><button className="glass-button twin3d-reset" title="Drag to orbit, scroll to zoom, right-drag to pan" onClick={()=>ctx.current?.home?.()}>Reset view</button></>}
  {state!=='ready'&&<div className="twin3d-status">{state==='loading'?<><span className="twin3d-bar"><span style={{width:progress+'%'}}/></span>Loading Unity scene · {progress}%</>:'No 3D export for this scenario. Run Twin › Export Web 3D in Unity.'}</div>}
 </div>;
}
