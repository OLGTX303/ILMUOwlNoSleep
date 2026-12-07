import {useState,type FormEvent} from 'react';
import {Layers3} from 'lucide-react';
import {auth,type Mode} from '../api/client';

export default function SignIn({onDone}:{onDone:(m:Mode)=>void}){
 const [user,setUser]=useState(''),[pass,setPass]=useState(''),[busy,setBusy]=useState(false),[error,setError]=useState('');
 async function submit(e:FormEvent){e.preventDefault();setBusy(true);setError('');
  try{if(await auth.login(user,pass))onDone('admin');else setError('Wrong username or password.')}catch{setError('Sign-in service unavailable.')}finally{setBusy(false)}}
 return <div className="signin">
  <img className="wallpaper" src={import.meta.env.BASE_URL+'wallpaper.svg'} alt="" aria-hidden="true"/>
  <form className="glass signin-card" onSubmit={submit}>
   <div className="brand"><span className="brand-mark"><Layers3 size={24} strokeWidth={1.8}/></span><div className="brand-copy"><b>OWL</b><small>AIoT Workspace</small></div></div>
   <h1>Sign in</h1>
   <p className="footnote">Sign in to control devices, or look around as a guest.</p>
   <label className="vision-field">Username<input autoComplete="username" value={user} onChange={e=>setUser(e.target.value)} required/></label>
   <label className="vision-field">Password<input type="password" autoComplete="current-password" value={pass} onChange={e=>setPass(e.target.value)} required/></label>
   {error&&<p className="signin-error" role="alert">{error}</p>}
   <button className="primary-button wide-button" disabled={busy}>{busy?'Signing in…':'Sign in'}</button>
   <button type="button" className="glass-button wide-button" onClick={()=>{auth.guest();onDone('guest')}}>Continue as guest</button>
   <small className="footnote">Guests can view everything and try AI inference; device and twin controls need sign-in.</small>
  </form>
 </div>}
