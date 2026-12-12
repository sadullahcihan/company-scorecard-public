import type { Me } from '../../api/types';
import { roleLabel, upperTr } from '../../auth/roles';
import { ACCOUNT_TEXTS } from './accountLabels';

/** Read-only identity from the shell's `me` (spec 0017, requirement 1): the page loads nothing of its own. */
export function AccountInfoCard({ me }: { me: Me }) {
  return (
    <section className="card sec acct-info" aria-labelledby="acct-info-title">
      <h2 className="ch" id="acct-info-title">
        {ACCOUNT_TEXTS.infoTitle}
      </h2>
      <dl className="acct-kv">
        <div>
          <dt>{ACCOUNT_TEXTS.name}</dt>
          <dd>{me.userName}</dd>
        </div>
        <div>
          <dt>{ACCOUNT_TEXTS.email}</dt>
          <dd>{me.email}</dd>
        </div>
        <div>
          <dt>{ACCOUNT_TEXTS.role}</dt>
          <dd>
            <span className="pill p-slate">{upperTr(roleLabel(me.role))}</span>
          </dd>
        </div>
        <div>
          <dt>{ACCOUNT_TEXTS.organization}</dt>
          <dd>{me.organization.name}</dd>
        </div>
      </dl>
      <p className="acct-note">{ACCOUNT_TEXTS.ownerChanges}</p>
    </section>
  );
}
