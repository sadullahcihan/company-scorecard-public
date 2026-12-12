import { createContext, useContext } from 'react';
import type { Me } from '../api/types';

export type MeState =
  | { readonly status: 'loading' }
  | { readonly status: 'ready'; readonly me: Me }
  | { readonly status: 'error'; readonly httpStatus: number };

export interface MeContextValue {
  readonly state: MeState;
  readonly reload: () => void;
  /** Patches the organization name of a ready state in place (no loading flash, no request); a no-op in any other state. */
  readonly setOrganizationName: (name: string) => void;
  /** Marks a ready identity as no longer required to change its password (spec 0017, review R-6): no loading flash, no request. */
  readonly markPasswordChanged: () => void;
}

export const MeContext = createContext<MeContextValue | null>(null);

export function useMe(): MeContextValue {
  const value = useContext(MeContext);
  if (value === null) throw new Error('useMe must be used inside <MeProvider>');
  return value;
}
