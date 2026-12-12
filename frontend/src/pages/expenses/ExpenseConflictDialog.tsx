import { Dialog } from '../../ui/Dialog';

const TEXTS = {
  expense: {
    title: 'Gider bu arada değişti',
    message: 'Bu gider sen formu açtıktan sonra başka biri tarafından güncellendi. Değişikliğin kaydedilmedi.',
    hint: 'Gideri yenileyip değişikliğini yeniden yap.',
    action: 'Gideri yenile',
  },
  category: {
    title: 'Kategori bu arada değişti',
    message: 'Bu kategori sen listeyi açtıktan sonra başka biri tarafından güncellendi. Değişikliğin kaydedilmedi.',
    hint: 'Listeyi yenileyip değişikliğini yeniden yap.',
    action: 'Listeyi yenile',
  },
} as const;

/** "Başkası değiştirdi" (spec 0010, requirement 9, AC-10): the change was refused, nothing was saved. */
export function ExpenseConflictDialog({
  subject = 'expense',
  onRefresh,
}: {
  subject?: 'expense' | 'category';
  onRefresh: () => void;
}) {
  const text = TEXTS[subject];
  return (
    <Dialog
      open
      role="alertdialog"
      title={text.title}
      onClose={onRefresh}
      footer={
        <button className="btn btn-auto btn-sm" type="button" onClick={onRefresh}>
          {text.action}
        </button>
      }
    >
      <div className="alert err" role="alert">
        {text.message}
      </div>
      <p className="small">{text.hint}</p>
    </Dialog>
  );
}
