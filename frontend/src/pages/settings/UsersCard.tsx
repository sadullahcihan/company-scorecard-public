import { useEffect, useRef, useState } from 'react';
import type { OrganizationUser, OrganizationUsers, UsersChanged } from '../../api/organization';
import { expireSession } from '../../auth/session';
import { roleLabel } from '../../auth/roles';
import { RolePill } from '../../components/RolePill';
import { TruncatedText } from '../../components/TruncatedText';
import { ErrorPanel } from '../../ui/ErrorPanel';
import { InfoTag } from '../../ui/InfoTag';
import { FormBanner } from './FormBanner';
import { AddUserDialog } from './users/AddUserDialog';
import { PasswordResetDialog } from './users/PasswordResetDialog';
import { RoleChangeDialog } from './users/RoleChangeDialog';
import { StatusDialog } from './users/StatusDialog';
import { UserActionsMenu, type UserAction } from './users/UserActionsMenu';
import { MESSAGES, RESET_TEXTS, addedLead, bannerTitle } from './users/usersLabels';
import './settings.css';
import './users/users.css';

export type UsersState =
  | { readonly status: 'loading' }
  | { readonly status: 'error' }
  | { readonly status: 'ready'; readonly users: OrganizationUsers };

/** The green banner after a write: its title, and for an addition the line about signing in (mockup tab 7). */
type Banner = { readonly title: string; readonly lead?: string };

type DialogState =
  | { readonly kind: 'add' }
  | { readonly kind: 'role'; readonly user: OrganizationUser }
  | { readonly kind: 'reset'; readonly user: OrganizationUser }
  | { readonly kind: 'deactivate'; readonly user: OrganizationUser }
  | { readonly kind: 'reactivate'; readonly user: OrganizationUser };

function countLine(users: OrganizationUsers): string {
  const base = `${users.count} kullanıcı · ${users.ownerCount} etkin kurum sahibi`;
  return users.deactivatedCount > 0 ? `${base} · ${users.deactivatedCount} pasif` : base;
}

/**
 * Kullanıcılar (spec 0011 list, spec 0012 administration): every user, active first, with an actions menu on every row and "+ Kullanıcı ekle".
 * Loading is a skeleton; an error stays inside this card with its own "Yeniden dene" and the add button disabled. A write answers with the
 * whole list, which replaces the shown one in place; a success shows the green banner. A change to one's own account ends the session.
 */
export function UsersCard({
  state,
  onRetry,
  onChanged,
  onReload,
}: {
  state: UsersState;
  onRetry: () => void;
  /** A write succeeded: the server's whole list replaces the shown one. */
  onChanged: (changed: UsersChanged) => void;
  /** "Listeyi yenile" after a conflict: reload the list. */
  onReload: () => void;
}) {
  const [dialog, setDialog] = useState<DialogState | null>(null);
  const [banner, setBanner] = useState<Banner | null>(null);
  const [newUserId, setNewUserId] = useState<string | null>(null);
  const [resetUserId, setResetUserId] = useState<string | null>(null);
  const [focusRequest, setFocusRequest] = useState<{ id: string; n: number } | null>(null);
  const buttons = useRef(new Map<string, HTMLButtonElement | null>());

  // After an addition, focus goes to the new row's actions button (the dialog would return it to "+ Kullanıcı ekle").
  // A reordered row can lose focus when the list is replaced, so every success puts focus back on the changed user's button.
  useEffect(() => {
    if (focusRequest !== null) buttons.current.get(focusRequest.id)?.focus();
  }, [focusRequest]);

  // The reset row is highlighted only briefly (spec 0019, requirement 9).
  useEffect(() => {
    if (resetUserId === null) return;
    const timer = setTimeout(() => setResetUserId(null), 4000);
    return () => clearTimeout(timer);
  }, [resetUserId]);

  function finished(changed: UsersChanged, describe: (user: OrganizationUser) => Banner, self: boolean) {
    setDialog(null);
    if (self) {
      // Their role or status changed: the session ends on the next request, so end it now (spec 0012, requirement 7).
      expireSession();
      return;
    }
    const row = changed.items.find((user) => user.id === changed.changedUserId);
    onChanged(changed);
    setFocusRequest((current) => ({ id: changed.changedUserId, n: (current?.n ?? 0) + 1 }));
    setBanner(row === undefined ? { title: MESSAGES.eventLogged } : describe(row));
  }

  function conflict() {
    setDialog(null);
    onReload();
  }

  const ready = state.status === 'ready';
  return (
    <section className="card sec" aria-labelledby="users-heading">
      <div className="usr-head">
        <h2 className="ch" id="users-heading">
          Kullanıcılar
        </h2>
        <button
          type="button"
          className="btn btn-auto btn-sm"
          disabled={!ready}
          onClick={() => {
            setBanner(null);
            setDialog({ kind: 'add' });
          }}
        >
          + Kullanıcı ekle
        </button>
      </div>
      {state.status === 'loading' && (
        <div className="body" aria-busy="true">
          {[1, 2, 3, 4, 5, 6].map((row) => (
            <div key={row} className="sk" style={{ height: 18, margin: '16px 0' }} />
          ))}
        </div>
      )}
      {state.status === 'error' && (
        <ErrorPanel
          title="Kullanıcılar yüklenemedi"
          message="Kurum bilgileri etkilenmedi. Biraz sonra yeniden dene."
          onRetry={onRetry}
        />
      )}
      {state.status === 'ready' && (
        <>
          {banner !== null && (
            <div className="usr-banner">
              <FormBanner variant="ok" title={banner.title}>
                {banner.lead !== undefined && <span>{banner.lead}</span>} {MESSAGES.eventLogged}
              </FormBanner>
            </div>
          )}
          <div className="ucount" role="status">
            {countLine(state.users)}
          </div>
          <table className="utab">
            <caption className="sr-only">Kurumun kullanıcıları</caption>
            <thead>
              <tr>
                <th scope="col">Kullanıcı</th>
                <th scope="col">Rol</th>
                <th scope="col" className="usr-actcol">
                  <span className="sr-only">İşlemler</span>
                </th>
              </tr>
            </thead>
            <tbody>
              {state.users.items.map((user) => {
                const off = user.status === 'Deactivated';
                const rowClass = [
                  off ? 'usr-row-off' : '',
                  user.id === newUserId ? 'usr-row-new' : '',
                  user.id === resetUserId ? 'usr-row-hl' : '',
                ]
                  .join(' ')
                  .trim();
                return (
                  <tr key={user.id} className={rowClass === '' ? undefined : rowClass}>
                    <td className="nm">
                      <div className="usr-name">
                        {user.fullName}
                        {user.isCurrentUser && <InfoTag>siz</InfoTag>}
                        {user.id === newUserId && <InfoTag>yeni</InfoTag>}
                      </div>
                      <div className="usr-email">
                        <TruncatedText text={user.email} />
                      </div>
                    </td>
                    <td className="usr-role-cell">
                      <RolePill role={user.role} />
                      {off && <span className="pill p-slate usr-off">PASİF</span>}
                    </td>
                    <td className="usr-act">
                      <UserActionsMenu
                        user={user}
                        buttonRef={(element) => {
                          buttons.current.set(user.id, element);
                        }}
                        onSelect={(action: UserAction) => {
                          setBanner(null);
                          setResetUserId(null);
                          setDialog({ kind: action, user });
                        }}
                      />
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </>
      )}

      {dialog?.kind === 'add' && (
        <AddUserDialog
          onClose={() => setDialog(null)}
          onAdded={(changed) => {
            setNewUserId(changed.changedUserId);
            finished(
              changed,
              (row) => ({ title: bannerTitle.added(row.fullName), lead: addedLead(roleLabel(row.role)) }),
              false,
            );
          }}
        />
      )}
      {dialog?.kind === 'role' && (
        <RoleChangeDialog
          user={dialog.user}
          onClose={() => setDialog(null)}
          onConflict={conflict}
          onChanged={(changed) =>
            finished(
              changed,
              (row) => ({ title: bannerTitle.role(row.fullName, roleLabel(row.role)) }),
              dialog.user.isCurrentUser,
            )
          }
        />
      )}
      {dialog?.kind === 'reset' && (
        <PasswordResetDialog
          user={dialog.user}
          onClose={() => setDialog(null)}
          onConflict={conflict}
          onChanged={(changed) => {
            setResetUserId(changed.changedUserId);
            finished(
              changed,
              (row) => ({ title: bannerTitle.reset(row.fullName), lead: RESET_TEXTS.bannerLead }),
              false,
            );
          }}
        />
      )}
      {(dialog?.kind === 'deactivate' || dialog?.kind === 'reactivate') && (
        <StatusDialog
          mode={dialog.kind}
          user={dialog.user}
          onClose={() => setDialog(null)}
          onConflict={conflict}
          onChanged={(changed) =>
            finished(
              changed,
              (row) => ({
                title:
                  dialog.kind === 'deactivate'
                    ? bannerTitle.deactivated(row.fullName)
                    : bannerTitle.reactivated(row.fullName),
              }),
              dialog.kind === 'deactivate' && dialog.user.isCurrentUser,
            )
          }
        />
      )}
    </section>
  );
}
