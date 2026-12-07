import {useEffect,useRef,useState} from 'react';
import * as THREE from 'three';
import {OrbitControls} from 'three/examples/jsm/controls/OrbitControls.js';
import {GLTFLoader} from 'three/examples/jsm/loaders/GLTFLoader.js';
import {DRACOLoader} from 'three/examples/jsm/loaders/DRACOLoader.js';
import {RoomEnvironment} from 'three/examples/jsm/environments/RoomEnvironment.js';
import {CSS2DObject,CSS2DRenderer} from 'three/examples/jsm/renderers/CSS2DRenderer.js';
import type {TwinDevice} from '../api/twin';

// 3D scenario view: the real Unity scene (Twin/Export Web 3D -> public/twin3d/{scenario}.glb, Draco meshes)
// plus live device markers from the twin bridge. glTF export mirrors Unity's X axis, so markers use (-x, y, z).
const base=import.meta.env.BASE_URL;
type Ctx={markers:THREE.Group;home?:()=>void};

export default function TwinView3D({scenario,devices}:{scenario:string;devices:TwinDevice[]}){
 const host=useRef<HTMLDivElement>(null),ctx=useRef<Ctx|null>(null),[progress,setProgress]=useState(0),[state,setState]=useState<'loading'|'ready'|'missing'>('loading');
 useEffect(()=>{
  const el=host.current;if(!el)return;
  let disposed=false,frame=0;
  const renderer=new THREE.WebGLRenderer({antialias:true});renderer.setPixelRatio(Math.min(2,devicePixelRatio));renderer.toneMapping=THREE.ACESFilmicToneMapping;renderer.toneMappingExposure=1.05;
  const labels=new CSS2DRenderer();labels.domElement.className='twin3d-labels';
  el.prepend(labels.domElement);el.prepend(renderer.domElement);
  const scene=new THREE.Scene();scene.background=new THREE.Color('#dfe8ea');
  const pmrem=new THREE.PMREMGenerator(renderer),env=pmrem.fromScene(new RoomEnvironment(),.04).texture;scene.environment=env;
  const sun=new THREE.DirectionalLight('#fff6e8',1.4);sun.position.set(-30,50,20);scene.add(sun);
  const camera=new THREE.PerspectiveCamera(42,1,.1,2000);
  const controls=new OrbitControls(camera,renderer.domElement);controls.enableDamping=true;controls.maxPolarAngle=Math.PI*.48;
  const markers=new THREE.Group();scene.add(markers);ctx.current={markers};
  const size=()=>{const w=el.clientWidth,h=el.clientHeight;camera.aspect=w/h;camera.updateProjectionMatrix();renderer.setSize(w,h);labels.setSize(w,h)};
  const ro=new ResizeObserver(size);ro.observe(el);size();
  const loop=()=>{frame=requestAnimationFrame(loop);controls.update();renderer.render(scene,camera);labels.render(scene,camera)};loop();
  const draco=new DRACOLoader().setDecoderPath(base+'draco/');
  new GLTFLoader().setDRACOLoader(draco).load(`${base}twin3d/${scenario}.glb`,gltf=>{
   if(disposed)return;
   scene.add(gltf.scene);
   // Frame on objects, not the ground plane or far scenery: skip meshes wider than 40 m.
   const bounds=new THREE.Box3(),b=new THREE.Box3(),v=new THREE.Vector3();
   gltf.scene.traverse(o=>{if((o as THREE.Mesh).isMesh){b.setFromObject(o);if(Math.max(...b.getSize(v).toArray())<40)bounds.union(b)}});
   if(bounds.isEmpty())bounds.setFromObject(gltf.scene);
   const centre=bounds.getCenter(new THREE.Vector3()),r=Math.max(6,bounds.getSize(v).length()*.72);
   const home=()=>{controls.target.copy(centre);camera.position.set(centre.x-r*.55,centre.y+r*.7,centre.z+r*.85);camera.far=r*30;camera.updateProjectionMatrix()};
   home();if(ctx.current)ctx.current.home=home;
   setState('ready');
  },e=>{if(e.total)setProgress(Math.round(e.loaded/e.total*100))},()=>{if(!disposed)setState('missing')});
  return()=>{disposed=true;cancelAnimationFrame(frame);ro.disconnect();controls.dispose();draco.dispose();
   scene.traverse(o=>{const m=o as THREE.Mesh;if(!m.isMesh)return;m.geometry.dispose();(Array.isArray(m.material)?m.material:[m.material]).forEach(x=>{Object.values(x).forEach(t=>{if(t instanceof THREE.Texture)t.dispose()});x.dispose()})});
   env.dispose();pmrem.dispose();renderer.dispose();renderer.domElement.remove();labels.domElement.remove();ctx.current=null};
 },[scenario]);
 // Live markers, rebuilt on each bridge snapshot: green = fresh Unity telemetry, grey = indexed only.
 useEffect(()=>{
  const g=ctx.current?.markers;if(!g)return;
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
 const live=devices.filter(d=>d.online&&d.position).length,placed=devices.filter(d=>d.position).length;
 return <div className="twin3d" ref={host} role="region" aria-label={`3D model of the ${scenario} Unity scene with live device markers. Drag to orbit, scroll to zoom, right-drag to pan.`}>
  {state==='ready'&&<><div className="twin3d-legend"><span className="is-online"><i/>{live} reporting</span><span><i/>{placed-live} silent</span></div><button className="glass-button twin3d-reset" title="Drag to orbit, scroll to zoom, right-drag to pan" onClick={()=>ctx.current?.home?.()}>Reset view</button></>}
  {state!=='ready'&&<div className="twin3d-status">{state==='loading'?<><span className="twin3d-bar"><span style={{width:progress+'%'}}/></span>Loading Unity scene · {progress}%</>:'No 3D export for this scenario. Run Twin › Export Web 3D in Unity.'}</div>}
 </div>;
}
