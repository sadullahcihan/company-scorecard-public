import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// Spec 0018 (R2): a primary or danger button that is disabled because a request is in flight looks busy (light blue) only when it is
// marked aria-busy="true"; without the marker the default disabled rule turns it grey in the middle of a save. This source scan fails
// when a primary or danger `.btn` whose `disabled` expression includes a busy/saving/loading flag does not set aria-busy.

const srcDir = resolve(process.cwd(), 'src');

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return sourceFiles(path);
    return name.endsWith('.tsx') && !name.endsWith('.test.tsx') ? [path] : [];
  });
}

/** The text of every opening `<button …>` tag, found by walking the source and ignoring `>` inside `{…}` expressions. */
function buttonTags(source: string): string[] {
  const tags: string[] = [];
  let from = source.indexOf('<button');
  while (from !== -1) {
    let depth = 0;
    let end = from;
    for (; end < source.length; end += 1) {
      const char = source[end];
      if (char === '{') depth += 1;
      else if (char === '}') depth -= 1;
      else if (char === '>' && depth === 0) break;
    }
    tags.push(source.slice(from, end + 1));
    from = source.indexOf('<button', end);
  }
  return tags;
}

const FLAG = /\b(busy|saving|loading|sending|submitting|pending)\b/i;

function disabledExpression(tag: string): string | null {
  const start = tag.indexOf('disabled={');
  if (start === -1) return null;
  let depth = 0;
  for (let i = start + 'disabled='.length; i < tag.length; i += 1) {
    if (tag[i] === '{') depth += 1;
    if (tag[i] === '}') {
      depth -= 1;
      if (depth === 0) return tag.slice(start + 'disabled={'.length, i);
    }
  }
  return null;
}

describe('busy marker scan (spec 0018, CB-4)', () => {
  it('CB4_every_busy_primary_or_danger_button_sets_aria_busy', () => {
    const offenders: string[] = [];
    let scanned = 0;
    for (const file of sourceFiles(srcDir)) {
      for (const tag of buttonTags(readFileSync(file, 'utf8'))) {
        if (!/\bbtn\b/.test(tag) || tag.includes('btn-ghost')) continue;
        const expression = disabledExpression(tag);
        if (expression === null || !FLAG.test(expression)) continue;
        scanned += 1;
        if (!tag.includes('aria-busy')) offenders.push(`${relative(srcDir, file)}: disabled={${expression}}`);
      }
    }
    expect(scanned).toBeGreaterThan(15);
    expect(offenders).toEqual([]);
  });

  it('CB4_the_scan_sees_a_button_that_lacks_the_marker', () => {
    const tags = buttonTags(
      '<button className="btn btn-auto" type="submit" disabled={busy} onClick={() => go()}>Kaydet</button>',
    );
    expect(tags).toHaveLength(1);
    expect(tags[0]).toContain('onClick={() => go()}');
    expect(disabledExpression(tags[0]!)).toBe('busy');
    expect(tags[0]!.includes('aria-busy')).toBe(false);
  });
});
