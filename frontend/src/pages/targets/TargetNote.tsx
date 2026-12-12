import { NoteCard } from '../../ui/NoteCard';
import { FEED_TEXT, FEED_TITLE } from './targetsLabels';

/** "Hedef beslemesi": how Tahsil edilen is computed, and that quarter and year targets are sums of months (requirement 2). */
export function TargetNote() {
  return <NoteCard title={FEED_TITLE}>{FEED_TEXT}</NoteCard>;
}
