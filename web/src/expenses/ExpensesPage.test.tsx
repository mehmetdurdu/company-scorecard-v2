import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse, delay } from 'msw';
import {
  decemberRows,
  expenseCategories,
  expenseCategoryChoices,
  expenseRow,
  expensesOf,
  problem,
  server,
  token,
} from '../test/handlers';
import { renderApp } from '../test/render';

const signedIn = () => server.use(http.post('*/api/auth/refresh', () => token()));

const open = async () => {
  signedIn();
  const view = renderApp('/giderler');
  await screen.findByRole('heading', { name: 'Giderler', level: 1 });
  return { ...view, user: userEvent.setup() };
};

const november = expensesOf({
  month: '2026-11',
  rows: [
    expenseRow({
      id: 'e-kasim-maas',
      date: '2026-11-05',
      categoryId: 'cat-maas',
      categoryName: 'Maaş',
      description: 'Kasım maaşları',
      amount: '120000.00',
    }),
  ],
  total: '120000.00',
  count: 1,
});

describe('ExpensesPage (spec 0007)', () => {
  it("S-1: the month's rows newest first, the total and count, row buttons that name the expense", async () => {
    await open();

    const table = screen.getByRole('table');
    const rows = within(table).getAllByRole('row').slice(1, -1);
    expect(rows.map((r) => within(r).getAllByRole('cell')[2]?.textContent)).toEqual(
      decemberRows.map((r) => r.description),
    );
    const kira = screen.getByText('Ofis kirası').closest('tr') as HTMLElement;
    expect(within(kira).getByText('01.12.2026')).toBeInTheDocument();
    expect(within(kira).getByText('Kira')).toBeInTheDocument();
    expect(within(kira).getByText('₺35.000')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ofis kirası giderini düzenle' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Ofis kirası giderini sil' })).toBeInTheDocument();
    const total = screen.getByText('Aralık 2026 toplamı').closest('tr');
    expect(total).toHaveTextContent('Aralık 2026 toplamı · 5 gider₺168.430,50');
    expect(screen.getByText('KDV hariç · ay, gider tarihine göre')).toBeInTheDocument();
  });

  it('S-1: the month picker walks back; the current month has no next', async () => {
    const asked: (string | null)[] = [];
    server.use(
      http.get('*/api/expenses', ({ request }) => {
        const month = new URL(request.url).searchParams.get('month');
        asked.push(month);
        return HttpResponse.json(month === '2026-11' ? november : expensesOf());
      }),
    );
    const { user } = await open();

    const picker = () => screen.getByRole('group', { name: 'Ay' });
    expect(
      within(picker()).getByRole('button', { name: 'Sonraki ay yok: içinde bulunulan ay' }),
    ).toBeDisabled();
    await user.click(within(picker()).getByRole('button', { name: 'Önceki ay: Kasım 2026' }));

    expect(await screen.findByText('Kasım maaşları')).toBeInTheDocument();
    expect(within(picker()).getByText('Kasım 2026')).toBeInTheDocument();
    expect(within(picker()).getByRole('button', { name: 'Sonraki ay: Aralık 2026' })).toBeEnabled();
    expect(asked).toEqual([null, '2026-11']);
  });

  it('S-1: Ocak 2000 has no previous month', async () => {
    server.use(
      http.get('*/api/expenses', () =>
        HttpResponse.json(expensesOf({ month: '2000-01', rows: [], total: '0.00', count: 0 })),
      ),
    );
    await open();

    expect(screen.getByRole('button', { name: 'Önceki ay yok: Ocak 2000' })).toBeDisabled();
  });

  it('Requirement 2: the category filter asks for that category; the total says so; "Tümü" clears it', async () => {
    const asked: (string | null)[] = [];
    server.use(
      http.get('*/api/expenses', ({ request }) => {
        const categoryId = new URL(request.url).searchParams.get('categoryId');
        asked.push(categoryId);
        return HttpResponse.json(
          categoryId === 'cat-maas'
            ? expensesOf({ categoryId, rows: decemberRows.slice(3, 4), total: '120000.00', count: 1 })
            : expensesOf(),
        );
      }),
    );
    const { user } = await open();

    await user.selectOptions(screen.getByRole('combobox', { name: 'Kategori' }), 'Maaş');
    const total = await screen.findByText('Aralık 2026 · Maaş toplamı');
    expect(total.closest('tr')).toHaveTextContent('Aralık 2026 · Maaş toplamı · 1 gider₺120.000');
    await user.selectOptions(screen.getByRole('combobox', { name: 'Kategori' }), 'Tümü');
    expect(await screen.findByText('Aralık 2026 toplamı')).toBeInTheDocument();
    expect(asked).toEqual([null, 'cat-maas', null]);
  });

  it('S-2: an empty month says "<Ay> <yıl>\'da gider yok." and offers "+ Gider ekle"', async () => {
    server.use(
      http.get('*/api/expenses', () =>
        HttpResponse.json(expensesOf({ month: '2026-11', rows: [], total: '0.00', count: 0 })),
      ),
    );
    const { user } = await open();

    expect(screen.getByText("Kasım 2026'da gider yok.")).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    const adds = screen.getAllByRole('button', { name: '+ Gider ekle' });
    expect(adds).toHaveLength(2);
    await user.click(
      within(screen.getByText("Kasım 2026'da gider yok.").closest('section') as HTMLElement).getByRole(
        'button',
      ),
    );
    expect(screen.getByRole('dialog', { name: 'Gider ekle' })).toBeInTheDocument();
  });

  it('S-3: "+ Gider ekle" → today, category, description, amount with a thousands separator → saved, list follows', async () => {
    let sent: unknown = null;
    let saved = false;
    server.use(
      http.post('*/api/expenses', async ({ request }) => {
        sent = await request.json();
        saved = true;
        return HttpResponse.json(expenseRow({ id: 'e-new', description: 'Danışmanlık', amount: '4250.50' }));
      }),
      http.get('*/api/expenses', () =>
        HttpResponse.json(
          saved
            ? expensesOf({
                rows: [
                  expenseRow({
                    id: 'e-new',
                    date: '2026-12-20',
                    description: 'Danışmanlık',
                    amount: '4250.50',
                  }),
                  ...decemberRows,
                ],
                total: '172681.00',
                count: 6,
              })
            : expensesOf(),
        ),
      ),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: '+ Gider ekle' }));
    const form = screen.getByRole('dialog', { name: 'Gider ekle' });
    const date = within(form).getByLabelText('Tarih');
    expect(date).toHaveValue('2026-12-20');
    expect(date).toHaveFocus();
    await user.selectOptions(within(form).getByLabelText('Kategori'), 'Diğer');
    await user.type(within(form).getByLabelText('Açıklama'), 'Danışmanlık');
    await user.type(within(form).getByLabelText('Tutar (₺)'), '4.250,50');
    await user.click(within(form).getByRole('button', { name: 'Kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sent).toEqual({
      date: '2026-12-20',
      categoryId: 'cat-diger',
      description: 'Danışmanlık',
      amount: '4250.50',
    });
    expect(await screen.findByText('Danışmanlık')).toBeInTheDocument();
    expect(screen.getByText(/Aralık 2026 toplamı/).closest('tr')).toHaveTextContent('· 6 gider₺172.681');
    await waitFor(() => expect(screen.getAllByRole('button', { name: '+ Gider ekle' })[0]).toHaveFocus());
  });

  it('S-3: "Vazgeç" and Escape close the form, send nothing, and give the focus back', async () => {
    let posted = false;
    server.use(
      http.post('*/api/expenses', () => {
        posted = true;
        return HttpResponse.json(expenseRow());
      }),
    );
    const { user } = await open();
    const add = screen.getByRole('button', { name: '+ Gider ekle' });

    await user.click(add);
    await user.type(screen.getByLabelText('Açıklama'), 'Yarım kalan');
    await user.click(screen.getByRole('button', { name: 'Vazgeç' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    await waitFor(() => expect(add).toHaveFocus());

    await user.keyboard('{Enter}');
    expect(screen.getByLabelText('Açıklama')).toHaveValue('');
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    await waitFor(() => expect(add).toHaveFocus());
    expect(posted).toBe(false);
  });

  it('S-3: while it saves, the fields and buttons are disabled', async () => {
    server.use(
      http.post('*/api/expenses', async () => {
        await delay('infinite');
        return HttpResponse.json(expenseRow());
      }),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: '+ Gider ekle' }));
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const form = screen.getByRole('dialog', { name: 'Gider ekle' });
    expect(await within(form).findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
    expect(within(form).getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    for (const label of ['Tarih', 'Kategori', 'Açıklama', 'Tutar (₺)'])
      expect(within(form).getByLabelText(label)).toBeDisabled();
  });

  it('S-4: every field error from one answer sits under its field; nothing is saved', async () => {
    let sent: unknown = null;
    server.use(
      http.post('*/api/expenses', async ({ request }) => {
        sent = await request.json();
        return problem(400, 'validation', 'Geçersiz alanlar.', {
          categoryId: ['Kategori seçin.'],
          description: ['Açıklama zorunlu.'],
          amount: ['Tutar en fazla iki ondalık hane içerebilir.'],
        });
      }),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: '+ Gider ekle' }));
    await user.type(screen.getByLabelText('Tutar (₺)'), '4.250,555');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const form = screen.getByRole('dialog', { name: 'Gider ekle' });
    for (const [label, message] of [
      ['Kategori', 'Kategori seçin.'],
      ['Açıklama', 'Açıklama zorunlu.'],
      ['Tutar (₺)', 'Tutar en fazla iki ondalık hane içerebilir.'],
    ] as const) {
      const field = await within(form).findByLabelText(label);
      expect(field).toHaveAttribute('aria-invalid', 'true');
      expect(field).toHaveAccessibleDescription(message);
    }
    expect(within(form).getByLabelText('Tarih')).toHaveAttribute('aria-invalid', 'false');
    expect(sent).toEqual({ date: '2026-12-20', categoryId: null, description: '', amount: '4250.555' });
  });

  it('S-4: an amount that is not a number goes as typed (the server names it)', async () => {
    let sent: { amount?: unknown } = {};
    server.use(
      http.post('*/api/expenses', async ({ request }) => {
        sent = (await request.json()) as typeof sent;
        return problem(400, 'validation', 'Geçersiz alanlar.', { amount: ['Tutar bir sayı olmalı.'] });
      }),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: '+ Gider ekle' }));
    await user.type(screen.getByLabelText('Tutar (₺)'), 'on bin');
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByText('Tutar bir sayı olmalı.')).toBeInTheDocument();
    expect(sent.amount).toBe('on bin');
  });

  it('Requirement 3: "Düzenle" opens the form filled and sends the version with the new values', async () => {
    let sent: unknown = null;
    server.use(
      http.put('*/api/expenses/:id', async ({ request, params }) => {
        sent = { id: params.id, ...((await request.json()) as object) };
        return HttpResponse.json(expenseRow({ version: 2, amount: '36000.00' }));
      }),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Ofis kirası giderini düzenle' }));
    const form = screen.getByRole('dialog', { name: 'Gideri düzenle' });
    expect(within(form).getByLabelText('Tarih')).toHaveValue('2026-12-01');
    expect(within(form).getByLabelText('Kategori')).toHaveValue('cat-kira');
    expect(within(form).getByLabelText('Açıklama')).toHaveValue('Ofis kirası');
    expect(within(form).getByLabelText('Tutar (₺)')).toHaveValue('35.000,00');
    // The current month: no past-period warning (G2).
    expect(within(form).queryByText(/Kapanmış ayı değiştirir/)).not.toBeInTheDocument();
    const amount = within(form).getByLabelText('Tutar (₺)');
    await user.clear(amount);
    await user.type(amount, '36.000');
    await user.click(within(form).getByRole('button', { name: 'Kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(sent).toEqual({
      id: 'e-kira',
      version: 1,
      date: '2026-12-01',
      categoryId: 'cat-kira',
      description: 'Ofis kirası',
      amount: '36000',
    });
    await waitFor(() =>
      expect(screen.getByRole('button', { name: 'Ofis kirası giderini düzenle' })).toHaveFocus(),
    );
  });

  it('G2: editing an expense of an ended month, or moving one into it, warns before saving — and does not block', async () => {
    server.use(http.get('*/api/expenses', () => HttpResponse.json(november)));
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Kasım maaşları giderini düzenle' }));
    const form = screen.getByRole('dialog', { name: 'Gideri düzenle' });
    expect(
      within(form).getByText('Kapanmış ayı değiştirir · geçmiş dönem düzeltmesi olarak kaydedilir'),
    ).toBeInTheDocument();
    expect(within(form).getByRole('button', { name: 'Kaydet' })).toBeEnabled();
  });

  it('G2: a current-month expense moved into an ended month warns', async () => {
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Ofis kirası giderini düzenle' }));
    const form = screen.getByRole('dialog', { name: 'Gideri düzenle' });
    const date = within(form).getByLabelText('Tarih');
    await user.clear(date);
    await user.type(date, '2026-11-30');
    expect(within(form).getByText(/Kapanmış ayı değiştirir/)).toBeInTheDocument();
  });

  it('G2: a new expense dated in an ended month is a first entry: no warning', async () => {
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: '+ Gider ekle' }));
    const date = screen.getByLabelText('Tarih');
    await user.clear(date);
    await user.type(date, '2026-10-15');
    expect(screen.queryByText(/Kapanmış ayı değiştirir/)).not.toBeInTheDocument();
  });

  it('S-5: "Sil" asks first with date, category, description and amount; "Vazgeç" deletes nothing', async () => {
    let deleted = false;
    server.use(
      http.delete('*/api/expenses/:id', () => {
        deleted = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = await open();
    const trigger = screen.getByRole('button', { name: 'Ofis kirası giderini sil' });

    await user.click(trigger);
    const confirm = screen.getByRole('alertdialog', { name: 'Bu gider silinsin mi?' });
    expect(confirm).toHaveAccessibleDescription('01.12.2026 · Kira · Ofis kirası · ₺35.000');
    expect(within(confirm).queryByText(/Kapanmış ayı/)).not.toBeInTheDocument();
    expect(within(confirm).getByRole('button', { name: 'Vazgeç' })).toHaveFocus();
    await user.click(within(confirm).getByRole('button', { name: 'Vazgeç' }));

    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
    await waitFor(() => expect(trigger).toHaveFocus());
    expect(deleted).toBe(false);
  });

  it('S-5: "Sil" sends the version; the row leaves the list; the focus goes to "+ Gider ekle"', async () => {
    let sent: unknown = null;
    let gone = false;
    server.use(
      http.delete('*/api/expenses/:id', async ({ request, params }) => {
        sent = { id: params.id, ...((await request.json()) as object) };
        gone = true;
        return new HttpResponse(null, { status: 204 });
      }),
      http.get('*/api/expenses', () =>
        HttpResponse.json(
          gone ? expensesOf({ rows: decemberRows.slice(0, 4), total: '133430.50', count: 4 }) : expensesOf(),
        ),
      ),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Ofis kirası giderini sil' }));
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Sil' }));

    await waitFor(() => expect(screen.queryByText('Ofis kirası')).not.toBeInTheDocument());
    expect(sent).toEqual({ id: 'e-kira', version: 1 });
    expect(screen.getByText(/Aralık 2026 toplamı/).closest('tr')).toHaveTextContent('· 4 gider₺133.430,50');
    await waitFor(() => expect(screen.getByRole('button', { name: '+ Gider ekle' })).toHaveFocus());
  });

  it('S-5: deleting in an ended month names the month as a past-period correction', async () => {
    server.use(http.get('*/api/expenses', () => HttpResponse.json(november)));
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Kasım maaşları giderini sil' }));
    const confirm = screen.getByRole('alertdialog', { name: 'Bu gider silinsin mi?' });
    expect(
      within(confirm).getByText(
        'Kapanmış ayı (Kasım 2026) değiştirir · geçmiş dönem düzeltmesi olarak kaydedilir',
      ),
    ).toBeInTheDocument();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('alertdialog')).not.toBeInTheDocument();
  });

  it('S-7: someone changed it first — "Bu gider siz bakarken değişti" and "Güncel hali göster" reloads', async () => {
    let reads = 0;
    server.use(
      http.put('*/api/expenses/:id', () =>
        problem(409, 'expense/conflict', 'Bu gider siz bakarken değişti. Güncel hali görüp yeniden deneyin.'),
      ),
      http.get('*/api/expenses', () => {
        reads += 1;
        return HttpResponse.json(
          reads === 1
            ? expensesOf()
            : expensesOf({
                rows: decemberRows.map((r) =>
                  r.id === 'e-kira' ? { ...r, version: 2, amount: '37000.00' } : r,
                ),
                total: '170430.50',
              }),
        );
      }),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Ofis kirası giderini düzenle' }));
    await user.click(screen.getByRole('button', { name: 'Kaydet' }));

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Bu gider siz bakarken değişti. Kaydınız işlenmedi.');
    expect(screen.getByRole('button', { name: 'Kaydet' })).toBeDisabled();
    await user.click(within(alert).getByRole('button', { name: 'Güncel hali göster' }));

    expect(await screen.findByText('₺37.000')).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('Requirement 12: a deleted expense says "Bu gider silinmiş"', async () => {
    server.use(
      http.delete('*/api/expenses/:id', () => problem(409, 'expense/deleted', 'Bu gider silinmiş.')),
    );
    const { user } = await open();

    await user.click(screen.getByRole('button', { name: 'Ofis kirası giderini sil' }));
    await user.click(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Sil' }));

    expect(await screen.findByRole('alert')).toHaveTextContent('Bu gider silinmiş. Kaydınız işlenmedi.');
    expect(within(screen.getByRole('alertdialog')).getByRole('button', { name: 'Sil' })).toBeDisabled();
  });

  it('keyboard path: month picker → filter → "+ Gider ekle" → row buttons', async () => {
    const { user } = await open();

    screen.getByRole('button', { name: 'Önceki ay: Kasım 2026' }).focus();
    await user.tab();
    expect(screen.getByRole('combobox', { name: 'Kategori' })).toHaveFocus();
    screen.getByRole('button', { name: 'Kategoriler' }).focus();
    await user.tab();
    expect(screen.getByRole('button', { name: '+ Gider ekle' })).toHaveFocus();
    screen.getByRole('combobox', { name: 'Kategori' }).focus();
    await user.tab();
    expect(screen.getByRole('button', { name: 'Reklam kampanyası giderini düzenle' })).toHaveFocus();
    await user.tab();
    expect(screen.getByRole('button', { name: 'Reklam kampanyası giderini sil' })).toHaveFocus();
  });

  it('AC-12: the month picker by keyboard keeps the page and the focus while the month loads', async () => {
    server.use(
      http.get('*/api/expenses', async ({ request }) => {
        const month = new URL(request.url).searchParams.get('month');
        if (month === '2026-11') await delay(50);
        return HttpResponse.json(month === '2026-11' ? november : expensesOf());
      }),
    );
    const { user } = await open();

    const previous = screen.getByRole('button', { name: 'Önceki ay: Kasım 2026' });
    previous.focus();
    await user.keyboard('{Enter}');

    expect(screen.queryAllByTestId('skeleton-row')).toHaveLength(0);
    expect(previous).toHaveFocus();
    expect(await screen.findByText('Kasım maaşları')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Önceki ay: Ekim 2026' })).toBe(previous);
    expect(previous).toHaveFocus();
  });

  it('AC-12: pressing "Önceki ay" twice while the month loads walks back two months', async () => {
    const asked: (string | null)[] = [];
    server.use(
      http.get('*/api/expenses', async ({ request }) => {
        const month = new URL(request.url).searchParams.get('month');
        asked.push(month);
        if (month === null) return HttpResponse.json(expensesOf());
        await delay(50);
        return HttpResponse.json(
          month === '2026-11' ? november : expensesOf({ month: month, rows: [], total: '0.00', count: 0 }),
        );
      }),
    );
    const { user } = await open();

    const previous = screen.getByRole('button', { name: 'Önceki ay: Kasım 2026' });
    previous.focus();
    await user.keyboard('{Enter}');
    expect(previous).toHaveAccessibleName('Önceki ay: Ekim 2026');
    await user.keyboard('{Enter}');

    expect(await screen.findByText("Ekim 2026'da gider yok.")).toBeInTheDocument();
    expect(within(screen.getByRole('group', { name: 'Ay' })).getByText('Ekim 2026')).toBeInTheDocument();
    expect(asked).toContain('2026-10');
    expect(previous).toHaveFocus();
  });

  it('AC-12: choosing a category keeps the filter in focus while the list loads', async () => {
    server.use(
      http.get('*/api/expenses', async ({ request }) => {
        const categoryId = new URL(request.url).searchParams.get('categoryId');
        if (categoryId === null) return HttpResponse.json(expensesOf());
        await delay(50);
        return HttpResponse.json(
          expensesOf({ categoryId, rows: decemberRows.slice(3, 4), total: '120000.00', count: 1 }),
        );
      }),
    );
    const { user } = await open();

    const filter = screen.getByRole('combobox', { name: 'Kategori' });
    await user.selectOptions(filter, 'Maaş');

    expect(screen.queryAllByTestId('skeleton-row')).toHaveLength(0);
    expect(filter).toHaveValue('cat-maas');
    expect(await screen.findByText('Aralık 2026 · Maaş toplamı')).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: 'Kategori' })).toBe(filter);
    expect(filter).toHaveFocus();
  });

  it('AC-12: a save dated in another month shows that month and gives the focus to "+ Gider ekle"', async () => {
    server.use(
      http.post('*/api/expenses', () =>
        HttpResponse.json(expenseRow({ id: 'e-kasim', date: '2026-11-10', description: 'Kasım faturası' })),
      ),
      http.get('*/api/expenses', async ({ request }) => {
        const month = new URL(request.url).searchParams.get('month');
        if (month === '2026-11') await delay(50);
        return HttpResponse.json(month === '2026-11' ? november : expensesOf());
      }),
    );
    const { user } = await open();

    const add = screen.getByRole('button', { name: '+ Gider ekle' });
    await user.click(add);
    const form = screen.getByRole('dialog', { name: 'Gider ekle' });
    const date = within(form).getByLabelText('Tarih');
    await user.clear(date);
    await user.type(date, '2026-11-10');
    await user.selectOptions(within(form).getByLabelText('Kategori'), 'Kira');
    await user.type(within(form).getByLabelText('Açıklama'), 'Kasım faturası');
    await user.type(within(form).getByLabelText('Tutar (₺)'), '500');
    await user.click(within(form).getByRole('button', { name: 'Kaydet' }));

    expect(await screen.findByText('Kasım maaşları')).toBeInTheDocument();
    expect(within(screen.getByRole('group', { name: 'Ay' })).getByText('Kasım 2026')).toBeInTheDocument();
    await waitFor(() => expect(add).toHaveFocus());
  });

  it('the filtered category is deleted (here or by someone else): the list goes back to "Tümü", not to a failure', async () => {
    let deleted = false;
    server.use(
      http.get('*/api/expenses', ({ request }) => {
        const categoryId = new URL(request.url).searchParams.get('categoryId');
        if (categoryId === null)
          return HttpResponse.json(
            deleted
              ? expensesOf({ categories: expenseCategoryChoices.filter((c) => c.id !== 'cat-diger') })
              : expensesOf(),
          );
        return deleted
          ? problem(404, 'expense-category/not-found', 'Kategori bulunamadı.')
          : HttpResponse.json(expensesOf({ categoryId, rows: [], total: '0.00', count: 0 }));
      }),
      http.delete('*/api/expense-categories/:id', () => {
        deleted = true;
        const window = expenseCategories();
        return HttpResponse.json({
          ...window,
          categories: window.categories.filter((c) => c.id !== 'cat-diger'),
        });
      }),
    );
    const { user } = await open();

    await user.selectOptions(screen.getByRole('combobox', { name: 'Kategori' }), 'Diğer');
    expect(await screen.findByText("Aralık 2026'da Diğer gideri yok.")).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Kategoriler' }));
    const dialog = screen.getByRole('dialog', { name: 'Kategoriler' });
    await user.click(await within(dialog).findByRole('button', { name: 'Diğer kategorisini sil' }));

    expect(await screen.findByText('Aralık 2026 toplamı')).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: 'Kategori' })).toHaveValue('');
    expect(screen.queryByRole('heading', { name: 'Giderler yüklenemedi' })).not.toBeInTheDocument();
    expect(screen.getByRole('dialog', { name: 'Kategoriler' })).toBeInTheDocument();
  });

  it('a failed load offers "Tekrar dene"', async () => {
    let fail = true;
    server.use(
      http.get('*/api/expenses', () =>
        fail ? new HttpResponse(null, { status: 503 }) : HttpResponse.json(expensesOf()),
      ),
    );
    signedIn();
    renderApp('/giderler');

    expect(await screen.findByRole('heading', { name: 'Giderler yüklenemedi' })).toBeInTheDocument();
    fail = false;
    await userEvent.setup().click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByText('Aralık 2026 toplamı')).toBeInTheDocument();
  });
});
