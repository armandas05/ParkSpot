import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
export default defineConfig({
    plugins: [react()],
    base: "/react/",
    build: { outDir: "../src/ParkSpot.Web/wwwroot/react", emptyOutDir: true },
    server: { proxy: { "/api": "http://localhost:5091" } }
});
