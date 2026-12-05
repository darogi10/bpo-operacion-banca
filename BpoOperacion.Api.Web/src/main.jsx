// Importa StrictMode para ayudar a detectar efectos secundarios inseguros en desarrollo
import { StrictMode } from "react";
// Importa createRoot para renderizar la app con la API moderna de React 18
import { createRoot } from "react-dom/client";
// Importa el componente raíz de la aplicación
import App from "./App.jsx";

// Obtiene el elemento HTML con id "root" y monta allí el árbol de componentes
createRoot(document.getElementById("root")).render(
  <StrictMode>
    <App />
  </StrictMode>
);