import { ROUTES } from '../../router/routes';
import { JobDetailPage } from './JobDetailPage';
import { JobsPage } from './JobsPage';

/** `/isler` is the list, `/isler/IS-NNN` the job's detail (loaded by number). */
export function JobsRoute({ path }: { path: string }) {
  const prefix = `${ROUTES.jobs}/`;
  if (!path.startsWith(prefix) || path.length === prefix.length) return <JobsPage />;
  let number = path.slice(prefix.length);
  try {
    number = decodeURIComponent(number);
  } catch {
    // keep the raw text; the API answers 404
  }
  return <JobDetailPage key={number} number={number} />;
}
