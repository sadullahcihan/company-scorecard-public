// Production-bundle assertion (spec 0007, AC-9 and AC-10), run by `npm run build` after `vite build`:
// the /_ui gallery is absent, the Inter font and its licence are served by the app, and no
// stylesheet or page loads a font from another origin.
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, sep } from 'node:path';

const dist = join(import.meta.dirname, '..', 'dist');
const failures = [];

function files(dir) {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    return statSync(path).isDirectory() ? files(path) : [path];
  });
}

if (!existsSync(dist)) {
  console.error(`assert-prod-bundle: ${dist} missing — run vite build first`);
  process.exit(1);
}

const all = files(dist);
const name = (path) => relative(dist, path).split(sep).join('/');
const textual = all.filter((path) => /\.(html|js|mjs|css|map|json|txt|svg)$/.test(path));

for (const path of textual) {
  const text = readFileSync(path, 'utf8');
  if (text.includes('/_ui')) failures.push(`${name(path)} holds the gallery route "/_ui"`);
  if (text.includes('data-ui-gallery')) failures.push(`${name(path)} holds the gallery marker "data-ui-gallery"`);
}

if (!all.some((path) => /^assets\/[^/]+\.woff2$/.test(name(path)))) failures.push('no assets/*.woff2 font file');
if (!existsSync(join(dist, 'fonts', 'Inter-OFL.txt'))) failures.push('fonts/Inter-OFL.txt (font licence) missing');

const externalFont = /url\(\s*['"]?https?:|@import\s+(url\()?\s*['"]?https?:/i;
const externalFontLink = /<link[^>]+href=["']https?:[^"']*font/i;
for (const path of all.filter((p) => /\.(css|html)$/.test(p))) {
  const text = readFileSync(path, 'utf8');
  if (externalFont.test(text) || externalFontLink.test(text)) failures.push(`${name(path)} loads a font over http(s)`);
}

if (failures.length > 0) {
  console.error('assert-prod-bundle: FAILED');
  for (const failure of failures) console.error(`  - ${failure}`);
  process.exit(1);
}
console.log(`assert-prod-bundle: ok (${all.length} files; no /_ui, font and licence served by the app)`);
