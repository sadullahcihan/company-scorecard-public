import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react';
import { ApiError, SessionExpiredError, apiGet } from '../api/client';
import type { Me } from '../api/types';
import { MeContext, type MeState } from './MeContext';

/** Loads `GET /api/me` once per signed-in shell; `reload` retries it. */
export function MeProvider({ children }: { children: ReactNode }) {
  const [attempt, setAttempt] = useState(0);
  const [state, setState] = useState<MeState>({ status: 'loading' });

  useEffect(() => {
    const controller = new AbortController();
    apiGet<Me>('/api/me', controller.signal).then(
      (me) => {
        if (!controller.signal.aborted) setState({ status: 'ready', me });
      },
      (error: unknown) => {
        if (controller.signal.aborted || error instanceof SessionExpiredError) return;
        setState({ status: 'error', httpStatus: error instanceof ApiError ? error.status : 0 });
      },
    );
    return () => controller.abort();
  }, [attempt]);

  const reload = useCallback(() => {
    setState({ status: 'loading' });
    setAttempt((n) => n + 1);
  }, []);

  const setOrganizationName = useCallback((name: string) => {
    setState((current) =>
      current.status === 'ready'
        ? { status: 'ready', me: { ...current.me, organization: { ...current.me.organization, name } } }
        : current,
    );
  }, []);

  const markPasswordChanged = useCallback(() => {
    setState((current) =>
      current.status === 'ready' ? { status: 'ready', me: { ...current.me, passwordChangeRequired: false } } : current,
    );
  }, []);

  const value = useMemo(
    () => ({ state, reload, setOrganizationName, markPasswordChanged }),
    [state, reload, setOrganizationName, markPasswordChanged],
  );
  return <MeContext.Provider value={value}>{children}</MeContext.Provider>;
}
