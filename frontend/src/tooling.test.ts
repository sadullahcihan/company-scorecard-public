import { describe, expect, it } from 'vitest';
import { existsSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import * as prettier from 'prettier';

const frontendDir = resolve(import.meta.dirname, '..');

async function configFor(relativePath: string) {
  const filepath = resolve(frontendDir, relativePath);
  const config = await prettier.resolveConfig(filepath, { editorconfig: true });
  return { ...config, filepath };
}

describe('front-end tooling', () => {
  it('AC10_prettier_config_rejects_unformatted_source', async () => {
    const options = await configFor('src/ui/format.ts');
    expect(options.singleQuote).toBe(true);
    expect(options.printWidth).toBe(120);
    expect(options.tabWidth).toBe(2);

    const formatted = 'export const money = (value: number) => `₺${value}`;\n';
    const misIndented = "export function f() {\n    return 'x';\n}\n";
    const doubleQuoted = 'export const a = "x";\n';

    expect(await prettier.check(formatted, options)).toBe(true);
    expect(await prettier.check(misIndented, options)).toBe(false);
    expect(await prettier.check(doubleQuoted, options)).toBe(false);
  });
});

describe('Inter font served by the app', () => {
  it('AC10_font_is_bundled_with_no_external_url', () => {
    const main = readFileSync(resolve(frontendDir, 'src/main.tsx'), 'utf8');
    expect(main).toMatch(/^import '@fontsource-variable\/inter';$/m);

    const styles = readFileSync(resolve(frontendDir, 'src/styles.css'), 'utf8');
    expect(styles).toMatch(/--font: 'Inter Variable', Inter, system-ui/);

    const fontCss = readFileSync(resolve(frontendDir, 'node_modules/@fontsource-variable/inter/index.css'), 'utf8');
    const urls = [...fontCss.matchAll(/url\(([^)]+)\)/g)].map((match) => match[1]);
    expect(urls.length).toBeGreaterThan(0);
    for (const url of urls) expect(url).toMatch(/^\.\/files\/[\w-]+\.woff2$/);

    const external = /https?:\/\/[^\s'")]*(font|googleapis|gstatic)/i;
    for (const file of ['index.html', 'src/styles.css', 'src/ui/kit.css']) {
      const path = resolve(frontendDir, file);
      if (existsSync(path)) expect(readFileSync(path, 'utf8')).not.toMatch(external);
    }
  });

  it('AC10_font_licence_file_is_present', () => {
    const served = resolve(frontendDir, 'public/fonts/Inter-OFL.txt');
    expect(existsSync(served)).toBe(true);
    const licence = readFileSync(served, 'utf8');
    expect(licence).toBe(readFileSync(resolve(frontendDir, 'node_modules/@fontsource-variable/inter/LICENSE'), 'utf8'));
    expect(licence).toContain('SIL Open Font License, Version 1.1');
    expect(licence).toContain('The Inter Project Authors');
  });
});
