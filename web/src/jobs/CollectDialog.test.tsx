import { fireEvent, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { delay, http, HttpResponse } from 'msw';
import type { Role } from '../scorecard/useScorecard';
import { emptyScorecard, jobDetail, planLine, problem, samplePlan, server, token } from '../test/handlers';
import { renderApp } from '../test/render';
import type { JobDetail } from './api';

/** ₺285.000 in 3 × ₺95.000 from Kasım 2026 (November GECİKTİ on 2026-12-20); the Owner may collect. */
const planned = (over: Partial<JobDetail> = {}) =>
  jobDetail({
    contractAmount: '285000.00',
    hasRevenuePlan: true,
    revenuePlan: samplePlan(),
    canCollect: true,
    ...over,
  });

/** December collected in full on 2026-12-20, as the server answers. */
const decemberCollected = () =>
  planned({
    version: 12,
    revenuePlan: samplePlan({
      lines: [
        planLine({ id: 'l-1', period: '2026-11', overdue: true }),
        planLine({ id: 'l-2', period: '2026-12', collectedOn: '2026-12-20' }),
        planLine({ id: 'l-3', period: '2027-01' }),
      ],
      collected: '95000.00',
      overdue: '95000.00',
      remaining: '190000.00',
    }),
  });

type Sent = { body: unknown; url: string | null };

function world(detail: JobDetail, answer?: () => Response | Promise<Response>, role: Role = 'Owner') {
  const sent: Sent = { body: null, url: null };
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    http.get('*/api/jobs/:id', () => HttpResponse.json(detail)),
    http.post('*/api/jobs/:id/revenue-lines/:lineId/collect', async ({ request }) => {
      sent.url = new URL(request.url).pathname;
      sent.body = await request.json();
      if (answer) return answer();
      const written = decemberCollected();
      server.use(http.get('*/api/jobs/:id', () => HttpResponse.json(written)));
      return HttpResponse.json(written);
    }),
  );
  return sent;
}

const openForm = async (period = 'Aralık 2026') => {
  const user = userEvent.setup();
  const region = await screen.findByRole('region', { name: /ayrıntısı$/ }, { timeout: 3000 });
  await user.click(within(region).getByRole('button', { name: `${period} satırını tahsil et` }));
  const form = screen.getByRole('dialog', { name: `${period} satırını tahsil et` });
  return { user, region, form: within(form) };
};

const saveButton = (form: ReturnType<typeof within>) =>
  form.getByRole('button', { name: 'Tahsilatı kaydet' });

describe('CollectDialog', () => {
  it("S-2: today and the whole line by default; saved with the job's version; the line reads TAHSİL EDİLDİ and the focus comes back", async () => {
    const sent = world(planned());
    renderApp('/isler');
    const { user, form } = await openForm();

    expect(form.getByText('Aralık 2026 · ₺95.000')).toBeInTheDocument();
    await waitFor(() => expect(form.getByLabelText('Tahsilat tarihi')).toHaveValue('2026-12-20'));
    expect(form.getByLabelText('Tahsilat tarihi')).toHaveFocus();
    expect(form.getByLabelText('Tahsil edilen tutar (₺)')).toHaveValue('95.000,00');
    expect(form.getByLabelText('Tahsil edilen tutar (₺)')).toHaveAccessibleDescription(
      'Satır tutarından az girerseniz satır bölünür: kalan aynı dönemde BEKLİYOR kalır.',
    );
    expect(form.getByText('0 / 500')).toBeInTheDocument();

    await user.click(saveButton(form));

    const undo = await screen.findByRole('button', { name: 'Aralık 2026 tahsilatını geri al' });
    expect(sent.url).toBe('/api/jobs/j-4/revenue-lines/l-2/collect');
    expect(sent.body).toEqual({ version: 11, collectedOn: '2026-12-20', amount: '95000.00', note: null });
    const rows = within(screen.getByRole('region', { name: 'Gelir planı' })).getAllByRole('row');
    expect(rows[2]).toHaveTextContent('Aralık 2026₺95.000TAHSİL EDİLDİ20.12.2026');
    await waitFor(() => expect(undo).toHaveFocus());
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(
      await screen.findByText('Tahsilat kaydedildi. Tahsil edilen ₺95.000, geciken ₺95.000, kalan ₺190.000.'),
    ).toBeInTheDocument();
  });

  it('a partial amount as typed (tr-TR), another date and a note: the client sends what was typed, the server splits', async () => {
    const sent = world(planned());
    renderApp('/isler');
    const { user, form } = await openForm('Kasım 2026');
    await waitFor(() => expect(form.getByLabelText('Tahsilat tarihi')).toHaveValue('2026-12-20'));

    fireEvent.change(form.getByLabelText('Tahsilat tarihi'), { target: { value: '2026-12-02' } });
    await user.clear(form.getByLabelText('Tahsil edilen tutar (₺)'));
    await user.type(form.getByLabelText('Tahsil edilen tutar (₺)'), '30.000,50');
    await user.type(form.getByLabelText(/^Not/), 'EFT, dekont 4471');
    expect(form.getByText('16 / 500')).toBeInTheDocument();
    await user.click(saveButton(form));

    await waitFor(() =>
      expect(sent.body).toEqual({
        version: 11,
        collectedOn: '2026-12-02',
        amount: '30000.50',
        note: 'EFT, dekont 4471',
      }),
    );
  });

  it('S-4: field errors under their fields, all at once; the form stays open with what was typed', async () => {
    world(planned(), () =>
      problem(400, 'validation', 'Doğrulama hatası.', {
        collectedOn: ['Tahsilat tarihi bugünden sonra olamaz.'],
        amount: ['Tutar satır tutarını (₺95.000) aşamaz.'],
        note: ['Not en çok 500 karakter olabilir.'],
      }),
    );
    renderApp('/isler');
    const { user, form } = await openForm();
    await user.clear(form.getByLabelText('Tahsil edilen tutar (₺)'));
    await user.type(form.getByLabelText('Tahsil edilen tutar (₺)'), '95.000,01');

    await user.click(saveButton(form));

    expect(await form.findByText('Tutar satır tutarını (₺95.000) aşamaz.')).toBeInTheDocument();
    expect(form.getByLabelText('Tahsilat tarihi')).toHaveAccessibleDescription(
      'Tahsilat tarihi bugünden sonra olamaz.',
    );
    expect(form.getByLabelText('Tahsilat tarihi')).toHaveAttribute('aria-invalid', 'true');
    expect(form.getByLabelText('Tahsil edilen tutar (₺)')).toHaveAccessibleDescription(
      /Tutar satır tutarını \(₺95\.000\) aşamaz\.$/,
    );
    expect(form.getByLabelText(/^Not/)).toHaveAccessibleDescription(/Not en çok 500 karakter olabilir\.$/);
    expect(form.getByLabelText('Tahsil edilen tutar (₺)')).toHaveValue('95.000,01');
    expect(saveButton(form)).toBeEnabled();
  });

  it('S-2 while saving: "Kaydediliyor…", both buttons and the fields inactive', async () => {
    world(planned(), async () => {
      await delay('infinite');
      return HttpResponse.json(decemberCollected());
    });
    renderApp('/isler');
    const { user, form } = await openForm();

    await user.click(saveButton(form));

    expect(await form.findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
    expect(form.getByRole('button', { name: 'Vazgeç' })).toBeDisabled();
    expect(form.getByLabelText('Tahsil edilen tutar (₺)')).toBeDisabled();
  });

  it('S-7: someone changed the job — nothing was written; "Güncel hali göster" closes the form and reloads', async () => {
    let reads = 0;
    world(planned(), () =>
      problem(409, 'job/conflict', 'Bu iş siz bakarken değişti. Güncel hali görüp yeniden deneyin.'),
    );
    server.use(
      http.get('*/api/jobs/:id', () => {
        reads += 1;
        return HttpResponse.json(reads === 1 ? planned() : decemberCollected());
      }),
    );
    renderApp('/isler');
    const { user, form } = await openForm();

    await user.click(saveButton(form));

    const alert = await form.findByRole('alert');
    expect(alert).toHaveTextContent(
      'Bu iş siz bakarken değişti. Tahsilat işlenmedi. Güncel hali görüp yeniden deneyin.',
    );
    expect(saveButton(form)).toBeDisabled();
    await user.click(form.getByRole('button', { name: 'Güncel hali göster' }));

    expect(
      await screen.findByRole('button', { name: 'Aralık 2026 tahsilatını geri al' }),
    ).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('S-9: no right — "Bu işlem için yetkiniz yok. Tahsilat işlenmedi."', async () => {
    world(planned(), () => problem(403, 'forbidden', 'Bu işlem için yetkiniz yok.'));
    renderApp('/isler');
    const { user, form } = await openForm();

    await user.click(saveButton(form));

    expect(await form.findByRole('alert')).toHaveTextContent(
      'Bu işlem için yetkiniz yok. Tahsilat işlenmedi.',
    );
  });

  it('S-10: the job was cancelled while the form was open — "İş iptal edilmiş, tahsilat işlenemez."', async () => {
    world(planned(), () => problem(422, 'job/cancelled', 'İş iptal edilmiş, tahsilat işlenemez.'));
    renderApp('/isler');
    const { user, form } = await openForm();

    await user.click(saveButton(form));

    expect(await form.findByRole('alert')).toHaveTextContent(
      'İş iptal edilmiş, tahsilat işlenemez. Hiçbir şey değişmedi.',
    );
    expect(saveButton(form)).toBeDisabled();
  });

  it('"Vazgeç" and Escape change nothing and give the focus back to the row\'s button', async () => {
    const sent = world(planned());
    renderApp('/isler');
    const { user, region } = await openForm();
    const trigger = within(region).getByRole('button', { name: 'Aralık 2026 satırını tahsil et' });

    await user.click(screen.getByRole('button', { name: 'Vazgeç' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();

    await user.click(trigger);
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(trigger).toHaveFocus();
    expect(sent.body).toBeNull();
  });
});
