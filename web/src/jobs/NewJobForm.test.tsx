import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, jobDetail, problem, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const vega = { id: 'c-vega', title: 'Vega Lojistik A.Ş.', quoteCount: 2 };

const openForm = async () => {
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json(emptyScorecard)),
    http.get('*/api/customers', ({ request }) => {
      const q = new URL(request.url).searchParams.get('q') ?? '';
      return HttpResponse.json(
        'vega lojistik a.ş.'.startsWith(q.toLocaleLowerCase('tr-TR'))
          ? {
              options: [vega],
              exactMatch: q.toLocaleLowerCase('tr-TR') === 'vega lojistik a.ş.' ? vega : null,
            }
          : { options: [], exactMatch: null },
      );
    }),
  );
  renderApp('/isler');
  const user = userEvent.setup();
  await user.click(await screen.findByRole('button', { name: '+ Teklifsiz iş' }));
  return { user, form: screen.getByRole('form', { name: 'Teklifsiz iş' }) };
};

describe('NewJobForm', () => {
  it('S-6: an existing customer, title, amount (tr-TR) and start date (today by default) → opened and selected', async () => {
    let sent: unknown = null;
    server.use(
      http.post('*/api/jobs', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(
          jobDetail({ id: 'j-5', number: 'İŞ-005', address: 'IS-005', title: 'Saha denetimi' }),
        );
      }),
    );
    const { user, form } = await openForm();

    expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20');
    await user.type(within(form).getByRole('combobox', { name: 'Müşteri' }), 'veg');
    await user.click(await screen.findByRole('option', { name: /Vega Lojistik A\.Ş\./ }));
    await user.type(within(form).getByLabelText('Başlık'), '  Saha denetimi ');
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), '1.250.000,50');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await screen.findByRole('region', { name: 'İŞ-005 ayrıntısı' })).toBeInTheDocument();
    expect(sent).toEqual({
      customerId: 'c-vega',
      title: 'Saha denetimi',
      amount: '1250000.50',
      startDate: '2026-12-20',
    });
  });

  it('S-6: a new customer with its contact', async () => {
    let sent: unknown = null;
    server.use(
      http.post('*/api/jobs', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(jobDetail({ id: 'j-5', number: 'İŞ-005' }));
      }),
    );
    const { user, form } = await openForm();

    await user.type(within(form).getByRole('combobox', { name: 'Müşteri' }), 'Doruk Gıda');
    await user.click(await screen.findByRole('option', { name: '+ Yeni müşteri: "Doruk Gıda"' }));
    await user.type(within(form).getByLabelText('İletişim (isteğe bağlı)'), 'ali@doruk.example');
    await user.type(within(form).getByLabelText('Başlık'), 'Danışmanlık');
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), '775000');
    await user.clear(within(form).getByLabelText('Başlangıç tarihi'));
    await user.type(within(form).getByLabelText('Başlangıç tarihi'), '2027-02-01');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    await waitFor(() =>
      expect(sent).toEqual({
        newCustomerTitle: 'Doruk Gıda',
        newCustomerContact: 'ali@doruk.example',
        title: 'Danışmanlık',
        amount: '775000',
        startDate: '2027-02-01',
      }),
    );
  });

  it('S-6: every missing field is shown at once, under its field; nothing is sent', async () => {
    let sent = false;
    server.use(
      http.post('*/api/jobs', () => {
        sent = true;
        return HttpResponse.json(jobDetail());
      }),
    );
    const { user, form } = await openForm();

    await user.clear(within(form).getByLabelText('Başlangıç tarihi'));
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), 'on bin');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(within(form).getByText('Bir müşteri seçin ya da yeni müşteri ekleyin.')).toBeInTheDocument();
    expect(within(form).getByText('Başlık boş olamaz.')).toBeInTheDocument();
    expect(within(form).getByText('Tutar bir sayı olmalı (ör. 1.250.000).')).toBeInTheDocument();
    expect(within(form).getByText('Başlangıç tarihi zorunlu.')).toBeInTheDocument();
    expect(within(form).getByLabelText('Başlık')).toHaveAttribute('aria-invalid', 'true');
    expect(sent).toBe(false);
  });

  it("S-6: the server's range errors come back under their fields", async () => {
    server.use(
      http.post('*/api/jobs', () =>
        problem(400, 'validation', 'Girilen bilgiler geçersiz.', {
          amount: ['Tutar en fazla 999.999.999.999 olabilir.'],
          startDate: ['Başlangıç tarihi 01.01.2000 ile bir yıl sonrası arasında olmalı.'],
        }),
      ),
    );
    const { user, form } = await openForm();

    await user.type(within(form).getByRole('combobox', { name: 'Müşteri' }), 'veg');
    await user.click(await screen.findByRole('option', { name: /Vega Lojistik A\.Ş\./ }));
    await user.type(within(form).getByLabelText('Başlık'), 'x');
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), '1000000000000');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await within(form).findByText('Tutar en fazla 999.999.999.999 olabilir.')).toBeInTheDocument();
    expect(
      within(form).getByText('Başlangıç tarihi 01.01.2000 ile bir yıl sonrası arasında olmalı.'),
    ).toBeInTheDocument();
  });

  it('S-6: a title variant of an existing customer suggests it instead of a duplicate', async () => {
    server.use(
      http.post('*/api/jobs', () =>
        problem(409, 'customer/duplicate', '"Vega Lojistik A.Ş." zaten kayıtlı. Mevcut müşteriyi seçin.', {
          customerTitle: ['Vega Lojistik A.Ş.'],
        }),
      ),
    );
    const { user, form } = await openForm();

    await user.type(within(form).getByRole('combobox', { name: 'Müşteri' }), 'VEGA LOJİSTİK');
    await user.click(await screen.findByRole('option', { name: '+ Yeni müşteri: "VEGA LOJİSTİK"' }));
    await user.type(within(form).getByLabelText('Başlık'), 'x');
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), '10');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await within(form).findByText(/Bu unvan zaten kayıtlı/)).toBeInTheDocument();
    await user.click(within(form).getByRole('button', { name: 'Vega Lojistik A.Ş. müşterisini seç' }));
    expect(await within(form).findByRole('combobox', { name: 'Müşteri' })).toHaveValue('Vega Lojistik A.Ş.');
  });

  it('S-6: the button is disabled while saving (a second click opens no second job)', async () => {
    let calls = 0;
    server.use(
      http.post('*/api/jobs', () => {
        calls += 1;
        return new Promise<never>(() => {});
      }),
    );
    const { user, form } = await openForm();

    await user.type(within(form).getByRole('combobox', { name: 'Müşteri' }), 'veg');
    await user.click(await screen.findByRole('option', { name: /Vega Lojistik A\.Ş\./ }));
    await user.type(within(form).getByLabelText('Başlık'), 'x');
    await user.type(within(form).getByLabelText('Sözleşme tutarı (₺, KDV hariç)'), '10');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    const saving = await within(form).findByRole('button', { name: 'Kaydediliyor…' });
    expect(saving).toBeDisabled();
    await user.click(saving);
    expect(calls).toBe(1);
  });
});
