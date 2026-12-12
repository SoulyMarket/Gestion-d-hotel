// Copie les bibliothèques front (npm) vers wwwroot pour que le site fonctionne sans CDN.
// Lancer avec : npm run vendor   (les fichiers copiés sont versionnés, ce n'est donc utile que pour les mettre à jour)
import { cpSync, mkdirSync } from "node:fs";

mkdirSync("wwwroot/lib", { recursive: true });
mkdirSync("wwwroot/fonts", { recursive: true });

cpSync("node_modules/alpinejs/dist/cdn.min.js", "wwwroot/lib/alpine.min.js");
cpSync("node_modules/aos/dist/aos.js", "wwwroot/lib/aos.js");
cpSync("node_modules/aos/dist/aos.css", "wwwroot/lib/aos.css");

const fonts = [
  ["@fontsource-variable/playfair-display/files", "playfair-display-latin-wght-normal.woff2"],
  ["@fontsource-variable/playfair-display/files", "playfair-display-latin-ext-wght-normal.woff2"],
  ["@fontsource-variable/playfair-display/files", "playfair-display-latin-wght-italic.woff2"],
  ["@fontsource-variable/karla/files", "karla-latin-wght-normal.woff2"],
  ["@fontsource-variable/karla/files", "karla-latin-ext-wght-normal.woff2"],
];
for (const [dir, file] of fonts) cpSync(`node_modules/${dir}/${file}`, `wwwroot/fonts/${file}`);

console.log("Bibliothèques copiées dans wwwroot/lib et wwwroot/fonts");
