/** S-9: someone changed the quote first; nothing was saved. */
export function ConflictBanner({ onShowLatest }: { onShowLatest: () => void }) {
  return (
    <div className="notice notice-warn conflict" role="alert">
      <div>
        <b>Bu teklif siz bakarken değişti.</b> İşleminiz kaydedilmedi; güncel hali görüp yeniden deneyin.
      </div>
      <button type="button" className="btn-primary btn-sm" onClick={onShowLatest}>
        Güncel hali göster
      </button>
    </div>
  );
}
