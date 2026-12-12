import { Dialog } from '../../ui/Dialog';

/** "Başkası değiştirdi" (spec 0006, requirement 6, AC-7): the change was refused, nothing was saved. */
export function ConflictDialog({ onRefresh }: { onRefresh: () => void }) {
  return (
    <Dialog
      open
      role="alertdialog"
      title="Teklif bu arada değişti"
      onClose={onRefresh}
      footer={
        <button className="btn btn-auto btn-sm" type="button" onClick={onRefresh}>
          Teklifi yenile
        </button>
      }
    >
      <div className="alert err" role="alert">
        Bu teklif sen formu açtıktan sonra başka biri tarafından güncellendi. Değişikliğin kaydedilmedi.
      </div>
      <p className="small">Teklifi yenileyip değişikliğini yeniden yap.</p>
    </Dialog>
  );
}
