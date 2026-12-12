import { RolePill } from '../components/RolePill';
import { StateCard } from '../components/StateCard';

/** No-permission message with the user's role (docs/design.md, States). */
export function NoPermissionPanel({
  role,
  title = 'Bu sayfayı görüntüleme yetkin yok',
  action,
}: {
  /** The API role name, e.g. "Viewer". */
  role: string;
  title?: string;
  action?: { label: string; onClick: () => void };
}) {
  return (
    <StateCard
      icon="🔒"
      tone="slate"
      title={title}
      action={
        action && (
          <button className="btn btn-auto btn-sm" type="button" onClick={action.onClick}>
            {action.label}
          </button>
        )
      }
    >
      Rolün: <RolePill role={role} />
    </StateCard>
  );
}
