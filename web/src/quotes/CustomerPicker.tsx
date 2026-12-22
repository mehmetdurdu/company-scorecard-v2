import { useQuery } from '@tanstack/react-query';
import { useDeferredValue, useId, useState, type KeyboardEvent } from 'react';
import { quoteApi, type CustomerOption } from './api';

/** The chosen customer: an existing one, or a new title to add with the quote (Requirement 1). */
export type CustomerChoice =
  { kind: 'existing'; customer: CustomerOption } | { kind: 'new'; title: string } | null;

type Props = {
  value: CustomerChoice;
  onChange: (choice: CustomerChoice) => void;
  error: string | null;
};

/** S-6 customer search: suggestions with their quote count, an exact match instead of a duplicate. */
export function CustomerPicker({ value, onChange, error }: Props) {
  const id = useId();
  const [text, setText] = useState(value?.kind === 'existing' ? value.customer.title : (value?.title ?? ''));
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const query = useDeferredValue(text.trim());
  const { data } = useQuery({
    queryKey: ['customers', query],
    queryFn: () => quoteApi.customers(query),
    enabled: open && query.length > 0,
  });
  const options = data?.options ?? [];
  const canAddNew = query.length > 0 && !data?.exactMatch;
  const choices = [
    ...options.map((o) => ({ kind: 'existing' as const, customer: o })),
    ...(canAddNew ? [{ kind: 'new' as const, title: query }] : []),
  ];

  const choose = (choice: NonNullable<CustomerChoice>) => {
    onChange(choice);
    setText(choice.kind === 'existing' ? choice.customer.title : choice.title);
    setOpen(false);
  };

  const onKey = (event: KeyboardEvent) => {
    if (!open || choices.length === 0) return;
    if (event.key === 'ArrowDown') {
      event.preventDefault();
      setActive((a) => Math.min(a + 1, choices.length - 1));
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      setActive((a) => Math.max(a - 1, 0));
    } else if (event.key === 'Enter') {
      event.preventDefault();
      const choice = choices[Math.min(active, choices.length - 1)];
      if (choice) choose(choice);
    } else if (event.key === 'Escape') {
      setOpen(false);
    }
  };

  return (
    <div className="field picker">
      <label htmlFor={`${id}-input`}>Müşteri</label>
      <input
        id={`${id}-input`}
        role="combobox"
        aria-expanded={open && choices.length > 0}
        aria-controls={`${id}-list`}
        aria-autocomplete="list"
        aria-invalid={error !== null}
        aria-describedby={error ? `${id}-error` : undefined}
        autoComplete="off"
        value={text}
        onChange={(e) => {
          setText(e.target.value);
          setOpen(true);
          setActive(0);
          onChange(null);
        }}
        onFocus={() => setOpen(true)}
        onKeyDown={onKey}
      />
      {open && choices.length > 0 && (
        <ul id={`${id}-list`} role="listbox" aria-label="Müşteri önerileri" className="suggestions">
          {choices.map((choice, index) => (
            <li
              key={choice.kind === 'existing' ? choice.customer.id : 'new'}
              role="option"
              aria-selected={index === active}
              className={choice.kind === 'new' ? 'new-customer' : undefined}
              onMouseDown={(e) => {
                e.preventDefault();
                choose(choice);
              }}
            >
              {choice.kind === 'existing' ? (
                <>
                  {choice.customer.title}{' '}
                  <span className="muted tiny">{choice.customer.quoteCount} teklif</span>
                </>
              ) : (
                <>+ Yeni müşteri: "{choice.title}"</>
              )}
            </li>
          ))}
        </ul>
      )}
      {error && (
        <div id={`${id}-error`} className="field-error" role="alert">
          {error}
        </div>
      )}
    </div>
  );
}
