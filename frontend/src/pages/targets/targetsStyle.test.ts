import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// jsdom does not load the stylesheet, so the mockup's layout is pinned on the rules themselves (mockup 0016-goals.html).
const css = readFileSync(resolve(process.cwd(), 'src/pages/targets/targets.css'), 'utf8').replace(
  /\/\*[\s\S]*?\*\//g,
  '',
);
const form = readFileSync(resolve(process.cwd(), 'src/pages/targets/TargetEditForm.tsx'), 'utf8');

// The declarations of the rule whose selector is exactly `selector` (blocks are split at their closing brace).
function rule(selector: string): string {
  for (const block of css.split('}')) {
    const [prelude, body] = block.split('{');
    if (prelude?.trim() === selector) return body ?? '';
  }
  throw new Error(`rule ${selector} not found`);
}

describe('Hedefler edit form styles follow the mockup', () => {
  it('V1_3_collected_cells_keep_devam_ediyor_on_one_line', () => {
    // The in-progress month's "(devam ediyor)" is written inside the muted figure cell…
    expect(form).toMatch(
      /<td className="m">\s*\{formatTableMoney\(month\.collected\)\}\s*\{month\.inProgress && ' \(devam ediyor\)'\}/,
    );
    // …which does not wrap in the edit table, although the other edit cells do (the input's error line).
    expect(rule('.ttab.ed td')).toMatch(/white-space:\s*normal/);
    expect(rule('.ttab.ed td.m')).toMatch(/white-space:\s*nowrap/);
  });
});
