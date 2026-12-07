export const backendBase=(import.meta.env.VITE_BACKEND_URL || '/backend').replace(/\/$/,'');
export const aiBase=(import.meta.env.VITE_AI_ENGINE_URL || '/ai-engine').replace(/\/$/,'');
export class ApiError extends Error { constructor(public status:number,message:string){super(message);this.name='ApiError'} }
export async function request<T>(base:string,path:string,options:RequestInit={}):Promise<T>{
 const controller=new AbortController();const timer=setTimeout(()=>controller.abort(),6000);
 try{
 const response=await fetch(base+path,{...options,signal:controller.signal,headers:{Accept:'application/json',...(options.body?{'Content-Type':'application/json'}:{}),...options.headers}});
 if(!response.ok){let message=response.status===403?'Sign in to control devices.':'HTTP '+response.status;try{const data=await response.json();message=typeof data.detail==='string'?data.detail:data.detail?.message||message}catch{}throw new ApiError(response.status,message)}
 return await response.json() as T;
 }catch(error){if(error instanceof ApiError)throw error;if(error instanceof Error&&error.name==='AbortError')throw new Error('Request timed out. Check the service connection.');throw new Error('Service response unavailable. Check the API connection.')}
 finally{clearTimeout(timer)}
}
// Sign-in: nginx checks the password and sets an HttpOnly session cookie; the server, not this flag, blocks guest writes.
export type Mode='admin'|'guest';
export const auth={
 mode:():Mode|null=>import.meta.env.DEV?'admin':localStorage.getItem('owl.mode') as Mode|null,
 guest:()=>{localStorage.setItem('owl.mode','guest')},
 async login(user:string,pass:string){const r=await fetch('/auth/login',{headers:{Authorization:'Basic '+btoa(user+':'+pass)}});if(r.status!==204)return false;localStorage.setItem('owl.mode','admin');return true},
 async logout(){localStorage.removeItem('owl.mode');await fetch('/auth/logout').catch(()=>{})}
};
// Guests may run AI inference (stateless); device, network and twin writes need sign-in.
export function post<T>(base:string,path:string,body?:unknown){if(auth.mode()==='guest'&&base!==aiBase)return Promise.reject(new ApiError(403,'Guest mode is view only. Sign in to control devices.'));return request<T>(base,path,{method:'POST',...(body===undefined?{}:{body:JSON.stringify(body)})})}
