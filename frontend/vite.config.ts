import path from "node:path";
import { fileURLToPath } from "node:url";
import babel from "@rolldown/plugin-babel";
import tailwindcss from "@tailwindcss/vite";
import react, { reactCompilerPreset } from "@vitejs/plugin-react";
import { defineConfig } from "vite";

const root = path.dirname(fileURLToPath(import.meta.url));
const localLoop = process.env.VITREUM_LOCAL_LOOP === "1";

export default defineConfig({
  ...(localLoop ? { envDir: false } : {}),
  // Source observation only; production builds and the deployed origin are unchanged.
  ...(localLoop ? {
    server: {
      host: "127.0.0.1",
      port: 5173,
      strictPort: true,
      proxy: {
        "/api": { target: "http://127.0.0.1:5056", changeOrigin: false },
        "/health": { target: "http://127.0.0.1:5056", changeOrigin: false },
        "/swagger": { target: "http://127.0.0.1:5056", changeOrigin: false }
      }
    }
  } : {}),
  plugins: [
    react(),
    babel({
      presets: [reactCompilerPreset()]
    }),
    tailwindcss()
  ],
  resolve: {
    alias: {
      "@": path.join(root, "src")
    }
  },
  build: {
    target: "es2022",
    sourcemap: true
  }
});
