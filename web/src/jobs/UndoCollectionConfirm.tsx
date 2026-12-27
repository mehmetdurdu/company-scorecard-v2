import { useEffect, useId, useRef } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatDate, formatTry } from '../format/money';
import { formatPeriod, periodOf } from '../format/period';
import type { JobDetail, RevenueLine } from './api';
import { CollectionBlock } from './CollectDialog';
import { collectionBlockOf, useOrganizationToday, useUndoCollection } from './useCollection';

type Props = {
  job: JobDetail;
  line: RevenueLine;
  onDone: (job: JobDetail) => void;
  onCancel: () => void;
  onShowLatest: () => void;
};

/**
 * S-5: "Tahsilat geri alınsın mı?" — the line goes back to BEKLİYOR; a split line is not merged. A line of a month
 * before this one is said to be written as a past-period correction (BR-12, G3). Escape and "Vazgeç" close it.
 */
export function UndoCollectionConfirm({ job, line, onDone, onCancel, onShowLatest }: Props) {
  const id = useId();
  const today = useOrganizationToday();
  const undo = useUndoCollection(job, onDone);
  const failure = undo.error instanceof ApiError ? undo.error : null;
  const block = collectionBlockOf(failure);
  const first = useRef<HTMLButtonElement>(null);
  // "YYYY-MM" strings order as months do: a period is compared, nothing is computed.
  const pastPeriod = today !== undefined && line.period < periodOf(today);
  useEffect(() => first.current?.focus(), []);

  return (
    <div
      className="notice confirm"
      role="alertdialog"
      aria-labelledby={`${id}-q`}
      aria-describedby={`${id}-d`}
      onKeyDown={(e) => {
        if (e.key === 'Escape' && !undo.isPending) onCancel();
      }}
    >
      <div id={`${id}-q`} className="strong">
        Tahsilat geri alınsın mı?
      </div>
      <p id={`${id}-d`} className="muted small">
        {formatPeriod(line.period)} · {formatTry(line.amount)}
        {line.collectedOn && <> · {formatDate(line.collectedOn)}</>} tahsilatı kaldırılır, satır BEKLİYOR'a
        döner.
        {pastPeriod && <> Geçmiş döneme düştüğü için "geçmiş dönem düzeltmesi" olarak kaydedilir.</>}
      </p>
      <CollectionBlock block={block} failure={failure} onShowLatest={onShowLatest} />
      <div className="actions-end">
        <button
          type="button"
          ref={first}
          className="btn-outline"
          onClick={onCancel}
          disabled={undo.isPending}
        >
          Vazgeç
        </button>
        <button
          type="button"
          className="btn-danger"
          disabled={undo.isPending || block !== null}
          onClick={() => undo.mutate(line.id)}
        >
          {undo.isPending ? 'Geri alınıyor…' : 'Geri al'}
        </button>
      </div>
    </div>
  );
}
