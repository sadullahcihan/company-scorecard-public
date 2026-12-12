import type { CSSProperties } from 'react';
import type { KarneResponse } from '../../api/types';
import { formatMoney } from '../../ui/format';
import { bucketLabel } from './karneFormat';

/**
 * The aging split of the open pipeline: label, bar, amount and count per bucket (a page-local pattern, spec 0008).
 * The bar's length is left to CSS (`--v / --t` of the open amount): no figure is computed in TypeScript.
 */
export function AgingCard({ open }: { open: KarneResponse['open'] }) {
  return (
    <div className="card age">
      <div className="ch">Açık hattın yaşı</div>
      {open.count === 0 ? (
        <div className="ar ar-none">
          <span className="small">Açık teklif yok.</span>
        </div>
      ) : (
        open.aging.map((row) => (
          <div key={row.bucket} className="ar" data-bucket={row.bucket}>
            <span>{bucketLabel(row.bucket)}</span>
            <span className="tr" aria-hidden="true">
              {open.amount > 0 && <span style={{ '--v': row.amount, '--t': open.amount } as CSSProperties} />}
            </span>
            <span>
              <b>{formatMoney(row.amount)}</b> · {row.count} teklif
            </span>
          </div>
        ))
      )}
      <div className="ex">
        <span>Geçerlilik tarihi geçen açık teklif</span>
        <span>
          <b>{open.expiredCount}</b> <span className="tag">süresi geçti</span>
        </span>
      </div>
      <div className="sm">
        Yaş: ilk gönderimden bugüne gün. Yalnız Gönderildi ve Revizyonda teklifler; taslaklar sayılmaz.
      </div>
    </div>
  );
}
