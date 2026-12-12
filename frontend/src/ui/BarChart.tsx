import { useId } from 'react';
import { MISSING, formatMoneyShort } from './format';

export type ChartMonth = {
  /** Short axis label, e.g. "Eki". */
  label: string;
  /** Full month name for the description and the table, e.g. "Ekim". */
  name: string;
  /** Left out (or null) for a month without a target; unused when the chart is single-series. */
  target?: number | null;
  actual: number | null;
};

// Token colours (docs/design.md): target grey, actual blue.
const TARGET_FILL = '#cbd5e1';
const ACTUAL_FILL = '#2563eb';

const WIDTH = 620;
/** The two-series chart (target and actual) keeps its 260px frame; the single-series Karne chart is drawn at the 230px of mockup 0015 (spec 0018, CB-15). */
const HEIGHT = 260;
const SINGLE_HEIGHT = 230;
const LEFT = 50;
const RIGHT = 610;
const TOP = 20;
const BASE = 220;
/** Distance between the baseline and the frame's bottom edge (axis labels). */
const LABEL_ROOM = 40;
const BAR = 44;
const GAP = 6;
const SINGLE_BAR = 32;
/** Narrow-slot pair (spec 0016 mockup: 12 months, 17px bars side by side): bar gap and the share of the slot the pair fills. */
const NARROW_GAP = 2;
const NARROW_FILL = 0.75;

/**
 * Bar width and gap of a target/actual pair in a month slot `group` px wide. Wide slots (a quarter)
 * keep the 44px bars and 6px gap; narrower slots (a year of 12 months) scale the bars down so the pair
 * fills 3/4 of its slot and never runs into the neighbouring month or the axis labels.
 */
function pairGeometry(group: number): { bar: number; gap: number } {
  if (2 * BAR + GAP <= group * NARROW_FILL) return { bar: BAR, gap: GAP };
  return { bar: Math.max(1, (group * NARROW_FILL - NARROW_GAP) / 2), gap: NARROW_GAP };
}

/** A round axis step (1, 2 or 5 × 10ⁿ) giving at most four intervals up to `max`. */
function axisStep(max: number): number {
  const rough = max / 4;
  const magnitude = 10 ** Math.floor(Math.log10(rough));
  return [1, 2, 5, 10].map((m) => m * magnitude).find((step) => step >= rough) ?? 10 * magnitude;
}

const has = (value: number | null | undefined): value is number =>
  value !== null && value !== undefined && Number.isFinite(value);

/**
 * Target vs actual bars per month, own SVG (no chart library), with a title, a text description
 * and a "Tablo olarak göster" table alternative listing the same values (spec 0007, Requirement 5).
 * With `showTarget={false}` it is a single series (spec 0008): one centred bar per month, and the legend,
 * description and table name only `actualLabel`. The defaults draw exactly the chart of spec 0007.
 */
export function BarChart({
  title,
  months,
  footnote,
  empty,
  format = formatMoneyShort,
  showTarget = true,
  actualLabel = 'Gerçekleşen',
}: {
  title: string;
  months: ChartMonth[];
  footnote?: string;
  empty: { title: string; message: string };
  format?: (value: number) => string;
  /** False draws the actual series only (no target bar, legend entry, table column or description words). */
  showTarget?: boolean;
  /** Name of the actual series in the legend, the description, the table and the chart title. */
  actualLabel?: string;
}) {
  const id = useId();
  const values = months.flatMap((m) => (showTarget ? [m.target, m.actual] : [m.actual])).filter(has);

  if (values.length === 0) {
    return (
      <div className="card chart">
        <div className="ch">{title}</div>
        <div className="table-empty">
          <h3>{empty.title}</h3>
          <p>{empty.message}</p>
        </div>
      </div>
    );
  }

  const step = axisStep(Math.max(...values, 1));
  const top = Math.ceil(Math.max(...values) / step) * step || step;
  const ticks = Array.from({ length: Math.round(top / step) + 1 }, (_, i) => i * step);
  const height = showTarget ? HEIGHT : SINGLE_HEIGHT;
  const base = showTarget ? BASE : SINGLE_HEIGHT - LABEL_ROOM;
  const scale = (value: number) => ((base - TOP) * value) / top;
  const group = (RIGHT - LEFT) / months.length;
  const { bar: pairBar, gap: pairGap } = pairGeometry(group);
  const shown = (value: number | null | undefined) => (has(value) ? format(value) : MISSING);
  const description = `${months
    .map((m) =>
      showTarget
        ? `${m.name} hedef ${shown(m.target)}, gerçekleşen ${has(m.actual) ? format(m.actual) : 'henüz yok'}`
        : `${m.name} ${actualLabel.toLocaleLowerCase('tr-TR')} ${has(m.actual) ? format(m.actual) : 'henüz yok'}`,
    )
    .join('; ')}.`;
  const chartTitle = showTarget ? 'Hedef ve gerçekleşen, aylık' : `${actualLabel} tutar, aylık`;

  return (
    <div className="card chart">
      <div className="ch">{title}</div>
      <svg
        viewBox={`0 0 ${WIDTH} ${height}`}
        width={WIDTH}
        height={height}
        role="img"
        aria-labelledby={`${id}-title`}
        aria-describedby={`${id}-desc`}
      >
        <title id={`${id}-title`}>{chartTitle}</title>
        <desc id={`${id}-desc`}>{description}</desc>
        {ticks.map((tick) => (
          <g key={tick} aria-hidden="true">
            <line x1={LEFT} x2={RIGHT} y1={base - scale(tick)} y2={base - scale(tick)} stroke="#e2e8f0" />
            <text x={LEFT - 8} y={base - scale(tick) + 4} textAnchor="end" fontSize="12" fill="#64748b">
              {tick === 0 ? '0' : format(tick)}
            </text>
          </g>
        ))}
        {months.map((m, i) => {
          const x = LEFT + i * group + (group - (2 * pairBar + pairGap)) / 2;
          if (!showTarget) {
            const single = LEFT + i * group + (group - SINGLE_BAR) / 2;
            return (
              <g key={m.label} data-month={m.label}>
                {has(m.actual) && (
                  <rect
                    data-series="actual"
                    x={single}
                    y={base - scale(m.actual)}
                    width={SINGLE_BAR}
                    height={scale(m.actual)}
                    fill={ACTUAL_FILL}
                    rx="3"
                  />
                )}
                <text x={single + SINGLE_BAR / 2} y={base + 22} textAnchor="middle" fontSize="13" fill="#0f172a">
                  {m.label}
                </text>
              </g>
            );
          }
          return (
            <g key={m.label} data-month={m.label}>
              {has(m.target) && (
                <rect
                  data-series="target"
                  x={x}
                  y={base - scale(m.target)}
                  width={pairBar}
                  height={scale(m.target)}
                  fill={TARGET_FILL}
                  rx="3"
                />
              )}
              {has(m.actual) && (
                <rect
                  data-series="actual"
                  x={x + pairBar + pairGap}
                  y={base - scale(m.actual)}
                  width={pairBar}
                  height={scale(m.actual)}
                  fill={ACTUAL_FILL}
                  rx="3"
                />
              )}
              <text x={x + pairBar + pairGap / 2} y={base + 22} textAnchor="middle" fontSize="13" fill="#0f172a">
                {m.label}
              </text>
            </g>
          );
        })}
      </svg>
      <div className="legend">
        {showTarget && (
          <span>
            <i aria-hidden="true" style={{ background: TARGET_FILL }} />
            Hedef
          </span>
        )}
        <span>
          <i aria-hidden="true" style={{ background: ACTUAL_FILL }} />
          {actualLabel}
        </span>
        {footnote && <span className="footnote">{footnote}</span>}
      </div>
      <details>
        <summary>Tablo olarak göster</summary>
        <table className="data-table">
          <caption className="sr-only">{title}</caption>
          <thead>
            <tr>
              <th scope="col">Ay</th>
              {showTarget && <th scope="col">Hedef</th>}
              <th scope="col">{actualLabel}</th>
            </tr>
          </thead>
          <tbody>
            {months.map((m) => (
              <tr key={m.label}>
                <td>{m.name}</td>
                {showTarget && <td className="amt">{shown(m.target)}</td>}
                <td className="amt">{shown(m.actual)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </div>
  );
}
