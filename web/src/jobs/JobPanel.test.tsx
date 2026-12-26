import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { Role } from '../scorecard/useScorecard';
import { emptyScorecard, jobDetail, jobList, problem, samplePlan, server, token } from '../test/handlers';
import { renderApp } from '../test/render';
import type { JobDetail } from './api';

const showJob = (detail: JobDetail, role: Role = 'Owner') =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    http.get('*/api/jobs/:id', () => HttpResponse.json(detail)),
  );

// The first panel of a file loads on a cold start; under load (check --fast after a full run) 1 s was not enough.
const panel = async () => screen.findByRole('region', { name: /ayrıntısı$/ }, { timeout: 3000 });

describe('JobPanel', () => {
  it('S-1: number, customer, contract amount, start, "Teklifsiz" and the revenue-plan note', async () => {
    showJob(jobDetail());
    renderApp('/isler');
    const region = await panel();

    expect(region).toHaveTextContent('NumaraİŞ-004');
    expect(region).toHaveTextContent('MüşteriVega Lojistik A.Ş.');
    expect(region).toHaveTextContent('Sözleşme tutarı₺240.000');
    expect(region).toHaveTextContent('Başlangıç20.11.2026');
    expect(region).toHaveTextContent('Kaynak teklifTeklifsiz');
    expect(region).toHaveTextContent('Gelir planı kurulmadı.');
    expect(within(region).getByRole('group', { name: 'İş eylemleri' })).toBeInTheDocument();
  });

  it('the source quote links to Teklif Hattı with that quote pinned', async () => {
    showJob(jobDetail({ sourceQuoteId: 'q-7', sourceQuoteNumber: 'TKF-2025-001' }));
    const { router } = renderApp('/isler');
    const region = await panel();

    await userEvent.setup().click(within(region).getByRole('link', { name: 'TKF-2025-001' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/teklifler'));
    expect(router.state.location.search).toBe('?teklif=q-7');
  });

  it('S-7: "Tamamlandı" is confirmed, then sent with the version it was based on; the job stays in the panel', async () => {
    let sent: unknown = null;
    const completed = jobDetail({
      status: 'Completed',
      closedOn: '2026-12-20',
      closedBy: 'Selim Boreas',
      canEdit: false,
      version: 12,
    });
    showJob(jobDetail());
    server.use(
      http.post('*/api/jobs/:id/transitions', async ({ request }) => {
        sent = await request.json();
        // From now on the job is final: it leaves the "Aktif" list and reads back completed.
        server.use(
          http.get('*/api/jobs/:id', () => HttpResponse.json(completed)),
          http.get('*/api/jobs', () => HttpResponse.json(jobList({ items: [] }))),
        );
        return HttpResponse.json(completed);
      }),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Tamamlandı' }));
    const dialog = within(region).getByRole('alertdialog', {
      name: 'İŞ-004 tamamlandı olarak işaretlensin mi?',
    });
    expect(dialog).toHaveTextContent('Tamamlanan iş yeniden açılamaz ve değiştirilemez.');
    expect(within(dialog).queryByRole('textbox')).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole('button', { name: 'Tamamlandı' }));

    expect(await screen.findByText('Tamamlandı 20.12.2026 · Selim Boreas')).toBeInTheDocument();
    expect(sent).toEqual({ version: 11, action: 'Complete', note: null });
    expect(await screen.findByText('Bu filtrede başka iş kalmadı')).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'İŞ-004 ayrıntısı' })).toHaveTextContent(
      'İş sonuçlanmış, değiştirilemez.',
    );
  });

  it('S-7: "İptal et" takes an optional note; Escape closes the confirmation', async () => {
    let sent: unknown = null;
    showJob(jobDetail());
    server.use(
      http.post('*/api/jobs/:id/transitions', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json(jobDetail({ status: 'Cancelled', canEdit: false, version: 12 }));
      }),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İptal et' }));
    await user.keyboard('{Escape}');
    expect(within(region).queryByRole('alertdialog')).not.toBeInTheDocument();

    await user.click(within(region).getByRole('button', { name: 'İptal et' }));
    const dialog = within(region).getByRole('alertdialog', { name: 'İŞ-004 iptal edilsin mi?' });
    expect(dialog).toHaveTextContent('Kaynak teklif KAZANILDI kalır ve yeniden işe dönüşmez.');
    await user.type(within(dialog).getByLabelText(/Not/), 'Müşteri projeyi erteledi.');
    await user.click(within(dialog).getByRole('button', { name: 'İptal et' }));

    await waitFor(() =>
      expect(sent).toEqual({ version: 11, action: 'Cancel', note: 'Müşteri projeyi erteledi.' }),
    );
  });

  it('S-7: a too long note comes back under the field', async () => {
    showJob(jobDetail());
    server.use(
      http.post('*/api/jobs/:id/transitions', () =>
        problem(400, 'validation', 'Girilen bilgiler geçersiz.', {
          note: ['İptal notu en fazla 2.000 karakter olabilir.'],
        }),
      ),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'İptal et' }));
    await user.click(
      within(region).getByRole('alertdialog').querySelector('button[type="submit"]') as HTMLElement,
    );

    expect(
      await within(region).findByText('İptal notu en fazla 2.000 karakter olabilir.'),
    ).toBeInTheDocument();
    expect(within(region).getByLabelText(/Not/)).toHaveAttribute('aria-invalid', 'true');
  });

  it('S-7: the confirm button is disabled while saving', async () => {
    showJob(jobDetail());
    server.use(http.post('*/api/jobs/:id/transitions', () => new Promise<never>(() => {})));
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Tamamlandı' }));
    await user.click(
      within(within(region).getByRole('alertdialog')).getByRole('button', { name: 'Tamamlandı' }),
    );

    expect(await within(region).findByRole('button', { name: 'Kaydediliyor…' })).toBeDisabled();
  });

  it('S-9: someone changed the job first — "Güncel hali göster" reloads it', async () => {
    let version = 11;
    server.use(
      http.post('*/api/auth/refresh', () => token()),
      http.get('*/api/scorecard', () => HttpResponse.json(emptyScorecard)),
      http.get('*/api/jobs/:id', () => HttpResponse.json(jobDetail({ version }))),
      http.post('*/api/jobs/:id/transitions', () =>
        problem(409, 'job/conflict', 'Bu iş siz bakarken değişti. Güncel hali görüp yeniden deneyin.'),
      ),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Tamamlandı' }));
    await user.click(
      within(within(region).getByRole('alertdialog')).getByRole('button', { name: 'Tamamlandı' }),
    );
    expect(await within(region).findByText('Bu iş siz bakarken değişti.')).toBeInTheDocument();
    expect(within(region).queryByRole('group', { name: 'İş eylemleri' })).not.toBeInTheDocument();

    version = 12;
    await user.click(within(region).getByRole('button', { name: 'Güncel hali göster' }));
    // The reloaded version is a new panel: ask for it again.
    await waitFor(() => expect(screen.queryByText('Bu iş siz bakarken değişti.')).not.toBeInTheDocument());
    expect(within(await panel()).getByRole('group', { name: 'İş eylemleri' })).toBeInTheDocument();
  });

  it.each(['Sales', 'Finance'] as const)('S-10: %s reads the job without actions', async (role) => {
    showJob(jobDetail({ canEdit: false }), role);
    server.use(http.get('*/api/jobs', () => HttpResponse.json(jobList({ canOpen: false }))));
    renderApp('/isler');
    const region = await panel();

    expect(within(region).queryByRole('group', { name: 'İş eylemleri' })).not.toBeInTheDocument();
    expect(region).toHaveTextContent('İşleri yalnız Sahip açar ve kapatır.');
    expect(screen.queryByRole('button', { name: '+ Teklifsiz iş' })).not.toBeInTheDocument();
  });

  it('S-10: a cancelled job shows who closed it, when and why; no actions', async () => {
    showJob(
      jobDetail({
        status: 'Cancelled',
        closedOn: '2026-11-01',
        closedBy: 'Selim Boreas',
        cancelNote: 'Müşteri projeyi erteledi.',
        canEdit: false,
      }),
    );
    renderApp('/isler');
    const region = await panel();

    expect(region).toHaveTextContent('İptal 01.11.2026 · Selim Boreas: "Müşteri projeyi erteledi."');
    expect(region).toHaveTextContent('İPTAL');
    expect(region).toHaveTextContent('İş sonuçlanmış, değiştirilemez.');
    expect(within(region).queryByRole('group', { name: 'İş eylemleri' })).not.toBeInTheDocument();
  });

  it('a refused write (403) is shown; nothing changes', async () => {
    showJob(jobDetail());
    server.use(
      http.post('*/api/jobs/:id/transitions', () =>
        problem(403, 'auth/forbidden', 'Bu işlem için yetkiniz yok.'),
      ),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    const region = await panel();

    await user.click(within(region).getByRole('button', { name: 'Tamamlandı' }));
    await user.click(
      within(within(region).getByRole('alertdialog')).getByRole('button', { name: 'Tamamlandı' }),
    );

    expect(await within(region).findByText('Bu işlem için yetkiniz yok.')).toBeInTheDocument();
    expect(region).toHaveTextContent('AKTİF');
  });
});

describe('JobPanel — gelir planı (spec 0004)', () => {
  const planned = (over: Partial<JobDetail> = {}) =>
    jobDetail({ contractAmount: '285000.00', hasRevenuePlan: true, revenuePlan: samplePlan(), ...over });

  it('S-1: the plan with BEKLİYOR / GECİKTİ, its total equal to the contract and "Planı düzenle"', async () => {
    showJob(planned(), 'Finance');
    renderApp('/isler');
    const region = await panel();
    const plan = within(region).getByRole('region', { name: 'Gelir planı' });

    expect(plan).toHaveTextContent('Gelir planı · 3 eşit taksit');
    expect(plan).toHaveTextContent('son değişiklik 20.12.2026 · Murat Kaya');
    const rows = within(plan).getAllByRole('row');
    expect(rows[1]).toHaveTextContent('Kasım 2026₺95.000GECİKTİ');
    expect(rows[2]).toHaveTextContent('Aralık 2026₺95.000BEKLİYOR');
    expect(rows[3]).toHaveTextContent('Ocak 2027₺95.000BEKLİYOR');
    expect(rows[4]).toHaveTextContent('Toplam₺285.000= sözleşme tutarı');
    expect(within(region).getByRole('button', { name: 'Planı düzenle' })).toBeInTheDocument();
    expect(region).not.toHaveTextContent('Gelir planı kurulmadı.');
  });

  it('S-1: kuruş shows only where it is there, and the total loses none', async () => {
    showJob(
      planned({
        contractAmount: '775000.00',
        revenuePlan: samplePlan({
          installments: 2,
          lines: [
            { period: '2026-12', amount: '387499.99', status: 'Pending', overdue: false },
            { period: '2027-01', amount: '387500.01', status: 'Pending', overdue: false },
          ],
          total: '775000.00',
        }),
      }),
    );
    renderApp('/isler');
    const plan = within(await panel()).getByRole('region', { name: 'Gelir planı' });

    expect(plan).toHaveTextContent('₺387.499,99');
    expect(plan).toHaveTextContent('₺387.500,01');
    expect(plan).toHaveTextContent('Toplam₺775.000= sözleşme tutarı');
  });

  it('S-2: an AKTİF job without a plan — Owner and Finance see "Gelir planı kur"; Finance never sees Tamamlandı / İptal et', async () => {
    showJob(jobDetail({ canEdit: false }), 'Finance');
    renderApp('/isler');
    const region = await panel();

    expect(region).toHaveTextContent('Gelir planı kurulmadı. Sözleşme tutarını aylara dağıtın.');
    expect(within(region).getByRole('button', { name: 'Gelir planı kur' })).toBeInTheDocument();
    expect(within(region).queryByRole('button', { name: 'Tamamlandı' })).not.toBeInTheDocument();
    expect(within(region).queryByRole('button', { name: 'İptal et' })).not.toBeInTheDocument();
  });

  it('S-8: Sales reads the plan; no plan button', async () => {
    showJob(planned({ canEdit: false, canEditPlan: false }), 'Sales');
    renderApp('/isler');
    const region = await panel();

    expect(within(region).getByRole('region', { name: 'Gelir planı' })).toBeInTheDocument();
    expect(region).toHaveTextContent('Gelir planını Sahip ve Finans düzenler.');
    expect(within(region).queryByRole('button', { name: 'Planı düzenle' })).not.toBeInTheDocument();
    expect(within(region).queryByRole('button', { name: 'Gelir planı kur' })).not.toBeInTheDocument();
  });

  it("S-8: a final job's plan is read-only; a final job without a plan offers no plan", async () => {
    showJob(
      planned({ status: 'Completed', closedOn: '2026-12-20', canEdit: false, canEditPlan: false }),
      'Owner',
    );
    const { unmount } = renderApp('/isler');
    const region = await panel();

    expect(region).toHaveTextContent('İş sonuçlanmış; gelir planı değiştirilemez.');
    expect(within(region).queryByRole('button', { name: 'Planı düzenle' })).not.toBeInTheDocument();
    unmount();

    showJob(jobDetail({ status: 'Cancelled', closedOn: '2026-12-20', canEdit: false, canEditPlan: false }));
    renderApp('/isler');
    expect(within(await panel()).queryByRole('button', { name: 'Gelir planı kur' })).not.toBeInTheDocument();
  });
});
