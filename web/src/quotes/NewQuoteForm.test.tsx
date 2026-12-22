import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse, delay } from 'msw';
import type { QuoteDetail } from './api';
import {
  emptyScorecard,
  pipeline,
  pipelineItems,
  problem,
  quoteDetail,
  server,
  token,
} from '../test/handlers';
import { renderApp } from '../test/render';

const customers = [
  { id: 'c-vega', title: 'Vega Lojistik A.Ş.', quoteCount: 2 },
  { id: 'c-ves', title: 'Vesta Enerji', quoteCount: 0 },
];

const signedIn = (role: 'Owner' | 'Sales' = 'Sales') =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    http.get('*/api/customers', ({ request }) => {
      const q = (new URL(request.url).searchParams.get('q') ?? '').toLocaleUpperCase('tr-TR');
      const options = customers.filter((c) => c.title.toLocaleUpperCase('tr-TR').includes(q));
      const exactMatch = customers.find((c) => c.title.toLocaleUpperCase('tr-TR') === q) ?? null;
      return HttpResponse.json({ options, exactMatch });
    }),
  );

/** After a save the server's list and detail include the new quote, as the real API does. */
function saves(detail: QuoteDetail, capture: (body: Record<string, unknown>) => void) {
  let saved = false;
  server.use(
    http.post('*/api/quotes', async ({ request }) => {
      capture((await request.json()) as Record<string, unknown>);
      saved = true;
      return HttpResponse.json(detail);
    }),
    http.get('*/api/quotes', () =>
      HttpResponse.json(
        saved
          ? {
              ...pipeline,
              items: [
                ...pipelineItems.slice(0, 1).map((i) => ({ ...i, id: detail.id, number: detail.number })),
                ...pipeline.items,
              ],
            }
          : pipeline,
      ),
    ),
    http.get('*/api/quotes/:id', ({ params }) =>
      HttpResponse.json(params.id === detail.id ? detail : quoteDetail({ id: String(params.id) })),
    ),
  );
}

async function openForm() {
  renderApp('/teklifler');
  const user = userEvent.setup();
  await user.click(await screen.findByRole('button', { name: '+ Yeni teklif' }));
  return { user, form: within(screen.getByRole('form', { name: 'Yeni teklif' })) };
}

describe('NewQuoteForm', () => {
  it('S-6 / AC-1: picks an existing customer from the search and saves; the new quote is selected', async () => {
    signedIn();
    let sent: unknown = null;
    saves(
      quoteDetail({
        id: 'q-new',
        number: 'TKF-2026-007',
        status: 'Draft',
        currentRevision: 'R0',
        title: 'Konveyör',
      }),
      (b) => (sent = b),
    );
    const { user, form } = await openForm();

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 've');
    const list = await form.findByRole('listbox', { name: 'Müşteri önerileri' });
    expect(within(list).getByRole('option', { name: /Vega Lojistik A\.Ş\. 2 teklif/ })).toBeInTheDocument();
    expect(within(list).getByRole('option', { name: '+ Yeni müşteri: "ve"' })).toBeInTheDocument();
    await user.click(within(list).getByRole('option', { name: /Vega Lojistik/ }));
    expect(form.queryByLabelText('İletişim (isteğe bağlı)')).not.toBeInTheDocument(); // only for a new customer
    await user.type(form.getByLabelText('Başlık'), 'Konveyör');
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '1.250.000,50');
    expect(form.queryByLabelText('Sorumlu')).not.toBeInTheDocument(); // Sales is always the responsible user
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    expect(sent).toEqual({ customerId: 'c-vega', title: 'Konveyör', amount: '1250000.50' });
    expect(await screen.findByRole('region', { name: 'TKF-2026-007 ayrıntısı' })).toBeInTheDocument();
    expect(screen.queryByRole('form', { name: 'Yeni teklif' })).not.toBeInTheDocument();
  });

  it('S-6 / AC-2: a title not in the list is added as a new customer', async () => {
    signedIn();
    let sent: Record<string, unknown> = {};
    saves(quoteDetail({ id: 'q-new', number: 'TKF-2026-008' }), (b) => (sent = b));
    const { user, form } = await openForm();

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'Işık Enerji');
    await user.click(await form.findByRole('option', { name: '+ Yeni müşteri: "Işık Enerji"' }));
    await user.type(form.getByLabelText('İletişim (isteğe bağlı)'), ' Ayşe Işık, 0532 000 00 00 ');
    await user.type(form.getByLabelText('Başlık'), 'Pano');
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '1500');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    await screen.findByRole('region', { name: 'TKF-2026-008 ayrıntısı' });
    expect(sent.newCustomerTitle).toBe('Işık Enerji');
    expect(sent.newCustomerContact).toBe('Ayşe Işık, 0532 000 00 00');
    expect(sent.customerId).toBeUndefined();
  });

  it('S-6 / AC-2: an exact existing title offers no "Yeni müşteri"; a duplicate answer suggests the existing one', async () => {
    signedIn();
    server.use(
      http.post('*/api/quotes', () =>
        problem(409, 'customer/duplicate', '"Vega Lojistik A.Ş." zaten kayıtlı.', {
          customerTitle: ['Vega Lojistik A.Ş.'],
        }),
      ),
    );
    const { user, form } = await openForm();

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'vega lojistik a.ş.');
    const list = await form.findByRole('listbox');
    expect(within(list).queryByRole('option', { name: /Yeni müşteri/ })).not.toBeInTheDocument();

    // A raced duplicate from the server: the form names the existing customer and offers it.
    await user.keyboard('{Escape}');
    await user.clear(form.getByRole('combobox', { name: 'Müşteri' }));
    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'Vega Yeni');
    await user.click(await form.findByRole('option', { name: /Yeni müşteri/ }));
    await user.type(form.getByLabelText('Başlık'), 'x');
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '10');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    const notice = await form.findByText(/Bu unvan zaten kayıtlı/);
    expect(notice).toHaveTextContent('Vega Lojistik A.Ş.');
    await user.click(form.getByRole('button', { name: 'Vega Lojistik A.Ş. müşterisini seç' }));
    expect(await form.findByDisplayValue('Vega Lojistik A.Ş.')).toBeInTheDocument();
  });

  it('S-6 / AC-11: field errors appear under their fields; missing customer and non-number are caught first', async () => {
    signedIn();
    let calls = 0;
    server.use(
      http.post('*/api/quotes', () => {
        calls += 1;
        return problem(400, 'validation', 'Girdi doğrulanamadı.', {
          title: ['Başlık boş olamaz.'],
          amount: ["Tutar 0'dan büyük olmalı."],
        });
      }),
    );
    const { user, form } = await openForm();

    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), 'on bin');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));
    expect(form.getByText('Bir müşteri seçin ya da yeni müşteri ekleyin.')).toBeInTheDocument();
    expect(form.getByText('Tutar bir sayı olmalı (ör. 1.250.000).')).toBeInTheDocument();
    expect(calls).toBe(0);

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'Vesta');
    await user.click(await form.findByRole('option', { name: /Vesta Enerji/ }));
    await user.clear(form.getByLabelText('Tutar (KDV hariç, ₺)'));
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '0');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    expect(await form.findByText('Başlık boş olamaz.')).toBeInTheDocument();
    expect(form.getByText("Tutar 0'dan büyük olmalı.")).toBeInTheDocument();
    expect(form.getByLabelText('Başlık')).toHaveAttribute('aria-invalid', 'true');
    expect(form.getByLabelText('Başlık')).toHaveAccessibleDescription('Başlık boş olamaz.');
  });

  it('S-6: the save button is disabled while saving', async () => {
    signedIn();
    server.use(
      http.post('*/api/quotes', async () => {
        await delay('infinite');
        return HttpResponse.json({});
      }),
    );
    const { user, form } = await openForm();

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'Vesta');
    await user.click(await form.findByRole('option', { name: /Vesta Enerji/ }));
    await user.type(form.getByLabelText('Başlık'), 'x');
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '10');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    expect(await form.findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
  });

  it('the Owner may name the responsible user', async () => {
    signedIn('Owner');
    let sent: Record<string, unknown> = {};
    saves(quoteDetail({ id: 'q-new', number: 'TKF-2026-009' }), (b) => (sent = b));
    const { user, form } = await openForm();

    await user.type(form.getByRole('combobox', { name: 'Müşteri' }), 'Vesta');
    await user.click(await form.findByRole('option', { name: /Vesta Enerji/ }));
    await user.type(form.getByLabelText('Başlık'), 'x');
    await user.type(form.getByLabelText('Tutar (KDV hariç, ₺)'), '10');
    await user.selectOptions(await form.findByLabelText('Sorumlu'), 'Aslı Demir');
    await user.click(form.getByRole('button', { name: 'Kaydet' }));

    await screen.findByRole('region', { name: 'TKF-2026-009 ayrıntısı' });
    expect(sent.ownerUserId).toBe('u-sales');
  });
});
