import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useId, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { parseTryInput } from '../format/money';
import { scorecardKey } from '../scorecard/useScorecard';
import { quoteApi, type OpenQuoteInput, type QuoteDetail } from './api';
import { CustomerPicker, type CustomerChoice } from './CustomerPicker';
import { pipelineKey, useAssignableUsers } from './usePipeline';
import { quoteKey } from './useQuote';

type Props = { canChooseOwner: boolean; onSaved: (quote: QuoteDetail) => void; onCancel: () => void };

/** S-6: opens a quote in TASLAK with R0; the number is given on save. */
export function NewQuoteForm({ canChooseOwner, onSaved, onCancel }: Props) {
  const id = useId();
  const client = useQueryClient();
  const [customer, setCustomer] = useState<CustomerChoice>(null);
  const [title, setTitle] = useState('');
  const [amount, setAmount] = useState('');
  const [validUntil, setValidUntil] = useState('');
  const [scopeNote, setScopeNote] = useState('');
  const [contact, setContact] = useState('');
  const [owner, setOwner] = useState('');
  const [local, setLocal] = useState<Record<string, string>>({});
  const [pickerKey, setPickerKey] = useState(0);
  const { data: users = [] } = useAssignableUsers();
  const save = useMutation({
    mutationFn: (input: OpenQuoteInput) => quoteApi.open(input),
    onSuccess: async (quote) => {
      client.setQueryData(quoteKey(quote.id), quote);
      await Promise.all([
        client.invalidateQueries({ queryKey: pipelineKey }),
        client.invalidateQueries({ queryKey: scorecardKey }),
      ]);
      onSaved(quote);
    },
  });
  const failure = save.error instanceof ApiError ? save.error : null;
  const duplicateOf = failure?.code === 'customer/duplicate' ? failure.fields.customerTitle?.[0] : undefined;
  const fieldError = (field: string) =>
    local[field] ?? (duplicateOf ? undefined : failure?.fields[field]?.[0]) ?? null;
  const customerError = fieldError('customer') ?? fieldError('customerTitle');

  const chooseExisting = async (title: string) => {
    const match = (await quoteApi.customers(title)).exactMatch;
    if (!match) return;
    setCustomer({ kind: 'existing', customer: match });
    setPickerKey((k) => k + 1);
    save.reset();
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const errors: Record<string, string> = {};
    if (customer === null) errors.customer = 'Bir müşteri seçin ya da yeni müşteri ekleyin.';
    const parsed = parseTryInput(amount);
    if (parsed === null) errors.amount = 'Tutar bir sayı olmalı (ör. 1.250.000).';
    setLocal(errors);
    if (Object.keys(errors).length > 0 || customer === null || parsed === null) return;
    save.mutate({
      ...(customer.kind === 'existing'
        ? { customerId: customer.customer.id }
        : { newCustomerTitle: customer.title, newCustomerContact: contact.trim() || undefined }),
      title: title.trim(),
      amount: parsed,
      scopeNote: scopeNote.trim() || undefined,
      validUntil: validUntil || undefined,
      ownerUserId: canChooseOwner && owner ? owner : undefined,
    });
  };

  const input = (
    field: string,
    label: string,
    value: string,
    set: (v: string) => void,
    extra: object = {},
  ) => {
    const error = fieldError(field);
    return (
      <div className="field">
        <label htmlFor={`${id}-${field}`}>{label}</label>
        <input
          id={`${id}-${field}`}
          value={value}
          onChange={(e) => set(e.target.value)}
          aria-invalid={error !== null}
          aria-describedby={error ? `${id}-${field}-error` : undefined}
          {...extra}
        />
        {error && (
          <div id={`${id}-${field}-error`} className="field-error" role="alert">
            {error}
          </div>
        )}
      </div>
    );
  };

  const noteError = fieldError('scopeNote');

  return (
    <form className="panel new-quote" aria-labelledby={`${id}-heading`} onSubmit={submit} noValidate>
      <h2 id={`${id}-heading`} className="form-title">
        Yeni teklif
      </h2>
      <CustomerPicker key={pickerKey} value={customer} onChange={setCustomer} error={customerError} />
      {duplicateOf && (
        <div className="notice notice-warn small duplicate" role="alert">
          <div>
            Bu unvan zaten kayıtlı: <b>{duplicateOf}</b>. Bu müşteriyi kullanın.
          </div>
          <button type="button" className="btn-outline" onClick={() => void chooseExisting(duplicateOf)}>
            {duplicateOf} müşterisini seç
          </button>
        </div>
      )}
      {customer?.kind === 'new' &&
        input('customerContact', 'İletişim (isteğe bağlı)', contact, setContact, {
          placeholder: 'Ad, telefon ya da e-posta',
        })}
      {input('title', 'Başlık', title, setTitle)}
      <div className="grid-2">
        {input('amount', 'Tutar (KDV hariç, ₺)', amount, setAmount, {
          inputMode: 'decimal',
          className: 'num',
        })}
        {input('validUntil', 'Geçerlilik', validUntil, setValidUntil, { type: 'date' })}
      </div>
      <p className="muted tiny">Geçerlilik boş bırakılırsa bugünden 30 gün sonrası olur.</p>
      <div className="field">
        <label htmlFor={`${id}-scopeNote`}>
          Kapsam notu <span className="muted">(isteğe bağlı)</span>
        </label>
        <textarea
          id={`${id}-scopeNote`}
          rows={3}
          value={scopeNote}
          onChange={(e) => setScopeNote(e.target.value)}
          aria-invalid={noteError !== null}
          aria-describedby={noteError ? `${id}-scopeNote-error` : undefined}
        />
        {noteError && (
          <div id={`${id}-scopeNote-error`} className="field-error" role="alert">
            {noteError}
          </div>
        )}
      </div>
      {canChooseOwner && (
        <div className="field">
          <label htmlFor={`${id}-owner`}>Sorumlu</label>
          <select id={`${id}-owner`} value={owner} onChange={(e) => setOwner(e.target.value)}>
            <option value="">Ben</option>
            {users.map((u) => (
              <option key={u.id} value={u.id}>
                {u.displayName}
              </option>
            ))}
          </select>
          {fieldError('ownerUserId') && <div className="field-error">{fieldError('ownerUserId')}</div>}
        </div>
      )}
      {failure && failure.status !== 400 && !duplicateOf && (
        <div className="alert" role="alert">
          {failure.message}
        </div>
      )}
      <p className="muted small">
        Teklif TASLAK olarak açılır, ilk sürüm R0 olur; numara kaydedince verilir.
      </p>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={save.isPending}>
          {save.isPending ? 'Kaydediliyor…' : 'Kaydet'}
        </button>
      </div>
    </form>
  );
}
