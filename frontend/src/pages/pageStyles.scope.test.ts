import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// Bug: selected-row collapse. settings.css styled MonthSelect's trigger with a bare `.sel`; the page
// stylesheets are imported statically, so they are global in production and the rule also hit the
// DataTable selected row (`<tr class="sel">`), turning it into display:flex. A page stylesheet may not
// target the kit's row-state class `sel` without an ancestor scope (for example `.selw .sel`).

// Vitest runs from frontend/ (npm --prefix frontend).
const pagesDir = resolve(process.cwd(), 'src/pages');

function cssFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return cssFiles(path);
    return name.endsWith('.css') ? [path] : [];
  });
}

// Every selector of every rule (including inside @media), comments stripped.
function selectors(css: string): string[] {
  const bare = css.replace(/\/\*[\s\S]*?\*\//g, '');
  return [...bare.matchAll(/([^{}]+)\{/g)]
    .map((m) => (m[1] ?? '').trim())
    .filter((prelude) => !prelude.startsWith('@'))
    .flatMap((prelude) => prelude.split(',').map((s) => s.trim()));
}

// Unscoped: the selector starts with the class itself (no ancestor compound before it).
const unscopedSel = /^(?:[a-z][\w-]*)?\.sel(?![\w-])/i;

describe('page stylesheets', () => {
  it('SelectedRowCollapse_page_css_never_targets_a_bare_sel_class', () => {
    const offenders = cssFiles(pagesDir).flatMap((file) =>
      selectors(readFileSync(file, 'utf8'))
        .filter((s) => unscopedSel.test(s))
        .map((s) => `${relative(pagesDir, file)}: ${s}`),
    );
    expect(offenders).toEqual([]);
  });

  // Same leak class: Jobs readonly inputs and the kit's `.ch` card heading are shared elements.
  const unscopedReadonly = /^(?:[a-z][\w-]*)?\[readonly\]/i;
  const unscopedCh = /^(?:[a-z][\w-]*)?\.ch(?![\w-])/i;

  function offendersFor(pattern: RegExp): string[] {
    return cssFiles(pagesDir).flatMap((file) =>
      selectors(readFileSync(file, 'utf8'))
        .filter((s) => pattern.test(s))
        .map((s) => `${relative(pagesDir, file)}: ${s}`),
    );
  }

  it('ReadonlyInputLeak_page_css_never_targets_a_bare_readonly_input', () => {
    expect(offendersFor(unscopedReadonly)).toEqual([]);
  });

  it('SectionHeadingLeak_page_css_never_targets_a_bare_ch_class', () => {
    expect(offendersFor(unscopedCh)).toEqual([]);
  });

  // The kit .ch owns the heading reset, so a card heading is flush whichever element renders it
  // (Jobs history uses <h2 class="ch">, the browser default margin would otherwise show).
  it('KitCardHeading_ch_rule_resets_margin', () => {
    const kit = readFileSync(resolve(process.cwd(), 'src/ui/kit.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');
    const rule = /(?:^|\})\s*\.ch\s*\{([^}]*)\}/.exec(kit);
    expect(rule?.[1]).toMatch(/margin:\s*0\s*;/);
  });
});
