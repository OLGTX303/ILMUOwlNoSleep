import type {ReactNode} from 'react';
import {AlertCircle,LoaderCircle,Inbox} from 'lucide-react';
export function GlassPanel({children,className=''}:{children:ReactNode;className?:string}){return <section className={'glass '+className}>{children}</section>}
export function Status({state,label}:{state:'online'|'offline'|'checking'|'unknown';label?:string}){return <span className={'status '+state}><i/>{label || ({online:'Connected',offline:'Unavailable',checking:'Checking',unknown:'Not connected'})[state]}</span>}
export function Metric({label,value,detail,icon}:{label:string;value:ReactNode;detail:string;icon:ReactNode}){return <GlassPanel className="metric"><div className="metric-top"><span>{label}</span><span className="metric-icon">{icon}</span></div><strong>{value}</strong><small>{detail}</small></GlassPanel>}
export function StateView({kind,message}:{kind:'loading'|'empty'|'error';message:string}){const Icon=kind==='loading'?LoaderCircle:kind==='error'?AlertCircle:Inbox;return <div className={'state-view '+kind}><Icon size={22} className={kind==='loading'?'spin':''}/><span>{message}</span></div>}
export function PageTitle({title,description,actions}:{title:string;description:string;actions?:ReactNode}){return <header className="page-heading"><div><h1>{title}</h1><p>{description}</p></div>{actions&&<div className="heading-actions">{actions}</div>}</header>}
