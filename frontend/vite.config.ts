import { defineConfig, loadEnv } from 'vite';
import react from '@vitejs/plugin-react';
export default defineConfig(({mode}) => {
 const env=loadEnv(mode,'.','');
 return {plugins:[react()],server:{proxy:{
 '/backend':{target:env.BACKEND_PROXY_TARGET || 'http://127.0.0.1:8000',changeOrigin:true,rewrite:p=>p.replace(/^\/backend/,'')},
 '/twin-bridge':{target:env.TWIN_PROXY_TARGET || 'http://127.0.0.1:8002',changeOrigin:true,rewrite:p=>p.replace(/^\/twin-bridge/,'')},
 '/ai-engine':{target:env.AI_PROXY_TARGET || 'http://127.0.0.1:8001',changeOrigin:true,rewrite:p=>p.replace(/^\/ai-engine/,'')}
 }}};
});
