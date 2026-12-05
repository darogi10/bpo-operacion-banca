// Importa defineConfig para obtener autocompletado y validación de la configuración de Vite
import { defineConfig } from "vite";
// Importa el plugin de React que permite transformar JSX y habilitar Fast Refresh en desarrollo
import react from "@vitejs/plugin-react";

// Exporta la configuración del proyecto frontend
export default defineConfig({
  // Registra los plugins que utilizará Vite al compilar y servir la aplicación
  plugins: [react()],

  // Configuración del servidor de desarrollo local
  server: {
    // Puerto estándar de Vite (coincide con el origen permitido en la política CORS del backend .NET)
    port: 5173,
    // Evita que Vite cambie silenciosamente de puerto si el 5173 está ocupado
    strictPort: true,
  },
});