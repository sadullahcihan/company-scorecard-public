import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { ApiError, SessionExpiredError } from '../../api/client';
import { saveTargets } from '../../api/targets';
import type { TargetYear } from '../../api/types';
import { MISSING, formatMoney } from '../../ui/format';
import { FormBanner } from '../settings/FormBanner';
import { parseAmount } from './parseAmount';
import { EDIT_HINT, formatAmountInput, formatTableMoney, monthName } from './targetsLabels';

type Banner =
  { readonly kind: 'invalid'; readonly count: number } | { readonly kind: 'conflict' } | { readonly kind: 'failed' };

const SERVER_FIELD = /^months\[(\d+)\]\.amount$/i;

/** The saved targets as the fields start: `250.000`, empty for no target. */
export const initialValues = (data: TargetYear): string[] =>
  data.months.map((month) => (month.target === null ? '' : formatAmountInput(month.target)));

/**
 * The edit form of one year (requirements 4, 5, 7 and 8): twelve amount fields beside last year's and this year's Tahsil edilen,
 * "değişti" per changed field, the typing aid "Girilen toplam" (front-end sum of typed values, labelled "kaydedilmedi"; saved totals
 * always come from the server) and one request for the year. A refused field saves nothing and moves focus to the first one.
 */
export function TargetEditForm({
  data,
  onSaved,
  onCancel,
  onReload,
}: {
  data: TargetYear;
  onSaved: (saved: TargetYear) => void;
  onCancel: () => void;
  /** "Yeniden yükle" after a conflict: the page reads the year again and reopens the form with the current values. */
  onReload: () => void;
}) {
  const headingId = useId();
  const { year } = data;
  const [values, setValues] = useState<string[]>(() => initialValues(data));
  const [errors, setErrors] = useState<Record<number, string>>({});
  const [saving, setSaving] = useState(false);
  const [banner, setBanner] = useState<Banner | null>(null);
  const sending = useRef(false);
  const inputs = useRef<(HTMLInputElement | null)[]>([]);

  const parsed = values.map(parseAmount);
  const typedTotal = parsed.every((p) => p.ok)
    ? formatMoney(parsed.reduce((sum, p) => sum + (p.ok && p.amount !== null ? p.amount : 0), 0))
    : MISSING;

  // Focus moves to the first refused field once the fields are enabled again (a server refusal arrives while they are disabled).
  const pendingFocus = useRef<number | null>(null);
  const focusFirst = (refused: Record<number, string>) => {
    const first = Object.keys(refused)
      .map(Number)
      .sort((a, b) => a - b)[0];
    pendingFocus.current = first ?? null;
    if (!sending.current && first !== undefined) {
      inputs.current[first]?.focus();
      pendingFocus.current = null;
    }
  };
  useEffect(() => {
    if (!saving && pendingFocus.current !== null) {
      inputs.current[pendingFocus.current]?.focus();
      pendingFocus.current = null;
    }
  }, [saving, errors]);

  const change = (index: number, text: string) => {
    setValues((current) => current.map((value, i) => (i === index ? text : value)));
    setErrors((current) => {
      if (!(index in current)) return current;
      const next = { ...current };
      delete next[index];
      return next;
    });
  };

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (sending.current) return;

    const refused: Record<number, string> = {};
    parsed.forEach((p, index) => {
      if (!p.ok) refused[index] = p.message;
    });
    if (Object.keys(refused).length > 0) {
      setErrors(refused);
      setBanner({ kind: 'invalid', count: Object.keys(refused).length });
      focusFirst(refused);
      return;
    }

    sending.current = true;
    setSaving(true);
    setBanner(null);
    try {
      const saved = await saveTargets(year, {
        version: data.version,
        months: parsed.map((p, index) => ({ month: index + 1, amount: p.ok ? p.amount : null })),
      });
      onSaved(saved);
    } catch (error: unknown) {
      if (error instanceof SessionExpiredError) return;
      if (error instanceof ApiError && error.status === 409) {
        setBanner({ kind: 'conflict' });
      } else if (error instanceof ApiError && error.status === 400 && Object.keys(error.fieldErrors).length > 0) {
        const fromServer: Record<number, string> = {};
        for (const [property, messages] of Object.entries(error.fieldErrors)) {
          const match = SERVER_FIELD.exec(property);
          if (match && messages[0] !== undefined) fromServer[Number(match[1])] = messages[0];
        }
        setErrors(fromServer);
        setBanner(
          Object.keys(fromServer).length > 0
            ? { kind: 'invalid', count: Object.keys(fromServer).length }
            : { kind: 'failed' },
        );
        focusFirst(fromServer);
      } else {
        setBanner({ kind: 'failed' });
      }
    } finally {
      sending.current = false;
      setSaving(false);
    }
  }

  return (
    <form className="card tform" aria-labelledby={headingId} noValidate onSubmit={(event) => void submit(event)}>
      <h2 className="ch" id={headingId}>
        {year} hedeflerini düzenle
      </h2>
      <p className="hint2">{EDIT_HINT}</p>
      {banner !== null && (
        <div className="tbanner">
          {banner.kind === 'invalid' && (
            <FormBanner variant="err" title={`${banner.count} ayda hata var.`}>
              Hiçbir şey kaydedilmedi.
            </FormBanner>
          )}
          {banner.kind === 'conflict' && (
            <FormBanner
              variant="warn"
              title={`${year} hedefleri bu arada değişti.`}
              actions={
                <button className="btn btn-auto btn-sm" type="button" onClick={onReload}>
                  Yeniden yükle
                </button>
              }
            >
              Başka bir kurum sahibi senden önce kaydetti. Hiçbir şey kaydedilmedi. Yeniden yükle güncel değerleri açar;
              yazdıkların silinir.
            </FormBanner>
          )}
          {banner.kind === 'failed' && (
            <FormBanner variant="err" title="Kaydedilemedi.">
              Bir sorun oluştu, hedefler değişmedi. Yazdıkların burada duruyor; yeniden dene.
            </FormBanner>
          )}
        </div>
      )}
      <table className="ttab ed">
        <caption className="sr-only">{year} hedefleri, aylık</caption>
        <thead>
          <tr>
            <th scope="col">Ay</th>
            <th scope="col">Hedef (₺)</th>
            <th scope="col">Geçen yıl ({year - 1}) tahsil edilen</th>
            <th scope="col">{year} tahsil edilen</th>
          </tr>
        </thead>
        <tbody>
          {data.months.map((month, index) => {
            const id = `${headingId}-m${month.month}`;
            const errorId = `${id}-err`;
            const error = errors[index];
            const p = parsed[index];
            const changed = p !== undefined && p.ok && p.amount !== month.target;
            return (
              <tr key={month.month} className={error !== undefined ? 'bad' : undefined}>
                <td>
                  <label htmlFor={id}>{monthName(month.month)}</label>
                </td>
                <td>
                  <input
                    ref={(element) => {
                      inputs.current[index] = element;
                    }}
                    id={id}
                    inputMode="numeric"
                    autoComplete="off"
                    value={values[index] ?? ''}
                    disabled={saving}
                    aria-invalid={error !== undefined ? true : undefined}
                    aria-describedby={error !== undefined ? errorId : undefined}
                    onChange={(event) => change(index, event.target.value)}
                  />
                  {changed && error === undefined && <span className="chg">değişti</span>}
                  {error !== undefined && (
                    <div className="err" id={errorId}>
                      {error}
                    </div>
                  )}
                </td>
                <td className="m">{formatTableMoney(month.previousYearCollected)}</td>
                <td className="m">
                  {formatTableMoney(month.collected)}
                  {month.inProgress && ' (devam ediyor)'}
                </td>
              </tr>
            );
          })}
        </tbody>
      </table>
      <div className="formfoot">
        <span className="st">
          Girilen toplam: <b>{typedTotal}</b> · kaydedilmedi
        </span>
        <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled={saving} onClick={onCancel}>
          Vazgeç
        </button>
        <button className="btn btn-auto btn-sm" type="submit" disabled={saving} aria-busy={saving || undefined}>
          {saving && <span className="spin" aria-hidden="true" />}
          {saving ? 'Kaydediliyor…' : 'Kaydet'}
        </button>
      </div>
    </form>
  );
}
