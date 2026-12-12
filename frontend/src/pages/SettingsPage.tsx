import { useCallback, useEffect, useState } from 'react';
import { ApiError, SessionExpiredError } from '../api/client';
import {
  getOrganizationSettings,
  getOrganizationUsers,
  type OrganizationSettings,
  type UsersChanged,
} from '../api/organization';
import { isOwner } from '../auth/roles';
import { RolePill } from '../components/RolePill';
import { StateCard } from '../components/StateCard';
import { useMe } from '../me/MeContext';
import { navigate } from '../router/router';
import { ROUTES } from '../router/routes';
import { CategoriesCard } from './settings/CategoriesCard';
import { OrganizationForm } from './settings/OrganizationForm';
import { PAGE_SUBTITLE } from './settings/settingsLabels';
import { SettingsSkeleton } from './settings/SettingsSkeleton';
import { UsersCard, type UsersState } from './settings/UsersCard';
import './settings/settings.css';

function NoPermission({ role }: { role: string | null }) {
  return (
    <StateCard
      icon="🔒"
      tone="slate"
      title="Bu sayfayı görüntüleme yetkin yok"
      headingLevel={1}
      action={
        <button className="btn btn-auto" type="button" onClick={() => navigate(ROUTES.karne)}>
          Karne&apos;ye dön
        </button>
      }
    >
      Ayarlar yalnız kurum sahibine açık.
      {role !== null && (
        <>
          {' Rolün: '}
          <RolePill role={role} />
        </>
      )}
    </StateCard>
  );
}

/** The heading stays (h1 "Ayarlar"), so the page keeps its name in every state; the error card sits under it. */
function PageError({ onRetry }: { onRetry: () => void }) {
  return (
    <>
      <h1 className="page-title">Ayarlar</h1>
      <p className="psub">{PAGE_SUBTITLE}</p>
      <StateCard
        icon="!"
        tone="red"
        title="Ayarlar şu an yüklenemedi"
        role="alert"
        action={
          <button className="btn btn-auto" type="button" onClick={onRetry}>
            Yeniden dene
          </button>
        }
      >
        Biraz sonra yeniden dene. Sorun sürerse kurum sahibine haber ver.
      </StateCard>
    </>
  );
}

type SettingsState =
  | { readonly status: 'loading' }
  | { readonly status: 'error'; readonly httpStatus: number }
  | { readonly status: 'ready'; readonly settings: OrganizationSettings };

/** The Owner's Ayarlar: the profile (page-level load/error) and the user list (its own error), loaded independently. */
function OwnerSettings() {
  const [settings, setSettings] = useState<SettingsState>({ status: 'loading' });
  const [settingsAttempt, setSettingsAttempt] = useState(0);
  const [users, setUsers] = useState<UsersState>({ status: 'loading' });
  const [usersAttempt, setUsersAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    getOrganizationSettings(controller.signal).then(
      (loaded) => {
        if (!controller.signal.aborted) setSettings({ status: 'ready', settings: loaded });
      },
      (error: unknown) => {
        if (controller.signal.aborted || error instanceof SessionExpiredError) return;
        setSettings({ status: 'error', httpStatus: error instanceof ApiError ? error.status : 0 });
      },
    );
    return () => controller.abort();
  }, [settingsAttempt]);

  useEffect(() => {
    const controller = new AbortController();
    getOrganizationUsers(controller.signal).then(
      (loaded) => {
        if (!controller.signal.aborted) setUsers({ status: 'ready', users: loaded });
      },
      (error: unknown) => {
        if (controller.signal.aborted || error instanceof SessionExpiredError) return;
        setUsers({ status: 'error' });
      },
    );
    return () => controller.abort();
  }, [usersAttempt]);

  // A write answered with the whole list: it replaces the shown one in place (no loading flash).
  const usersChanged = useCallback((changed: UsersChanged) => setUsers({ status: 'ready', users: changed }), []);
  // "Listeyi yenile" after a conflict: read the list again without blanking the card.
  const reloadUsers = useCallback(() => {
    getOrganizationUsers().then(
      (loaded) => setUsers({ status: 'ready', users: loaded }),
      (error: unknown) => {
        if (error instanceof SessionExpiredError) return;
        setUsers({ status: 'error' });
      },
    );
  }, []);

  const retrySettings = useCallback(() => {
    setSettings({ status: 'loading' });
    setSettingsAttempt((n) => n + 1);
  }, []);
  const retryUsers = useCallback(() => {
    setUsers({ status: 'loading' });
    setUsersAttempt((n) => n + 1);
  }, []);

  if (settings.status === 'loading') return <SettingsSkeleton />;
  if (settings.status === 'error') {
    return settings.httpStatus === 403 ? <NoPermission role={null} /> : <PageError onRetry={retrySettings} />;
  }

  return (
    <>
      <h1 className="page-title">Ayarlar</h1>
      <p className="psub">{PAGE_SUBTITLE}</p>
      <div className="set-layout">
        <div className="set-col">
          <OrganizationForm settings={settings.settings} />
          <CategoriesCard />
        </div>
        <UsersCard state={users} onRetry={retryUsers} onChanged={usersChanged} onReload={reloadUsers} />
      </div>
    </>
  );
}

/** Ayarlar — Owner: profile form, user list with its administration (specs 0011, 0012) and category link; every other role (and an API 403): no permission. */
export function SettingsPage() {
  const { state, reload } = useMe();

  if (state.status === 'loading') return <SettingsSkeleton />;

  if (state.status === 'error') {
    if (state.httpStatus === 403) return <NoPermission role={null} />;
    return <PageError onRetry={reload} />;
  }

  if (!isOwner(state.me.role)) return <NoPermission role={state.me.role} />;

  return <OwnerSettings />;
}
