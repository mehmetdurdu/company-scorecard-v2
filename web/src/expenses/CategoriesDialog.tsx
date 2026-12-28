import { useEffect, useId, useRef, useState, type FormEvent } from 'react';
import { ApiError } from '../auth/apiClient';
import { expenseApi, type ExpenseCategory } from './api';
import { useCategoryWrite, useExpenseCategories } from './useExpenses';

/** A refusal that is not a field error: a conflict offers the current list, the rest says what happened. */
function CategoryBlock({ error, onShowLatest }: { error: unknown; onShowLatest: () => void }) {
  if (!(error instanceof ApiError) || error.status === 400) return null;
  if (error.status === 409) {
    return (
      <div className="notice notice-warn conflict" role="alert">
        <div>
          <b>Kategori siz bakarken değişti.</b> İşleminiz kaydedilmedi.
        </div>
        <button type="button" className="btn-outline" onClick={onShowLatest}>
          Güncel hali göster
        </button>
      </div>
    );
  }
  return (
    <div className="alert" role="alert">
      {error.status === 403 ? 'Bu işlem için yetkiniz yok.' : error.message}
    </div>
  );
}

const nameError = (error: unknown) =>
  error instanceof ApiError && error.status === 400 ? (error.fields['name']?.[0] ?? null) : null;

/** One category row: its usage, "Yeniden adlandır" (inline) and, only when no expense uses it, "Sil". */
function CategoryItem({ category, onShowLatest }: { category: ExpenseCategory; onShowLatest: () => void }) {
  const id = useId();
  const [renaming, setRenaming] = useState<string | null>(null);
  const renameButton = useRef<HTMLButtonElement>(null);
  const input = useRef<HTMLInputElement>(null);
  /** Set when the rename closes: its button comes back with the next render and takes the focus then. */
  const refocus = useRef(false);
  const rename = useCategoryWrite(
    (name: string) => expenseApi.renameCategory(category, name),
    () => setRenaming(null),
  );
  const remove = useCategoryWrite(() => expenseApi.deleteCategory(category));
  const error = nameError(rename.error);
  const editing = renaming !== null;
  useEffect(() => {
    if (editing) input.current?.focus();
    else if (refocus.current) {
      refocus.current = false;
      renameButton.current?.focus();
    }
  }, [editing]);

  const closeRename = () => {
    rename.reset();
    refocus.current = true;
    setRenaming(null);
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (renaming !== null && !rename.isPending) rename.mutate(renaming);
  };

  if (renaming !== null) {
    return (
      <li className="category-item">
        <form
          className="category-rename"
          onSubmit={submit}
          onKeyDown={(e) => {
            if (e.key === 'Escape' && !rename.isPending) {
              e.stopPropagation();
              closeRename();
            }
          }}
          noValidate
        >
          <div className="field">
            <label htmlFor={`${id}-name`}>{category.name} — yeni ad</label>
            <input
              ref={input}
              id={`${id}-name`}
              value={renaming}
              disabled={rename.isPending}
              onChange={(e) => {
                rename.reset();
                setRenaming(e.target.value);
              }}
              aria-invalid={error !== null}
              aria-describedby={error ? `${id}-error` : undefined}
            />
            {error && (
              <div id={`${id}-error`} className="field-error">
                {error}
              </div>
            )}
          </div>
          <CategoryBlock error={rename.error} onShowLatest={onShowLatest} />
          <div className="actions">
            <button type="submit" className="btn-primary btn-sm" disabled={rename.isPending}>
              {rename.isPending ? 'Kaydediliyor…' : 'Kaydet'}
            </button>
            <button type="button" className="btn-outline" onClick={closeRename} disabled={rename.isPending}>
              Vazgeç
            </button>
          </div>
        </form>
      </li>
    );
  }

  return (
    <li className="category-item">
      <span>
        {category.name}{' '}
        <span className="muted tiny">
          · {category.usage > 0 ? `${category.usage} giderde` : 'kullanılmıyor'}
        </span>
      </span>
      <span className="category-actions">
        <button
          type="button"
          ref={renameButton}
          className="btn-text"
          aria-label={`${category.name} kategorisini yeniden adlandır`}
          onClick={() => setRenaming(category.name)}
        >
          Yeniden adlandır
        </button>
        {category.usage === 0 && (
          <button
            type="button"
            className="btn-text btn-text-danger"
            aria-label={`${category.name} kategorisini sil`}
            disabled={remove.isPending}
            onClick={() => remove.mutate(undefined)}
          >
            Sil
          </button>
        )}
      </span>
      <CategoryBlock error={remove.error} onShowLatest={onShowLatest} />
    </li>
  );
}

/**
 * S-6 "Kategoriler" (spec 0007, Requirement 7): the organization's categories with their usage; add, rename, and delete
 * an unused one. Name rules (1–40, unique under the Turkish rule, 50 at most) are the server's: it names the error.
 * "Kapat" and Escape close it; the focus goes back to the button that opened it.
 */
export function CategoriesDialog({ onClose }: { onClose: () => void }) {
  const id = useId();
  const { data, isPending, isError, refetch } = useExpenseCategories();
  const [name, setName] = useState('');
  const add = useCategoryWrite(
    (value: string) => expenseApi.addCategory(value),
    () => setName(''),
  );
  const close = useRef<HTMLButtonElement>(null);
  const error = nameError(add.error);
  useEffect(() => close.current?.focus(), []);

  const showLatest = () => {
    add.reset();
    void refetch();
  };

  const submit = (event: FormEvent) => {
    event.preventDefault();
    if (!add.isPending) add.mutate(name);
  };

  return (
    <section
      className="panel categories"
      role="dialog"
      aria-labelledby={`${id}-title`}
      onKeyDown={(e) => {
        if (e.key === 'Escape') onClose();
      }}
    >
      <div className="panel-head">
        <h2 id={`${id}-title`} className="form-title">
          Kategoriler
        </h2>
        <button type="button" ref={close} className="btn-outline" onClick={onClose}>
          Kapat
        </button>
      </div>
      {isPending ? (
        <span className="muted small" role="status">
          Kategoriler yükleniyor…
        </span>
      ) : isError ? (
        <div className="alert" role="alert">
          Kategoriler yüklenemedi.{' '}
          <button type="button" className="btn-text" onClick={() => void refetch()}>
            Tekrar dene
          </button>
        </div>
      ) : (
        <ul className="category-list">
          {data.categories.map((category) => (
            <CategoryItem
              key={`${category.id}:${category.version}`}
              category={category}
              onShowLatest={showLatest}
            />
          ))}
        </ul>
      )}
      <form className="category-add" onSubmit={submit} noValidate>
        <div className="field">
          <label htmlFor={`${id}-new`}>Yeni kategori</label>
          <input
            id={`${id}-new`}
            value={name}
            disabled={add.isPending}
            onChange={(e) => {
              add.reset();
              setName(e.target.value);
            }}
            aria-invalid={error !== null}
            aria-describedby={error ? `${id}-new-error` : undefined}
          />
          {error && (
            <div id={`${id}-new-error`} className="field-error">
              {error}
            </div>
          )}
        </div>
        <button type="submit" className="btn-primary btn-sm" disabled={add.isPending}>
          {add.isPending ? 'Ekleniyor…' : 'Ekle'}
        </button>
      </form>
      <CategoryBlock error={add.error} onShowLatest={showLatest} />
      <p className="muted tiny">
        Kullanılan kategori silinmez, yalnız yeniden adlandırılır; yeni ad geçmiş giderlerde de görünür. Ad en
        çok 40 karakter, kurum içinde benzersiz (büyük/küçük harf fark etmez).
      </p>
    </section>
  );
}
