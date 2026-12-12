import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const css = readFileSync(resolve(process.cwd(), 'src/pages/expenses/expenses.css'), 'utf8').replace(
  /\/\*[\s\S]*?\*\//g,
  '',
);

function rule(selector: string): string {
  for (const block of css.split('}')) {
    const [prelude, body] = block.split('{');
    if (prelude?.trim() === selector) return body ?? '';
  }
  throw new Error(`rule ${selector} not found`);
}

describe('expenses.css (spec 0018)', () => {
  it('CB14_job_picker_full_width_ellipsis_clear_of_arrow', () => {
    expect(rule('.frow.job-row')).toMatch(/grid-template-columns:\s*minmax\(0,\s*1fr\)/);
    const select = rule('select.job-pick');
    expect(select).toMatch(/width:\s*100%/);
    expect(select).toMatch(/text-overflow:\s*ellipsis/);
    expect(select).toMatch(/overflow:\s*hidden/);
    expect(select).toMatch(/padding-right:\s*(3[2-9]|[4-9]\d)px/);
  });
});
