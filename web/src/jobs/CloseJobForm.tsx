import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import type { JobAction, JobDetail } from './api';

type Props = {
  job: JobDetail;
  action: JobAction;
  saving: boolean;
  error: ApiError | null;
  onSubmit: (note?: string) => void;
  onCancel: () => void;
};

/** S-7: "Tamamlandı" and "İptal et" are confirmed; a cancellation may carry a note (2.000 characters at most). */
export function CloseJobForm({ job, action, saving, error, onSubmit, onCancel }: Props) {
  const id = useId();
  const [note, setNote] = useState('');
  const cancel = action === 'Cancel';
  const noteError = error?.fields.note?.[0] ?? null;
  const first = useRef<HTMLTextAreaElement & HTMLButtonElement>(null);
  // The confirmation takes the focus (the button that opened it is gone), so Escape and Tab work at once.
  useEffect(() => first.current?.focus(), []);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    onSubmit(cancel ? note : undefined);
  };

  return (
    <form
      className="sub-form"
      role="alertdialog"
      aria-labelledby={`${id}-question`}
      aria-describedby={`${id}-consequence`}
      onSubmit={submit}
      onKeyDown={(e) => {
        if (e.key === 'Escape') onCancel();
      }}
      noValidate
    >
      <div id={`${id}-question`} className="strong">
        {cancel ? `${job.number} iptal edilsin mi?` : `${job.number} tamamlandı olarak işaretlensin mi?`}
      </div>
      <p id={`${id}-consequence`} className="muted small">
        {cancel
          ? 'İptal geri alınamaz. Kaynak teklif KAZANILDI kalır ve yeniden işe dönüşmez.'
          : 'Tamamlanan iş yeniden açılamaz ve değiştirilemez.'}
      </p>
      {cancel && (
        <div className="field">
          <label htmlFor={`${id}-note`}>
            Not <span className="muted">(isteğe bağlı)</span>
          </label>
          <textarea
            ref={first}
            id={`${id}-note`}
            rows={3}
            value={note}
            onChange={(e) => setNote(e.target.value)}
            aria-invalid={noteError !== null}
            aria-describedby={noteError ? `${id}-note-error` : undefined}
          />
          {noteError && (
            <div id={`${id}-note-error`} className="field-error" role="alert">
              {noteError}
            </div>
          )}
        </div>
      )}
      <div className="actions-end">
        <button type="button" className="btn-outline" ref={cancel ? undefined : first} onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className={cancel ? 'btn-danger' : 'btn-primary btn-sm'} disabled={saving}>
          {saving ? 'Kaydediliyor…' : cancel ? 'İptal et' : 'Tamamlandı'}
        </button>
      </div>
    </form>
  );
}
