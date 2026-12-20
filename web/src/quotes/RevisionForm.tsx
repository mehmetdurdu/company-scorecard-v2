import { useId, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { formatTry, parseTryInput } from '../format/money';
import type { QuoteDetail } from './api';

type Props = {
  quote: QuoteDetail;
  saving: boolean;
  error: ApiError | null;
  onSubmit: (amount: string, scopeNote: string) => void;
  onCancel: () => void;
};

/** S-7: the next revision. Previous ones never change; the new one becomes the current amount. */
export function RevisionForm({ quote, saving, error, onSubmit, onCancel }: Props) {
  const id = useId();
  const [amount, setAmount] = useState('');
  const [scopeNote, setScopeNote] = useState('');
  const [localError, setLocalError] = useState<string | null>(null);
  const next = `R${quote.revisions.length}`;
  const amountError = localError ?? error?.fields.amount?.[0] ?? null;
  const noteError = error?.fields.scopeNote?.[0] ?? null;

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const parsed = parseTryInput(amount);
    if (parsed === null) {
      setLocalError('Tutar bir sayı olmalı (ör. 380.000).');
      return;
    }
    setLocalError(null);
    onSubmit(parsed, scopeNote.trim());
  };

  return (
    <form className="sub-form" aria-label="Revizyon ekle" onSubmit={submit} noValidate>
      <div className="small">
        Yeni sürüm: <b>{next}</b> · geçerli {quote.currentRevision} {formatTry(quote.currentAmount)}
      </div>
      <div className="field">
        <label htmlFor={`${id}-amount`}>Tutar (KDV hariç, ₺)</label>
        <input
          id={`${id}-amount`}
          inputMode="decimal"
          className="num"
          value={amount}
          onChange={(e) => setAmount(e.target.value)}
          aria-invalid={amountError !== null}
          aria-describedby={amountError ? `${id}-amount-error` : undefined}
        />
        {amountError && (
          <div id={`${id}-amount-error`} className="field-error" role="alert">
            {amountError}
          </div>
        )}
      </div>
      <div className="field">
        <label htmlFor={`${id}-note`}>Kapsam notu</label>
        <textarea
          id={`${id}-note`}
          rows={3}
          value={scopeNote}
          onChange={(e) => setScopeNote(e.target.value)}
          aria-invalid={noteError !== null}
          aria-describedby={noteError ? `${id}-note-error` : undefined}
        />
        {noteError && (
          <div id={`${id}-note-error`} className="field-error" role="alert">
            {noteError}
          </div>
        )}
      </div>
      <p className="muted small">Önceki sürümler değişmez; {next} geçerli tutar olur.</p>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={saving}>
          {saving ? 'Kaydediliyor…' : 'Revizyonu ekle'}
        </button>
      </div>
    </form>
  );
}
