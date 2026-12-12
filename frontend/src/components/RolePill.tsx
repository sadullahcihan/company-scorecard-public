import { isOwner, roleLabel, upperTr } from '../auth/roles';

export function RolePill({ role }: { role: string }) {
  return <span className={`pill ${isOwner(role) ? 'p-sky' : 'p-slate'}`}>{upperTr(roleLabel(role))}</span>;
}
