import {defineConfig} from 'vitest/config';
import {fileURLToPath,URL} from 'node:url';
import react from '@vitejs/plugin-react';
import tailwindcss from '@tailwindcss/vite';

export default defineConfig({
 plugins:[react(),tailwindcss()],
 resolve:{alias:{'@':fileURLToPath(new URL('./src',import.meta.url))}},
 server:{host:'127.0.0.1',port:5173,strictPort:true,proxy:{
  '/api':{target:'https://localhost:7043',secure:true},
  '/health':{target:'https://localhost:7043',secure:true},
 }},
 test:{environment:'jsdom',setupFiles:['./src/test-setup.ts'],clearMocks:true},
 build:{sourcemap:false},
});
