import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { render, screen } from '@testing-library/react';
import { afterEach, describe, expect, it } from 'vitest';

// Vitest runs from frontend/; jsdom's import.meta.url is not a file URL.
const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8');
const styles = read('src/styles.css');
const kit = read('src/ui/kit.css');
const BUSY = ".btn[disabled][aria-busy='true']";

/** The declarations of the first rule in `css` whose selector is exactly `selector`. */
function rule(css: string, selector: string): Record<string, string> {
  const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const body = new RegExp(`(?:^|\\n)${escaped}\\s*\\{([^}]*)\\}`).exec(css)?.[1];
  if (body === undefined) throw new Error(`rule ${selector} missing`);
  return Object.fromEntries(
    body
      .replace(/\/\*[\s\S]*?\*\//g, '')
      .split(';')
      .map((line) => line.trim())
      .filter((line) => line.includes(':'))
      .map((line) => [line.slice(0, line.indexOf(':')).trim(), line.slice(line.indexOf(':') + 1).trim()]),
  );
}

function cssFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((name) => {
    const path = join(dir, name);
    if (statSync(path).isDirectory()) return cssFiles(path);
    return name.endsWith('.css') ? [path] : [];
  });
}

afterEach(() => {
  document.head.querySelectorAll('style[data-test]').forEach((node) => node.remove());
});

describe('disabled ghost button (CB-1, CB-2)', () => {
  it('CB1_disabled_ghost_rule_is_grey_with_not_allowed_cursor', () => {
    expect(rule(kit, '.btn.btn-ghost[disabled]')).toEqual({
      background: '#f1f5f9',
      color: '#475569',
      'border-color': '#cbd5e1',
      cursor: 'not-allowed',
    });
  });

  it('CB1_disabled_ghost_rule_outranks_the_disabled_primary_rule', () => {
    // Spec 0018 (R3): the busy look moved to .btn[disabled][aria-busy='true'] (0,3,0). The ghost rule .btn.btn-ghost[disabled]
    // (0,3,0) outranks the plain disabled rule (0,2,0) and, at equal weight, wins over the busy rule because kit.css loads
    // after styles.css (main.tsx), so a ghost button marked busy would still look like the disabled ghost.
    const weight = (selector: string) => (selector.match(/\.[\w-]+|\[[^\]]+\]/g) ?? []).length;
    expect(weight('.btn.btn-ghost[disabled]')).toBeGreaterThan(weight('.btn[disabled]'));
    expect(weight('.btn.btn-ghost[disabled]')).toBeGreaterThanOrEqual(weight(BUSY));
    expect(rule(styles, BUSY).background).toBe('#93c5fd');
    const main = read('src/main.tsx');
    expect(main.indexOf("import './ui/kit.css'")).toBeGreaterThan(main.indexOf("import './styles.css'"));
  });

  it('CB1_no_hover_rule_applies_to_a_disabled_button', () => {
    expect(styles).toContain('.btn:hover:not([disabled])');
    expect(kit).toContain('.btn-ghost:hover:not([disabled])');
    expect(kit).toContain('.btn-danger:hover:not([disabled])');
    expect(`${styles}\n${kit}`).not.toMatch(/\.btn[\w.-]*:hover\s*\{/);
  });

  it('CB2_disabled_ghost_renders_grey_with_only_the_shared_styles', () => {
    for (const css of [styles, kit]) {
      const style = document.createElement('style');
      style.setAttribute('data-test', '');
      style.textContent = css;
      document.head.appendChild(style);
    }
    render(
      <button type="button" className="btn btn-ghost btn-auto" disabled>
        Önceki
      </button>,
    );
    const button = screen.getByRole('button', { name: 'Önceki' });
    expect(button).toBeDisabled();
    expect(button).toHaveClass('btn', 'btn-ghost');
    const computed = getComputedStyle(button);
    expect(computed.backgroundColor).toBe('rgb(241, 245, 249)');
    expect(computed.cursor).toBe('not-allowed');
  });

  it('CB2_no_page_stylesheet_styles_disabled_ghost_buttons', () => {
    const offenders = cssFiles(resolve(process.cwd(), 'src/pages')).filter((file) =>
      /btn-ghost\[disabled\]/.test(readFileSync(file, 'utf8')),
    );
    expect(offenders).toEqual([]);
  });
});

describe('other button rules keep their values (PB-1)', () => {
  it('PB1_primary_ghost_and_danger_rules_keep_their_values', () => {
    expect(rule(styles, BUSY)).toEqual({ background: '#93c5fd', color: '#fff', cursor: 'progress' });
    expect(rule(styles, '.btn:hover:not([disabled])').background).toBe('var(--blue-ink)');
    expect(rule(kit, '.btn-ghost')).toMatchObject({ background: '#fff', color: 'var(--ink)' });
    expect(rule(kit, '.btn-ghost:hover:not([disabled])').background).toBe('#f8fafc');
    expect(rule(kit, '.btn-danger').background).toBe('var(--red)');
    expect(rule(kit, '.btn-danger:hover:not([disabled])').background).toBe('#7f1d1d');
  });
});

describe('disabled, not busy, primary and danger buttons (spec 0018, CB-4)', () => {
  const load = () => {
    for (const css of [styles, kit]) {
      const style = document.createElement('style');
      style.setAttribute('data-test', '');
      style.textContent = css;
      document.head.appendChild(style);
    }
  };

  it('CB4_disabled_not_busy_primary_and_danger_are_grey_not_allowed_no_hover', () => {
    expect(rule(styles, '.btn[disabled]')).toEqual({ background: '#e2e8f0', color: '#475569', cursor: 'not-allowed' });
    load();
    render(
      <>
        <button type="button" className="btn btn-auto" disabled>
          Planı kaydet
        </button>
        <button type="button" className="btn btn-auto btn-danger" disabled>
          Pasife al
        </button>
      </>,
    );
    for (const name of ['Planı kaydet', 'Pasife al']) {
      const computed = getComputedStyle(screen.getByRole('button', { name }));
      expect(computed.backgroundColor).toBe('rgb(226, 232, 240)');
      expect(computed.color).toBe('rgb(71, 85, 105)');
      expect(computed.cursor).toBe('not-allowed');
    }
    // No hover colour reaches a disabled button: every hover rule excludes [disabled].
    expect(`${styles}
${kit}`).not.toMatch(/\.btn[\w.-]*:hover\s*\{/);
  });

  it('CB4_busy_marker_keeps_93c5fd_and_progress', () => {
    load();
    render(
      <>
        <button type="button" className="btn btn-auto" disabled aria-busy="true">
          Kaydediliyor…
        </button>
        <button type="button" className="btn btn-auto btn-danger" disabled aria-busy="true">
          Pasife alınıyor…
        </button>
      </>,
    );
    for (const name of ['Kaydediliyor…', 'Pasife alınıyor…']) {
      const computed = getComputedStyle(screen.getByRole('button', { name }));
      expect(computed.backgroundColor).toBe('rgb(147, 197, 253)');
      expect(computed.color).toBe('rgb(255, 255, 255)');
      expect(computed.cursor).toBe('progress');
    }
  });

  it('PB3_ghost_danger_and_disabled_ghost_keep_their_values', () => {
    load();
    render(
      <>
        <button type="button" className="btn btn-auto btn-ghost">
          Vazgeç
        </button>
        <button type="button" className="btn btn-auto btn-danger">
          Sil
        </button>
        <button type="button" className="btn btn-auto btn-ghost" disabled>
          Önceki
        </button>
        <button type="button" className="btn btn-auto btn-ghost" disabled aria-busy="true">
          Bekle
        </button>
      </>,
    );
    expect(getComputedStyle(screen.getByRole('button', { name: 'Vazgeç' })).backgroundColor).toBe('rgb(255, 255, 255)');
    // The danger fill is a custom property jsdom does not resolve: the rule itself is pinned in PB1_primary_ghost_and_danger.
    expect(getComputedStyle(screen.getByRole('button', { name: 'Sil' })).backgroundColor).not.toBe(
      'rgb(226, 232, 240)',
    );
    for (const name of ['Önceki', 'Bekle']) {
      const computed = getComputedStyle(screen.getByRole('button', { name }));
      expect(computed.backgroundColor).toBe('rgb(241, 245, 249)');
      expect(computed.cursor).toBe('not-allowed');
    }
  });
});
