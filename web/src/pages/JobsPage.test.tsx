import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { Role } from '../scorecard/useScorecard';
import { emptyScorecard, jobList, jobListFor, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const signedIn = (role: Role = 'Owner') =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
  );

const rows = () => within(screen.getByRole('table')).getAllByRole('row').slice(1);

describe('JobsPage', () => {
  it('S-1: header total and counts, filter, list with source quote or "teklifsiz", first job selected with its note', async () => {
    signedIn();
    renderApp('/isler');

    expect(await screen.findByRole('heading', { name: 'Aktif işler — ₺455.000' })).toBeInTheDocument();
    expect(screen.getByText(/2 aktif · 1 tamamlandı · 1 iptal · Tüm tutarlar KDV hariç/)).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: /Durum/ })).toHaveValue('Active');
    expect(rows()).toHaveLength(2);
    expect(rows()[0]).toHaveTextContent('Bakım ve işletme sözleşmesi 2027');
    expect(rows()[0]).toHaveTextContent('İŞ-004 · teklifsiz');
    expect(rows()[0]).toHaveTextContent('₺240.000');
    expect(rows()[0]).toHaveTextContent('AKTİF');
    expect(rows()[0]).toHaveTextContent('20.11.2026');
    expect(rows()[1]).toHaveTextContent('İŞ-001 · TKF-2025-001');
    const panel = await screen.findByRole('region', { name: 'İŞ-004 ayrıntısı' });
    expect(panel).toHaveTextContent('Gelir planı kurulmadı.');
    expect(screen.getByText(/Sözleşme kuralı:/)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: '+ Teklifsiz iş' })).toBeInTheDocument();
  });

  it('the filter asks the server; the header stays all-time; a final job is listed after the active ones', async () => {
    signedIn();
    const asked: (string | null)[] = [];
    server.use(
      http.get('*/api/jobs', ({ request }) => {
        const status = new URL(request.url).searchParams.get('status');
        asked.push(status);
        return HttpResponse.json(jobListFor(status));
      }),
    );
    renderApp('/isler');
    const user = userEvent.setup();
    await screen.findByRole('table');

    await user.selectOptions(screen.getByRole('combobox', { name: /Durum/ }), 'Tümü');
    await waitFor(() => expect(rows()).toHaveLength(4));
    expect(rows().map((r) => r.querySelector('.tiny')?.textContent?.split(' · ')[0])).toEqual([
      'İŞ-004',
      'İŞ-001',
      'İŞ-003',
      'İŞ-002',
    ]);
    await user.selectOptions(screen.getByRole('combobox', { name: /Durum/ }), 'İPTAL');
    await waitFor(() => expect(rows()).toHaveLength(1));
    expect(rows()[0]).toHaveTextContent('İPTAL');
    expect(screen.getByRole('heading', { name: 'Aktif işler — ₺455.000' })).toBeInTheDocument();
    expect(asked).toEqual(['Active', 'All', 'Cancelled']);
  });

  it('S-2: no job yet — "Henüz iş yok" with "+ Teklifsiz iş" for the Owner', async () => {
    signedIn();
    server.use(
      http.get('*/api/jobs', () =>
        HttpResponse.json(
          jobList({ items: [], summary: { activeTotal: '0.00', active: 0, completed: 0, cancelled: 0 } }),
        ),
      ),
    );
    renderApp('/isler');

    expect(await screen.findByText('Henüz iş yok')).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: '+ Teklifsiz iş' })).toHaveLength(2);
  });

  it('S-2 for Sales: no "+ Teklifsiz iş" anywhere', async () => {
    signedIn('Sales');
    server.use(
      http.get('*/api/jobs', () =>
        HttpResponse.json(
          jobList({
            items: [],
            canOpen: false,
            summary: { activeTotal: '0.00', active: 0, completed: 0, cancelled: 0 },
          }),
        ),
      ),
    );
    renderApp('/isler');

    expect(await screen.findByText('Henüz iş yok')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '+ Teklifsiz iş' })).not.toBeInTheDocument();
  });

  it('S-3: no job matches the filter — "Filtreyi temizle" shows every job', async () => {
    signedIn();
    server.use(
      http.get('*/api/jobs', ({ request }) => {
        const status = new URL(request.url).searchParams.get('status');
        return HttpResponse.json(status === 'All' ? jobListFor('All') : jobList({ items: [] }));
      }),
    );
    renderApp('/isler');

    expect(await screen.findByText('Bu filtreye uyan iş yok')).toBeInTheDocument();
    await userEvent.setup().click(screen.getByRole('button', { name: 'Filtreyi temizle' }));
    await waitFor(() => expect(rows()).toHaveLength(4));
    expect(screen.getByRole('combobox', { name: /Durum/ })).toHaveValue('All');
  });

  it('S-4 and S-5: a skeleton while loading; a failure offers "Tekrar dene"', async () => {
    signedIn();
    let fail = true;
    server.use(
      http.get('*/api/jobs', () =>
        fail ? new HttpResponse(null, { status: 503 }) : HttpResponse.json(jobListFor('Active')),
      ),
    );
    renderApp('/isler');

    expect((await screen.findAllByTestId('skeleton-row')).length).toBeGreaterThan(0);
    expect(await screen.findByRole('heading', { name: 'İşler yüklenemedi' })).toBeInTheDocument();
    fail = false;
    await userEvent.setup().click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByRole('heading', { name: 'Aktif işler — ₺455.000' })).toBeInTheDocument();
  });

  it('a row is chosen by click or by Enter; the panel follows', async () => {
    signedIn();
    renderApp('/isler');
    const user = userEvent.setup();
    await screen.findByRole('region', { name: 'İŞ-004 ayrıntısı' });

    rows()[1]?.focus();
    await user.keyboard('{Enter}');

    expect(await screen.findByRole('region', { name: 'İŞ-001 ayrıntısı' })).toBeInTheDocument();
    expect(rows()[1]).toHaveAttribute('aria-selected', 'true');
  });

  it('/isler/IS-003 opens with that job selected, even a final one', async () => {
    signedIn();
    renderApp('/isler/IS-003');

    expect(await screen.findByRole('region', { name: 'İŞ-003 ayrıntısı' })).toBeInTheDocument();
    expect(screen.getByRole('combobox', { name: /Durum/ })).toHaveValue('All');
  });

  it('review 0003 round 3, L-1: on /isler/IS-003 a filter that leaves the job out lists that filter, never "bulunamadı"', async () => {
    signedIn();
    const { router } = renderApp('/isler/IS-003');
    const user = userEvent.setup();
    await screen.findByRole('region', { name: 'İŞ-003 ayrıntısı' });

    await user.selectOptions(screen.getByRole('combobox', { name: /Durum/ }), 'Aktif');

    await waitFor(() => expect(rows()).toHaveLength(2));
    await waitFor(() => expect(router.state.location.pathname).toBe('/isler'));
    expect(screen.getByRole('combobox', { name: /Durum/ })).toHaveValue('Active');
    expect(await screen.findByRole('region', { name: 'İŞ-004 ayrıntısı' })).toBeInTheDocument();
    expect(rows()[0]).toHaveAttribute('aria-selected', 'true');
    expect(screen.queryByText(/numaralı iş bulunamadı/)).not.toBeInTheDocument();
  });

  it('an unknown address says so instead of showing another job', async () => {
    signedIn();
    renderApp('/isler/IS-999');

    expect(await screen.findByText('IS-999 numaralı iş bulunamadı.')).toBeInTheDocument();
    expect(screen.queryByRole('region', { name: /ayrıntısı$/ })).not.toBeInTheDocument();
  });

  it('S-11: a Viewer opening /isler by address sees "no access"; the jobs are never asked', async () => {
    let asked = false;
    signedIn('Viewer');
    server.use(
      http.get('*/api/jobs', () => {
        asked = true;
        return HttpResponse.json({});
      }),
    );
    const { router } = renderApp('/isler');

    expect(
      await screen.findByRole('heading', { name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/İş ve Gelir Planı'nı Sahip, Satış ve Finans görür/)).toBeInTheDocument();
    expect(asked).toBe(false);
    await userEvent.setup().click(screen.getByRole('link', { name: 'Karneye dön' }));
    await waitFor(() => expect(router.state.location.pathname).toBe('/'));
  });
});

describe('JobsPage — gelir planı (spec 0004)', () => {
  it('S-1: jobs without a plan carry "plan yok"; a planned job does not', async () => {
    signedIn();
    server.use(http.get('*/api/jobs', () => HttpResponse.json(jobListFor('All'))));
    renderApp('/isler');
    await screen.findByRole('region', { name: /ayrıntısı$/ }, { timeout: 3000 });

    const byNumber = (number: string) => rows().find((r) => r.textContent?.includes(number));
    expect(byNumber('İŞ-004')).toHaveTextContent('İŞ-004 · teklifsiz · plan yok');
    expect(byNumber('İŞ-003')).toHaveTextContent('plan yok');
    expect(byNumber('İŞ-001')).not.toHaveTextContent('plan yok');
    expect(byNumber('İŞ-002')).not.toHaveTextContent('plan yok');
  });
});
