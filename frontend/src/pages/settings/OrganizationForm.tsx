import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../../api/client';
import { getOrganizationSettings, updateOrganizationSettings, type OrganizationSettings } from '../../api/organization';
import { useMe } from '../../me/MeContext';
import { FormBanner } from './FormBanner';
import { MonthSelect } from './MonthSelect';
import { ReadOnlyField } from './ReadOnlyField';
import { CURRENCY_TEXT, TIME_ZONE_TEXT } from './settingsLabels';
import './settings.css';

const NAME_MAX = 100;
const NAME_REQUIRED = 'Kurum adı boş olamaz.';
const NAME_TOO_LONG = 'Kurum adı en çok 100 karakter olabilir.';
const UNAVAILABLE = 'Bir sorun oluştu, değişikliklerin kaydedilmedi. Yazdıkların burada duruyor; yeniden dene.';
const FORBIDDEN = 'Bu işlem için yetkin yok.';
const CONFLICT =
  'Başka bir kurum sahibi seninle aynı anda kaydetti. Hiçbir şey kaydedilmedi; yazdıkların burada duruyor.';
const NAME_HINT = 'En çok 100 karakter. Menüde ve raporlarda görünür.';
// Spec 0016 requirement 13: the fiscal-year start is still stored only; the Karne and Hedefler run on the calendar year.
const MONTH_HINT = 'Mali yıl başlangıcı henüz kullanılmıyor: Karne ve Hedefler takvim yılıyla çalışır.';
const TIME_ZONE_HINT = 'Bugün ve dönem sınırları bu saat diliminde hesaplanır.';
const CURRENCY_HINT = 'Tüm tutarlar KDV hariç, tek para birimiyle tutulur.';
const RELOAD_FAILED = 'Güncel değerler yüklenemedi. Biraz sonra yeniden dene.';

type Phase = 'idle' | 'saving' | 'saved' | 'conflict' | 'error';

interface FieldErrors {
  readonly name?: string;
  readonly fiscalYearStartMonth?: string;
}

function nameProblem(name: string): string | undefined {
  const trimmed = name.trim();
  if (trimmed.length === 0) return NAME_REQUIRED;
  if (trimmed.length > NAME_MAX) return NAME_TOO_LONG;
  return undefined;
}

/**
 * Kurum bilgileri (spec 0011, requirements 2–6): name and fiscal-year start month are editable, time zone
 * and currency are shown as facts. Dirty / valid / saving / saved / conflict / error as the mockup tabs 3–8.
 * `settings` is the loaded profile; the form keeps its own saved baseline after a save or a reload.
 */
export function OrganizationForm({ settings }: { settings: OrganizationSettings }) {
  const { setOrganizationName } = useMe();
  const ids = useId();
  const nameId = `${ids}-name`;
  const nameHintId = `${ids}-name-hint`;
  const nameErrorId = `${ids}-name-error`;
  const monthLabelId = `${ids}-month-label`;
  const monthErrorId = `${ids}-month-error`;
  const monthHintId = `${ids}-month-hint`;
  const zoneId = `${ids}-zone`;
  const currencyId = `${ids}-currency`;
  const nameRef = useRef<HTMLInputElement>(null);
  const bannerRef = useRef<HTMLDivElement>(null);
  const sending = useRef(false);

  const [saved, setSaved] = useState(settings);
  const [name, setName] = useState(settings.name);
  const [month, setMonth] = useState(settings.fiscalYearStartMonth);
  const [touched, setTouched] = useState(false);
  const [phase, setPhase] = useState<Phase>('idle');
  const [serverErrors, setServerErrors] = useState<FieldErrors>({});
  const [message, setMessage] = useState<string | null>(null);
  const [nameChanged, setNameChanged] = useState(false);
  const [focusRequest, setFocusRequest] = useState<{ readonly to: 'banner' | 'name'; readonly n: number } | null>(null);

  /** Focus follows the outcome: the banner after a save, a conflict or a failure; the name field after Vazgeç or a reload. */
  useEffect(() => {
    if (focusRequest === null) return;
    (focusRequest.to === 'banner' ? bannerRef.current : nameRef.current)?.focus();
  }, [focusRequest]);

  function moveFocus(to: 'banner' | 'name') {
    setFocusRequest((previous) => ({ to, n: (previous?.n ?? 0) + 1 }));
  }

  const dirty = name.trim() !== saved.name || month !== saved.fiscalYearStartMonth;
  const liveNameError = touched ? nameProblem(name) : undefined;
  const nameError = liveNameError ?? serverErrors.name;
  const monthError = serverErrors.fiscalYearStartMonth;
  const busy = phase === 'saving';
  const canSave = dirty && !busy && phase !== 'conflict' && nameProblem(name) === undefined;
  const canDiscard = dirty && !busy;
  /** Mockup tabs 0–9: only "Kaydediliyor…" and, for a valid unsaved edit, "Kaydedilmemiş değişiklik var". */
  const statusText =
    dirty && phase === 'idle' && nameProblem(name) === undefined && serverErrors.name === undefined
      ? 'Kaydedilmemiş değişiklik var'
      : '';

  function afterEdit() {
    setServerErrors({});
    if (phase === 'saved' || phase === 'error') {
      setPhase('idle');
      setMessage(null);
    }
  }

  function onNameChange(value: string) {
    setName(value);
    setTouched(true);
    afterEdit();
  }

  function onMonthChange(value: number) {
    setMonth(value);
    afterEdit();
  }

  function discard() {
    setName(saved.name);
    setMonth(saved.fiscalYearStartMonth);
    setTouched(false);
    setServerErrors({});
    if (phase !== 'conflict') setPhase('idle');
    setMessage(null);
    moveFocus('name');
  }

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (sending.current || !canSave) return;
    sending.current = true;
    setPhase('saving');
    setMessage(null);
    setServerErrors({});
    const previousName = saved.name;
    try {
      const response = await updateOrganizationSettings({
        name: name.trim(),
        fiscalYearStartMonth: month,
        version: saved.version,
      });
      setSaved(response);
      setName(response.name);
      setMonth(response.fiscalYearStartMonth);
      setTouched(false);
      setNameChanged(response.name !== previousName);
      setPhase('saved');
      moveFocus('banner');
      setOrganizationName(response.name);
    } catch (error) {
      handleFailure(error);
    } finally {
      sending.current = false;
    }
  }

  function handleFailure(error: unknown) {
    if (error instanceof ApiError && error.status === 409) {
      setPhase('conflict');
      moveFocus('banner');
      return;
    }
    if (error instanceof ApiError && error.status === 400) {
      const fields: { name?: string; fiscalYearStartMonth?: string } = {};
      const name = error.fieldErrors['name']?.[0];
      const monthMessage = error.fieldErrors['fiscalYearStartMonth']?.[0];
      if (name !== undefined) fields.name = name;
      if (monthMessage !== undefined) fields.fiscalYearStartMonth = monthMessage;
      setServerErrors(fields);
      const other = error.fieldErrors['version']?.[0] ?? (Object.keys(fields).length === 0 ? error.detail : null);
      setMessage(other ?? null);
      setPhase(other === null || other === undefined ? 'idle' : 'error');
      if (fields.name !== undefined) setTimeout(() => nameRef.current?.focus(), 0);
      return;
    }
    setMessage(error instanceof ApiError && error.status === 403 ? FORBIDDEN : UNAVAILABLE);
    setPhase('error');
    moveFocus('banner');
  }

  async function loadCurrent() {
    setPhase('saving');
    try {
      const current = await getOrganizationSettings();
      setSaved(current);
      setName(current.name);
      setMonth(current.fiscalYearStartMonth);
      setTouched(false);
      setServerErrors({});
      setMessage(null);
      setPhase('idle');
      moveFocus('name');
    } catch {
      setMessage(RELOAD_FAILED);
      setPhase('conflict');
      moveFocus('banner');
    }
  }

  return (
    <section className="card sec" aria-labelledby={`${ids}-heading`}>
      <h2 className="ch" id={`${ids}-heading`}>
        Kurum bilgileri
      </h2>
      <form className="body" onSubmit={(event) => void submit(event)} noValidate>
        {phase === 'saved' && (
          <FormBanner ref={bannerRef} variant="ok" title="Kurum bilgileri kaydedildi.">
            {nameChanged
              ? 'Kurum adı menüde güncellendi; değişiklik olay kaydına yazıldı.'
              : 'Değişiklik olay kaydına yazıldı.'}
          </FormBanner>
        )}
        {phase === 'conflict' && (
          <FormBanner
            ref={bannerRef}
            variant="warn"
            title="Kurum bilgileri bu arada değişti."
            actions={
              <button
                className="btn btn-auto btn-sm"
                type="button"
                disabled={busy}
                aria-busy={busy || undefined}
                onClick={() => void loadCurrent()}
              >
                Güncel değerleri yükle
              </button>
            }
          >
            {message ?? CONFLICT}
          </FormBanner>
        )}
        {phase === 'error' && message !== null && (
          <FormBanner ref={bannerRef} variant="err" title="Kaydedilemedi.">
            {message}
          </FormBanner>
        )}

        <div className="fld">
          <label htmlFor={nameId}>Kurum adı</label>
          <input
            ref={nameRef}
            id={nameId}
            type="text"
            value={name}
            disabled={busy}
            maxLength={NAME_MAX}
            autoComplete="organization"
            aria-invalid={nameError !== undefined ? true : undefined}
            aria-describedby={nameError !== undefined ? nameErrorId : nameHintId}
            onChange={(event) => onNameChange(event.target.value)}
          />
          {nameError !== undefined ? (
            <div className="err" id={nameErrorId}>
              {nameError}
            </div>
          ) : (
            <div className="hint" id={nameHintId}>
              {NAME_HINT}
            </div>
          )}
        </div>

        <div className="fld">
          <div className="lbl" id={monthLabelId}>
            Mali yıl başlangıcı
          </div>
          <MonthSelect
            labelId={monthLabelId}
            value={month}
            onChange={onMonthChange}
            disabled={busy}
            describedBy={monthError !== undefined ? `${monthErrorId} ${monthHintId}` : monthHintId}
          />
          {monthError !== undefined && (
            <div className="err" id={monthErrorId}>
              {monthError}
            </div>
          )}
          <div className="hint" id={monthHintId}>
            {MONTH_HINT}
          </div>
        </div>

        <ReadOnlyField id={zoneId} label="Saat dilimi" value={TIME_ZONE_TEXT} hint={TIME_ZONE_HINT} />
        <ReadOnlyField id={currencyId} label="Para birimi" value={CURRENCY_TEXT} hint={CURRENCY_HINT} />

        <div className="ffoot">
          <span className="fstat" aria-live="polite">
            {busy ? 'Kaydediliyor…' : statusText}
          </span>
          <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled={!canDiscard} onClick={discard}>
            Vazgeç
          </button>
          <button className="btn btn-auto btn-sm" type="submit" disabled={!canSave} aria-busy={busy || undefined}>
            {busy ? 'Kaydediliyor…' : 'Kaydet'}
          </button>
        </div>
      </form>
    </section>
  );
}
