import { MISSING } from './format';

export type HeroState = 'filled' | 'loading' | 'empty';

/**
 * Hero figure card (docs/design.md, Hero figures): label, figure, sub line; the dark variant carries
 * a progress bar announced with its value; an alarm figure is red. Figures arrive formatted.
 */
export function HeroCard({
  label,
  figure,
  sub,
  dark = false,
  alarm = false,
  progress,
  state = 'filled',
}: {
  label: string;
  figure?: string;
  sub?: string;
  dark?: boolean;
  alarm?: boolean;
  /** Percent achieved (may exceed 100) and the bar's accessible label. */
  progress?: { value: number; label: string };
  state?: HeroState;
}) {
  const percent = progress ? Math.round(progress.value) : 0;
  const shown = Math.min(100, Math.max(0, percent));
  return (
    <div className={`card hero${dark ? ' dark' : ''}`} aria-busy={state === 'loading' || undefined}>
      <div className="lbl">{label}</div>
      {state === 'loading' && (
        <>
          <div className="sk sk-fig" />
          <div className="sk sk-sub" />
        </>
      )}
      {state === 'empty' && (
        <>
          <div className="fig">{MISSING}</div>
          <div className="subn">henüz veri yok</div>
        </>
      )}
      {state === 'filled' && (
        <>
          <div className={`fig v${alarm ? ' red' : ''}`}>{figure ?? MISSING}</div>
          {sub && <div className="subn">{sub}</div>}
          {progress && (
            <div
              className="prog"
              role="progressbar"
              aria-label={`${progress.label} %${percent}`}
              aria-valuemin={0}
              aria-valuemax={100}
              aria-valuenow={shown}
              aria-valuetext={`%${percent}`}
            >
              <span style={{ width: `${shown}%` }} />
            </div>
          )}
        </>
      )}
    </div>
  );
}
