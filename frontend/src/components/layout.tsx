import {useEffect,useRef,useState} from 'react';
import {LiquidGlass} from '../vendor/liquidglass';
import GlassLens from './GlassLens';
import {auth} from '../api/client';
// backdrop-filter: url() works in Chromium only; elsewhere the CSS glass stays frosted.
if(navigator.userAgent.includes('Chrome/'))document.documentElement.classList.add('glass-lens');
import {NavLink,Outlet,useLocation} from 'react-router-dom';
import {LayoutDashboard,Cpu,Network,ScanLine,Workflow,Boxes,Library,Activity,Settings,PanelLeftClose,PanelLeftOpen,ChevronRight,Layers3,Menu,X} from 'lucide-react';
export const navigation=[
 {label:'Workspace',items:[{name:'Dashboard',path:'/',icon:LayoutDashboard},{name:'Device Management',path:'/devices',icon:Cpu},{name:'Network Topology',path:'/network',icon:Network}]},
 {label:'AI & development',items:[{name:'AI Vision & Inference',path:'/inference',icon:ScanLine},{name:'SCADA Studio',path:'/scada',icon:Workflow},{name:'Digital Twin',path:'/twin',icon:Boxes},{name:'Resource Library',path:'/resources',icon:Library},{name:'Task Monitor',path:'/tasks',icon:Activity}]},
 {label:'System',items:[{name:'Settings',path:'/settings',icon:Settings}]}
];
const wallpaper=import.meta.env.BASE_URL+'wallpaper.svg';
// Pages this browser has opened (first path segment), for the dashboard's Start here checklist.
export const visitedPages=():string[]=>{try{return JSON.parse(localStorage.getItem('owl.visited')||'[]')}catch{return []}};
const markVisited=(path:string)=>{const p='/'+(path.split('/')[1]||''),v=visitedPages();if(p!=='/'&&!v.includes(p))localStorage.setItem('owl.visited',JSON.stringify([...v,p]))};
// Sidebar is real liquid glass (WebGL refraction, specular reflections) over its own copy of the wallpaper, aligned
// with the page wallpaper so the seam is invisible. Without WebGL it keeps the CSS glass.
const SIDEBAR_GLASS={cornerRadius:28,zRadius:26,refraction:.9,blurAmount:0,chromAberration:.05,edgeHighlight:.5,specular:.7,fresnel:1,brightness:.14,saturation:0,tintStrength:0,shadowOpacity:.16,shadowSpread:22,shadowOffsetY:8};
export default function Layout(){const [collapsed,setCollapsed]=useState(false);const [mobile,setMobile]=useState(false);
const lgRoot=useRef<HTMLDivElement>(null),side=useRef<HTMLElement>(null),lg=useRef<LiquidGlass|null>(null);
useEffect(()=>{const root=lgRoot.current,el=side.current;if(!root||!el)return;let dead=false;
 el.dataset.config=JSON.stringify(SIDEBAR_GLASS);
 Promise.all([document.fonts.ready,root.querySelector('img')?.decode().catch(()=>{})]).then(()=>dead?null:LiquidGlass.init({root,glassElements:[el]})).then(i=>{if(!i)return;if(dead){i.destroy();return}lg.current=i;el.classList.add('lg-on')}).catch(()=>{});
 return()=>{dead=true;lg.current?.destroy();lg.current=null;el.classList.remove('lg-on')}},[]);
useEffect(()=>{requestAnimationFrame(()=>lg.current?.markChanged())},[mobile,collapsed]);
const loc=useLocation();useEffect(()=>{markVisited(loc.pathname)},[loc.pathname]);const current=navigation.flatMap(g=>g.items).find(i=>i.path==='/'?loc.pathname==='/':loc.pathname.startsWith(i.path));
return <div className={'app-shell '+(collapsed?'collapsed':'')}><GlassLens/><img className="wallpaper" src={wallpaper} alt="" aria-hidden="true"/><div className={'lg-root'+(mobile?' open':'')} ref={lgRoot}><img className="wallpaper" src={wallpaper} alt="" aria-hidden="true"/><aside ref={side} className={'sidebar glass '+(mobile?'mobile-open':'')}><div className="brand"><span className="brand-mark"><Layers3 size={24} strokeWidth={1.8}/></span><div className="brand-copy"><b>OWL</b><small>AIoT Workspace</small></div><button className="icon-button mobile-close" aria-label="Close navigation" onClick={()=>setMobile(false)}><X size={20}/></button></div><nav aria-label="Main navigation">{navigation.map(group=><div className="nav-group" key={group.label}><div className="nav-label">{group.label}</div>{group.items.map(({name,path,icon:Icon})=><NavLink key={path} to={path} end={path==='/'} title={name} onClick={()=>setMobile(false)} className={({isActive})=>'nav-item '+(isActive?'active':'')}><Icon size={19} strokeWidth={1.8}/><span>{name}</span></NavLink>)}</div>)}</nav><div className="sidebar-bottom"><div className="workspace-note"><span className="sim-dot"/><div><b>Virtual workspace</b><small>Simulation environment</small></div></div><button className="collapse-button" onClick={()=>setCollapsed(v=>!v)} aria-label={collapsed?'Expand sidebar':'Collapse sidebar'}>{collapsed?<PanelLeftOpen size={18}/>:<PanelLeftClose size={18}/>}<span>Collapse sidebar</span></button></div></aside></div>{mobile&&<button aria-label="Close navigation overlay" className="mobile-overlay" onClick={()=>setMobile(false)}/>}<main className="main"><div className="topbar"><div className="breadcrumbs"><button className="icon-button mobile-menu" aria-label="Open navigation" onClick={()=>setMobile(true)}><Menu size={22}/></button><span>Workspace</span><ChevronRight size={14}/><b>{current?.name||'Overview'}</b></div><div className="topbar-right"><span className="environment"><i/> Simulation mode</span>{auth.mode()==='guest'?<span className="environment">Guest, view only</span>:<div className="avatar" title="Signed in">A</div>}{!import.meta.env.DEV&&<button className="glass-button" onClick={async()=>{await auth.logout();location.reload()}}>{auth.mode()==='guest'?'Sign in':'Sign out'}</button>}</div></div><Outlet/></main></div>}
