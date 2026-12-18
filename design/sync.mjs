// Copia os ficheiros partilhados de design/ para as duas apps.
// Uso (na raiz do repositório): node design/sync.mjs
import { copyFileSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";

const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, "..");
const files = ["tokens.css", "MotionArc.jsx"];
for (const app of ["dashboard", "patient-ui"]) {
  for (const f of files) {
    copyFileSync(join(here, f), join(root, app, "src", "shared", f));
    console.log(`design/${f} -> ${app}/src/shared/${f}`);
  }
}
