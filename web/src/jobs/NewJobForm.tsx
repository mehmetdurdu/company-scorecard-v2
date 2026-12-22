import { useId, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { parseTryInput } from '../format/money';
import { quoteApi } from '../quotes/api';
import { CustomerPicker, type CustomerChoice } from '../quotes/CustomerPicker';
import { jobApi, type JobDetail, type OpenDirectJobInput } from './api';
import { useJobWrite } from './useJob';

type Props = { today: string; onSaved: (job: JobDetail) => void; onCancel: () => void };

/**
 * S-6 "+ Teklifsiz iş": a contract with no quote. Every missing or unreadable field is shown at once
 * under its field (Requirement 14); range rules (amount, start date) are the server's and come back
 * the same way.
 */
export function NewJobForm({ today, onSaved, onCancel }: Props) {
  const id = useId();
  const [customer, setCustomer] = useState<CustomerChoice>(null);
  const [contact, setContact] = useState('');
  const [title, setTitle] = useState('');
  const [amount, setAmount] = useState('');
  const [startDate, setStartDate] = useState(today);
  const [local, setLocal] = useState<Record<string, string>>({});
  const [pickerKey, setPickerKey] = useState(0);
  const save = useJobWrite((input: OpenDirectJobInput) => jobApi.openDirect(input));
  const failure = save.error instanceof ApiError ? save.error : null;
  const duplicateOf = failure?.code === 'customer/duplicate' ? failure.fields.customerTitle?.[0] : undefined;
  const fieldError = (field: string) =>
    local[field] ?? (duplicateOf ? undefined : failure?.fields[field]?.[0]) ?? null;
  const customerError = fieldError('customer') ?? fieldError('customerTitle');

  const chooseExisting = async (existing: string) => {
    const match = (await quoteApi.customers(existing)).exactMatch;
    if (!match) return;
    setCustomer({ kind: 'existing', customer: match });
    setPickerKey((k) => k + 1);
    save.reset();
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    const errors: Record<string, string> = {};
    if (customer === null) errors.customer = 'Bir müşteri seçin ya da yeni müşteri ekleyin.';
    if (title.trim() === '') errors.title = 'Başlık boş olamaz.';
    const parsed = parseTryInput(amount);
    if (parsed === null) errors.amount = 'Tutar bir sayı olmalı (ör. 1.250.000).';
    if (startDate === '') errors.startDate = 'Başlangıç tarihi zorunlu.';
    setLocal(errors);
    if (Object.keys(errors).length > 0 || customer === null || parsed === null) return;
    save.mutate(
      {
        ...(customer.kind === 'existing'
          ? { customerId: customer.customer.id }
          : { newCustomerTitle: customer.title, newCustomerContact: contact.trim() || undefined }),
        title: title.trim(),
        amount: parsed,
        startDate,
      },
      { onSuccess: onSaved },
    );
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

  return (
    <form className="panel new-quote" aria-labelledby={`${id}-heading`} onSubmit={submit} noValidate>
      <h2 id={`${id}-heading`} className="form-title">
        Teklifsiz iş
      </h2>
      <p className="muted small">Teklif sürecinden geçmeyen doğrudan bir sözleşme. Tüm tutarlar KDV hariç.</p>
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
        {input('amount', 'Sözleşme tutarı (₺, KDV hariç)', amount, setAmount, {
          inputMode: 'decimal',
          className: 'num',
        })}
        {input('startDate', 'Başlangıç tarihi', startDate, setStartDate, { type: 'date' })}
      </div>
      {failure && failure.status !== 400 && !duplicateOf && (
        <div className="alert" role="alert">
          {failure.message}
        </div>
      )}
      <p className="muted small">İş AKTİF açılır; numara kaydedince verilir, tutar sonradan değişmez.</p>
      <div className="actions-end">
        <button type="button" className="btn-outline" onClick={onCancel}>
          Vazgeç
        </button>
        <button type="submit" className="btn-primary btn-sm" disabled={save.isPending}>
          {save.isPending ? 'Kaydediliyor…' : 'İşi aç'}
        </button>
      </div>
    </form>
  );
}
