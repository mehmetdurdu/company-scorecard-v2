import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { Role } from '../scorecard/useScorecard';
import {
  emptyScorecard,
  jobDetail,
  jobItems,
  jobListFor,
  pipeline,
  pipelineItems,
  problem,
  quoteDetail,
  server,
  token,
} from '../test/handlers';
import { renderApp } from '../test/render';

const won = quoteDetail({
  id: 'q-4',
  number: 'TKF-2026-001',
  title: 'Depo otomasyonu — Faz 1',
  customerTitle: 'Vega Lojistik A.Ş.',
  status: 'Won',
  currentAmount: '380000.00',
  currentRevision: 'R1',
  canEdit: false,
  canReassign: false,
  canOpenJob: true,
});

const showWon = (detail = won, role: Role = 'Owner') =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    http.get('*/api/quotes', () => HttpResponse.json({ ...pipeline, items: pipelineItems.slice(3, 4) })),
    http.get('*/api/quotes/:id', () => HttpResponse.json(detail)),
  );

// The first panel of a file loads on a cold start; under load (check --fast after a full run) 1 s was not enough.
const panel = async () => screen.findByRole('region', { name: /ayrıntısı$/ }, { timeout: 3000 });

describe('OpenJobForm (S-8)', () => {
  it('"İş aç" on a won quote: title prefilled, customer and amount shown read-only, start today; opens the job', async () => {
    let sent: unknown = null;
    showWon();
    server.use(
      http.post('*/api/quotes/:id/job', async ({ request, params }) => {
        sent = { quote: params.id, body: await request.json() };
        return HttpResponse.json(
          jobDetail({
            id: 'j-5',
            number: 'İŞ-005',
            address: 'IS-005',
            sourceQuoteId: 'q-4',
            sourceQuoteNumber: 'TKF-2026-001',
          }),
        );
      }),
    );
    const { router } = renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    expect(region).toHaveTextContent('İş açılışı bekliyor.');
    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form', { name: 'TKF-2026-001 teklifinden iş aç' });
    expect(within(form).getByLabelText('Başlık')).toHaveValue('Depo otomasyonu — Faz 1');
    expect(form).toHaveTextContent('MüşteriVega Lojistik A.Ş.');
    expect(form).toHaveTextContent('Sözleşme tutarı (KDV hariç)₺380.000');
    expect(form).toHaveTextContent('Son revizyonun (R1) tutarı; değiştirilemez.');
    expect(within(form).queryByLabelText(/tutar/i)).not.toBeInTheDocument(); // no amount input
    await waitFor(() => expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20'));
    await user.clear(within(form).getByLabelText('Başlık'));
    await user.type(within(form).getByLabelText('Başlık'), 'Depo otomasyonu — sözleşme');
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/isler/IS-005'));
    expect(sent).toEqual({
      quote: 'q-4',
      body: { title: 'Depo otomasyonu — sözleşme', startDate: '2026-12-20' },
    });
  });

  it('review 0003 L-1: after an earlier /isler/IS-… visit, the new job is never "bulunamadı" while the list refreshes', async () => {
    const opened = jobDetail({
      id: 'j-5',
      number: 'İŞ-005',
      address: 'IS-005',
      title: 'Depo otomasyonu — Faz 1',
      sourceQuoteId: 'q-4',
      sourceQuoteNumber: 'TKF-2026-001',
    });
    let release: () => void = () => {};
    const refreshed = new Promise<void>((resolve) => (release = resolve));
    showWon();
    server.use(
      http.post('*/api/quotes/:id/job', () => {
        // From now on the list holds the new job, but the refresh after the write is slow.
        server.use(
          http.get('*/api/jobs', async ({ request }) => {
            const status = new URL(request.url).searchParams.get('status');
            if (status === 'All') await refreshed; // as in the browser (QA, R-05): only "Tümü" is slow
            return HttpResponse.json(jobListFor(status, { items: [{ ...opened }, ...jobItems] }));
          }),
          http.get('*/api/jobs/:id', () => HttpResponse.json(opened)),
        );
        return HttpResponse.json(opened);
      }),
    );
    const { router } = renderApp('/isler/IS-001'); // fills the cached "Tümü" list without İŞ-005
    const user = userEvent.setup();
    expect(
      await screen.findByRole('region', { name: 'İŞ-001 ayrıntısı' }, { timeout: 3000 }),
    ).toBeInTheDocument();
    await user.click(screen.getByRole('link', { name: 'Teklif Hattı' }));
    const region = await panel();
    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form');
    await waitFor(() => expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20'));
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/isler/IS-005'));
    await new Promise((r) => setTimeout(r, 50)); // the stale list has rendered by now
    expect(screen.queryByText(/numaralı iş bulunamadı/)).not.toBeInTheDocument();
    release();
    expect(await screen.findByRole('region', { name: 'İŞ-005 ayrıntısı' })).toBeInTheDocument();
    expect(screen.queryByText(/numaralı iş bulunamadı/)).not.toBeInTheDocument();
  });

  it('the button is disabled while saving', async () => {
    showWon();
    server.use(http.post('*/api/quotes/:id/job', () => new Promise<never>(() => {})));
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form');
    await waitFor(() => expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20'));
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await within(form).findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
  });

  it('an empty title is refused under the field; nothing is sent', async () => {
    let sent = false;
    showWon();
    server.use(
      http.post('*/api/quotes/:id/job', () => {
        sent = true;
        return HttpResponse.json(jobDetail());
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form');
    await user.clear(within(form).getByLabelText('Başlık'));
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(within(form).getByText('Başlık boş olamaz.')).toBeInTheDocument();
    expect(sent).toBe(false);
  });

  it('"Bu teklif zaten bir işe dönüştü" names the job and leads to it', async () => {
    showWon();
    server.use(
      http.post('*/api/quotes/:id/job', () =>
        problem(409, 'job/quote-converted', 'Bu teklif zaten bir işe dönüştü: İŞ-007.', { job: ['İŞ-007'] }),
      ),
    );
    const { router } = renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form');
    await waitFor(() => expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20'));
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await within(region).findByText('Bu teklif zaten bir işe dönüştü.')).toBeInTheDocument();
    await user.click(within(region).getByRole('link', { name: 'İŞ-007 işine git' }));
    await waitFor(() => expect(router.state.location.pathname).toBe('/isler/IS-007'));
  });

  it('"Bu teklif kazanılmış değil" is shown when the quote is no longer won', async () => {
    showWon();
    server.use(
      http.post('*/api/quotes/:id/job', () =>
        problem(422, 'job/quote-not-won', 'Bu teklif kazanılmış değil.'),
      ),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İş aç' }));
    const form = within(region).getByRole('form');
    await waitFor(() => expect(within(form).getByLabelText('Başlangıç tarihi')).toHaveValue('2026-12-20'));
    await user.click(within(form).getByRole('button', { name: 'İşi aç' }));

    expect(await within(form).findByText('Bu teklif kazanılmış değil.')).toBeInTheDocument();
    expect(form).toHaveTextContent('Yalnız KAZANILDI teklifinden iş açılır.');
  });

  it.each(['Sales', 'Finance'] as const)('%s sees "İş açılışı bekliyor" without "İş aç"', async (role) => {
    showWon({ ...won, canOpenJob: false }, role);
    renderApp('/teklifler');
    const region = await panel();

    expect(region).toHaveTextContent('İş açılışı bekliyor.');
    expect(within(region).queryByRole('button', { name: 'İş aç' })).not.toBeInTheDocument();
  });

  it('a quote that became a job shows "İş açıldı: İŞ-NNN", linked to the job', async () => {
    showWon({ ...won, canOpenJob: false, job: { id: 'j-5', number: 'İŞ-005', address: 'IS-005' } });
    server.use(
      http.get('*/api/quotes', () =>
        HttpResponse.json({
          ...pipeline,
          items: [...pipelineItems.slice(3, 4).map((i) => ({ ...i, hasJob: true }))],
        }),
      ),
    );
    const { router } = renderApp('/teklifler');
    const user = userEvent.setup();
    const region = await panel();

    // verify 0003 round 1, L-1: no "iş bekliyor" once the job is open — in the list nor in the panel.
    expect(screen.getByRole('table')).not.toHaveTextContent('iş bekliyor');
    expect(region).not.toHaveTextContent('iş bekliyor');
    expect(region).toHaveTextContent('KAZANILDI');

    expect(region).toHaveTextContent('İş açıldı: İŞ-005 · ₺380.000');
    expect(region).not.toHaveTextContent('İş açılışı bekliyor');
    expect(within(region).queryByRole('button', { name: 'İş aç' })).not.toBeInTheDocument();
    await user.click(within(region).getByRole('link', { name: 'İŞ-005' }));
    await waitFor(() => expect(router.state.location.pathname).toBe('/isler/IS-005'));
  });
});
