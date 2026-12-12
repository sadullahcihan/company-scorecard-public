import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// Review 0015 M-1: the Karne cards used the global `.kv` class (styles.css, padding 16px 22px) and inherited its padding.
// Page stylesheets are global in production, so a page component may not reuse a class styles.css or kit.css already owns.
const karneDir = resolve(process.cwd(), 'src/pages/karne');
const globalCss = ['src/styles.css', 'src/ui/kit.css']
  .map((file) => readFileSync(resolve(process.cwd(), file), 'utf8').replace(/\/\*[\s\S]*?\*\//g, ''))
  .join('\n');

// Classes that styles.css / kit.css define as a top-level class selector.
const globalClasses = new Set([...globalCss.matchAll(/(?:^|[\s,}])\.([a-z][\w-]*)/gi)].map((match) => match[1]));

describe('Karne components', () => {
  it('KarneCards_do_not_reuse_a_global_css_class_they_do_not_own', () => {
    // Shared kit classes the cards use on purpose (HeroCard markup and helpers).
    const allowed = new Set(['card', 'hero', 'lbl', 'fig', 'v', 'red', 'subn', 'sr-only', 'sk', 'soonrow']);
    // Spec 0016: SoonCard.tsx is gone (its `soonc` / `tg` with it); the target band is checked the same way.
    const used = ['CashFlowCard.tsx', 'OverdueCard.tsx', 'KarneV2Row.tsx', 'TargetBand.tsx'].flatMap((name) => {
      const source = readFileSync(resolve(karneDir, name), 'utf8');
      return [...source.matchAll(/className=(?:"([^"]*)"|\{`([^`]*)`\})/g)].flatMap((match) =>
        (match[1] ?? match[2] ?? '')
          .replace(/\$\{[^}]*\}/g, ' ')
          .split(/\s+/)
          .filter(Boolean)
          .map((cls) => `${name}: ${cls}`),
      );
    });
    const leaks = used.filter((entry) => {
      const cls = entry.split(': ')[1] ?? '';
      return globalClasses.has(cls) && !allowed.has(cls);
    });
    expect(leaks).toEqual([]);
  });
});
