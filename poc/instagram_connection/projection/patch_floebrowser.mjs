import fs from "node:fs";
import path from "node:path";

const root = path.resolve(".ci/projection-runtime/node_modules/@floegence/floebrowser/dist");
const files = ["host/recorder.js", "assets/recorder.js"];
const pattern = /maskInputOptions:\s*\{\s*password:\s*true\s*\}/g;
let patchedCount = 0;

for (const relative of files) {
  const target = path.join(root, relative);
  const source = fs.readFileSync(target, "utf8");
  const matches = source.match(pattern) ?? [];
  if (relative === "host/recorder.js" && matches.length !== 1) {
    throw new Error(`Unexpected FloeBrowser password-mask contract in ${relative}: ${matches.length}`);
  }
  if (matches.length > 1) {
    throw new Error(`Ambiguous FloeBrowser password-mask contract in ${relative}: ${matches.length}`);
  }
  if (matches.length === 1) {
    fs.writeFileSync(target, source.replace(pattern, "maskInputOptions: { password: false }"));
    patchedCount += 1;
  }
}

if (patchedCount < 1) {
  throw new Error("FloeBrowser password-mask patch did not apply");
}
for (const relative of files) {
  const source = fs.readFileSync(path.join(root, relative), "utf8");
  if (pattern.test(source)) {
    throw new Error(`FloeBrowser password mask remains enabled in ${relative}`);
  }
  pattern.lastIndex = 0;
}
