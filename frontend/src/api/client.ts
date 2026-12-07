export const backendBase=(import.meta.env.VITE_BACKEND_URL || '/backend').replace(/\/$/,'');
export const aiBase=(import.meta.env.VITE_AI_ENGINE_URL || '/ai-engine').replace(/\/$/,'');
export class ApiError extends Error { constructor(public status:number,message:string){super(message);this.name='ApiError'} }
export async function request<T>(base:string,path:string,options:RequestInit={}):Promise<T>{
 const controller=new AbortController();const timer=setTimeout(()=>controller.abort(),6000);
 try{
 const response=await fetch(base+path,{...options,signal:controller.signal,headers:{Accept:'application/json',...(options.body?{'Content-Type':'application/json'}:{}),...options.headers}});
 if(!response.ok){let message='HTTP '+response.status;try{const data=await response.json();message=typeof data.detail==='string'?data.detail:data.detail?.message||message}catch{}throw new ApiError(response.status,message)}
 return await response.json() as T;
 }catch(error){if(error instanceof ApiError)throw error;if(error instanceof Error&&error.name==='AbortError')throw new Error('Request timed out. Check the service connection.');throw new Error('Service response unavailable. Check the API connection.')}
 finally{clearTimeout(timer)}
}
export function post<T>(base:string,path:string,body?:unknown){return request<T>(base,path,{method:'POST',...(body===undefined?{}:{body:JSON.stringify(body)})})}
