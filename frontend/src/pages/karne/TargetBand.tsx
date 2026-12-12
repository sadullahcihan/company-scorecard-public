import type { KarneResponse, KarneTarget } from '../../api/types';
import { MISSING, formatMoneyShort } from '../../ui/format';
import { TARGET_BASIS, bandLabel, missingMonthsLine } from './karneFormat';

const LABEL = 'Hedefe göre durum';

/**
 * Hedefe göre durum (spec 0016, requirement 9): the dark band at the top of the Karne for the selected period — target → Tahsil edilen,
 * the percentage, a bar capped at full, what is left or how far the target was passed, and the days left. Every figure is the API's;
 * a response whose percentage does not match its parts is shown as given (AC-11). No link (as spec 0015 Q5).
 */
export function TargetBand({ target, period }: { target: KarneTarget; period: KarneResponse['period'] }) {
  const label = bandLabel(period.key, period.from);

  if (target.state === 'NO_TARGET' || target.state === 'ZERO_TARGET') {
    return (
      <section className="tband tband-none" aria-label={LABEL}>
        <div>
          <div className="lbl">{label} hedefi</div>
          <div className="tfig">{target.state === 'NO_TARGET' ? 'Hedef girilmedi' : 'Hedef ₺0'}</div>
          <div className="tsub">
            Bu dönemde tahsil edilen <b>{formatMoneyShort(target.collected)}</b>
            {target.state === 'NO_TARGET' && ' · Hedefleri kurum sahibi Hedefler menüsünden girer.'}
          </div>
          <div className="tbn">{TARGET_BASIS}</div>
        </div>
        <div className="tpct">{MISSING}</div>
      </section>
    );
  }

  const percent = target.percent ?? 0;
  const filled = Math.min(100, Math.max(0, percent));
  const missing = missingMonthsLine(period.key, target.monthsWithoutTarget);
  let status;
  if (target.state === 'EXCEEDED') status = <b>Hedef {formatMoneyShort(target.exceededBy)} aşıldı</b>;
  else if (target.state === 'REACHED') status = <b>Hedefe ulaşıldı</b>;
  else
    status = (
      <>
        Kalan <b>{formatMoneyShort(target.remaining)}</b>
      </>
    );

  return (
    <section className="tband" aria-label={LABEL}>
      <div>
        <div className="lbl">
          {label} hedefi → tahsil edilen
          {target.changedDuringPeriod && <span className="tband-tag">hedef dönem içinde değişti</span>}
        </div>
        <div className="tfig">
          {formatMoneyShort(target.amount)}
          <span className="tarr" role="img" aria-label="hedef, tahsil edilen">
            →
          </span>
          {formatMoneyShort(target.collected)}
        </div>
      </div>
      <div>
        <div
          className="tbar"
          role="progressbar"
          aria-label="Hedef gerçekleşme"
          aria-valuemin={0}
          aria-valuemax={100}
          aria-valuenow={filled}
          aria-valuetext={`yüzde ${percent}`}
        >
          <span style={{ width: `${filled}%` }} />
        </div>
        <div className="tsub">
          {status} · {missing ?? `${target.daysLeft} gün kaldı (bugün dahil)`}
        </div>
        <div className="tbn">{TARGET_BASIS}</div>
      </div>
      <div className="tpct">
        %{percent}
        <small>gerçekleşme</small>
      </div>
    </section>
  );
}

/** The loading band: dark, with skeleton bars (mockup tab 19). */
export function TargetBandSkeleton() {
  return (
    <section className="tband" aria-busy="true" aria-label={LABEL}>
      <div>
        <div className="lbl">{LABEL}</div>
        <div className="sk" style={{ width: '80%', height: 28 }} />
      </div>
      <div>
        <div className="sk" style={{ height: 12 }} />
        <div className="sk" style={{ width: '60%' }} />
      </div>
      <div className="sk" style={{ width: 80, height: 30 }} />
    </section>
  );
}
