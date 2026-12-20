import { useId, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { lossReasonLabels, type LossReason, type QuoteAction, type QuoteDetail } from './api';

type Outcome = 'Win' | 'Lose' | 'Abandon';

type Props = {
  quote: QuoteDetail;
  saving: boolean;
  error: ApiError | null;
  onSubmit: (action: QuoteAction, lossReason?: LossReason) => void;
  onCancel: () => void;
};

const outcomeLabels: Record<Outcome, string> = {
  Win: 'Kazanıldı',
  Lose: 'Kaybedildi',
  Abandon: 'Vazgeçildi',
};

/** S-8: Kazanıldı · Kaybedildi (reason required) · Vazgeçildi (confirmed). A draft can only be abandoned. */
export function CloseQuoteForm({ quote, saving, error, onSubmit, onCancel }: Props) {
  const id = useId();
  const outcomes: Outcome[] = quote.status === 'Draft' ? ['Abandon'] : ['Win', 'Lose', 'Abandon'];
  const [outcome, setOutcome] = useState<Outcome | null>(outcomes.length === 1 ? 'Abandon' : null);
  const [reason, setReason] = useState<LossReason | ''>('');
  const [reasonMissing, setReasonMissing] = useState(false);
  const [confirming, setConfirming] = useState(false);
  const reasonError = reasonMissing
    ? 'Kaybedilen teklif için neden seçin.'
    : (error?.fields.lossReason?.[0] ?? null);

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (outcome === null) return;
    if (outcome === 'Lose' && reason === '') {
      setReasonMissing(true);
      return;
    }
    if (outcome === 'Abandon' && !confirming) {
      setConfirming(true);
      return;
    }
    onSubmit(outcome, outcome === 'Lose' ? (reason as LossReason) : undefined);
  };

  if (confirming) {
    return (
      <div className="sub-form" role="alertdialog" aria-labelledby={`${id}-confirm`}>
        <div id={`${id}-confirm`} className="small">
          {quote.number}'den vazgeçilsin mi? Kazanma oranına girmez; geri alınamaz.
        </div>
        <div className="actions-end">
          <button type="button" className="btn-outline" onClick={() => setConfirming(false)}>
            İptal
          </button>
          <button type="button" className="btn-danger" disabled={saving} onClick={() => onSubmit('Abandon')}>
            Vazgeçildi olarak kapat
          </button>
        </div>
      </div>
    );
  }

  return (
    <form className="sub-form" aria-label="Sonuçlandır" onSubmit={submit} noValidate>
      <fieldset className="choices">
        <legend>Sonuç</legend>
        {outcomes.map((o) => (
          <label key={o} className={outcome === o ? 'choice checked' : 'choice'}>
            <input
              type="radio"
              name={`${id}-outcome`}
              checked={outcome === o}
              onChange={() => {
                setOutcome(o);
                setReasonMissing(false);
              }}
            />
            {outcomeLabels[o]}
          </label>
        ))}
      </fieldset>
      {outcome === 'Lose' && (
        <div className="field">
          <label htmlFor={`${id}-reason`}>
            Kayıp nedeni <span className="required">(zorunlu)</span>
          </label>
          <select
            id={`${id}-reason`}
            value={reason}
            onChange={(e) => {
              setReason(e.target.value as LossReason | '');
              setReasonMissing(false);
            }}
            aria-invalid={reasonError !== null}
            aria-describedby={reasonError ? `${id}-reason-error` : undefined}
          >
            <option value="">Seçin…</option>
            {(Object.keys(lossReasonLabels) as LossReason[]).map((r) => (
              <option key={r} value={r}>
                {lossReasonLabels[r]}
              </option>
            ))}
          </select>
          {reasonError && (
            <div id={`${id}-reason-error`} className="field-error" role="alert">
              {reasonError}
            </div>
          )}
        </div>
      )}
      {outcome === 'Win' && (
        <div className="notice notice-ok small">
          <b>İş açılışı bekliyor</b> olarak işaretlenir; sözleşme tutarı son sürümün tutarı olur.
        </div>
      )}
      <p className="muted small">Sonuç kesindir: teklif bundan sonra değiştirilemez, revizyon eklenemez.</p>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={saving || outcome === null}>
          {saving ? 'Kaydediliyor…' : 'Sonucu kaydet'}
        </button>
      </div>
    </form>
  );
}
