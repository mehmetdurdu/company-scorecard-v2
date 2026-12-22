import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import type { Pipeline } from '../quotes/api';
import { emptyScorecard, pipeline, pipelineItems, quoteDetail, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const signedIn = (role: 'Owner' | 'Sales' | 'Finance' = 'Owner') =>
  server.use(
    http.post('*/api/auth/refresh', () => token()),
    http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
  );

describe('PipelinePage', () => {
  it('S-1: header figures, filters, list with age and expiry, first quote selected with its chain', async () => {
    signedIn();
    renderApp('/teklifler');

    expect(
      await screen.findByRole('heading', { name: 'Açık teklifler — ₺2.217.750,50' }),
    ).toBeInTheDocument();
    expect(
      screen.getByText(
        /3 açık · 1'i revizyonda · 2026 Q4 kazanılan 1 · kaybedilen 1 · kazanma oranı %50 \(tutar bazında %38\)/,
      ),
    ).toBeInTheDocument();
    expect(screen.getByRole('group', { name: 'Filtreler' })).toBeInTheDocument();
    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1);
    expect(rows).toHaveLength(3);
    expect(rows[0]).toHaveTextContent('Güneş santrali EPC');
    expect(rows[0]).toHaveTextContent('TKF-2026-003 · R2');
    expect(rows[0]).toHaveTextContent('₺1.840.000');
    expect(rows[0]).toHaveTextContent('REVİZYONDA');
    expect(rows[0]).toHaveTextContent('25 g');
    expect(rows[2]).toHaveTextContent('süresi geçti');
    expect(await screen.findByText('TKF-2026-003 — REVİZYON GEÇMİŞİ')).toBeInTheDocument();
    expect(screen.getByText(/Revizyon kuralı:/)).toBeInTheDocument();
    expect(screen.getByText(/Kazanılınca ne olur\?/)).toBeInTheDocument();
  });

  it('final quotes show "—" for age and their outcome; no decisions show the win rate as "—"', async () => {
    signedIn();
    server.use(
      http.get('*/api/quotes', () =>
        HttpResponse.json({
          ...pipeline,
          winRateByCount: null,
          winRateByAmount: null,
          wonCount: 0,
          lostCount: 0,
          items: pipelineItems.slice(3),
        } satisfies Pipeline),
      ),
    );
    renderApp('/teklifler');

    const rows = (await screen.findAllByRole('row')).slice(1);
    const age = (row: HTMLElement | undefined) =>
      within(row as HTMLElement)
        .getAllByRole('cell')
        .at(-1);
    expect(rows[0]).toHaveTextContent('KAZANILDI · iş bekliyor');
    expect(age(rows[0])).toHaveTextContent(/^—$/);
    expect(rows[1]).toHaveTextContent('KAYBEDİLDİ · fiyat');
    expect(age(rows[1])).toHaveTextContent(/^—$/);
    expect(screen.getByText(/kazanma oranı — \(tutar bazında —\)/)).toBeInTheDocument();
  });

  it('filters ask the server with status, quarter and owner', async () => {
    signedIn();
    const queries: string[] = [];
    server.use(
      http.get('*/api/quotes', ({ request }) => {
        queries.push(new URL(request.url).search);
        return HttpResponse.json(pipeline);
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();

    const filters = await screen.findByRole('group', { name: 'Filtreler' });
    await user.selectOptions(within(filters).getByLabelText(/Durum:/), 'All');
    await user.selectOptions(within(filters).getByLabelText(/Dönem:/), '2026 Q3');
    await user.selectOptions(within(filters).getByLabelText(/Sorumlu:/), 'Aslı Demir');

    await waitFor(() => expect(queries.at(-1)).toBe('?status=All&year=2026&quarter=3&owner=u-sales'));
    expect(queries[0]).toBe('?status=Open');
  });

  it('S-1: an open quote shows its age in days in the age column', async () => {
    signedIn();
    renderApp('/teklifler');

    const rows = (await screen.findAllByRole('row')).slice(1);
    expect(
      within(rows[0] as HTMLElement)
        .getAllByRole('cell')
        .at(-1),
    ).toHaveTextContent(/^25 g$/);
  });

  it('S-8: a quote closed under "Açık" stays in the panel with its result instead of jumping to another', async () => {
    signedIn();
    let won = false;
    const detail = (id: string) =>
      id === 'q-2'
        ? quoteDetail({
            id,
            number: 'TKF-2026-004',
            ...(won
              ? { status: 'Won' as const, canEdit: false, canReassign: false }
              : { status: 'Sent' as const }),
          })
        : quoteDetail({ id });
    server.use(
      http.get('*/api/quotes', () =>
        HttpResponse.json({
          ...pipeline,
          items: won ? pipelineItems.slice(0, 3).filter((i) => i.id !== 'q-2') : pipelineItems.slice(0, 3),
        } satisfies Pipeline),
      ),
      http.get('*/api/quotes/:id', ({ params }) => HttpResponse.json(detail(String(params.id)))),
      http.post('*/api/quotes/:id/transitions', ({ params }) => {
        won = true;
        return HttpResponse.json(detail(String(params.id)));
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();

    await user.click((await screen.findAllByRole('row'))[2] as HTMLElement);
    const region = await screen.findByRole('region', { name: 'TKF-2026-004 ayrıntısı' });
    await user.click(within(region).getByRole('button', { name: 'Sonuçlandır' }));
    await user.click(within(region).getByLabelText('Kazanıldı'));
    await user.click(within(region).getByRole('button', { name: 'Sonucu kaydet' }));

    await waitFor(() => expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(3));
    const after = screen.getByRole('region', { name: 'TKF-2026-004 ayrıntısı' });
    expect(after).toHaveTextContent('İş açılışı bekliyor.');
    expect(screen.queryByRole('region', { name: 'TKF-2026-003 ayrıntısı' })).not.toBeInTheDocument();
  });

  /** The first quote, shown without any click; `remaining` is the open list once it is won. */
  const closeFirstQuoteWithoutClicking = async (remaining: Pipeline['items']) => {
    let won = false;
    const detail = (id: string) =>
      id === 'q-1'
        ? quoteDetail(
            won
              ? { status: 'Won' as const, canEdit: false, canReassign: false }
              : { status: 'Sent' as const },
          )
        : quoteDetail({ id });
    server.use(
      http.get('*/api/quotes', () =>
        HttpResponse.json({
          ...pipeline,
          items: won ? remaining : pipelineItems.slice(0, 3),
        } satisfies Pipeline),
      ),
      http.get('*/api/quotes/:id', ({ params }) => HttpResponse.json(detail(String(params.id)))),
      http.post('*/api/quotes/:id/transitions', ({ params }) => {
        won = true;
        return HttpResponse.json(detail(String(params.id)));
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();

    const region = await screen.findByRole('region', { name: 'TKF-2026-003 ayrıntısı' });
    await user.click(within(region).getByRole('button', { name: 'Sonuçlandır' }));
    await user.click(within(region).getByLabelText('Kazanıldı'));
    await user.click(within(region).getByRole('button', { name: 'Sonucu kaydet' }));
  };

  it('S-8: the first quote, shown without a click, stays in the panel once closed under "Açık"', async () => {
    signedIn();
    await closeFirstQuoteWithoutClicking(pipelineItems.slice(1, 3));

    await waitFor(() => expect(within(screen.getByRole('table')).getAllByRole('row')).toHaveLength(3));
    expect(screen.getByRole('region', { name: 'TKF-2026-003 ayrıntısı' })).toHaveTextContent(
      'İş açılışı bekliyor.',
    );
    expect(screen.queryByRole('region', { name: /TKF-2026-004/ })).not.toBeInTheDocument();
  });

  it('S-8: closing the last open quote keeps its result in the panel, not "Henüz teklif yok"', async () => {
    signedIn();
    await closeFirstQuoteWithoutClicking([]);

    expect(await screen.findByText('Bu filtrede başka teklif kalmadı')).toBeInTheDocument();
    expect(screen.getByRole('region', { name: 'TKF-2026-003 ayrıntısı' })).toHaveTextContent(
      'İş açılışı bekliyor.',
    );
    expect(screen.queryByText('Henüz teklif yok')).not.toBeInTheDocument();
  });

  it('a row is selected with the keyboard (Enter)', async () => {
    signedIn();
    renderApp('/teklifler');
    const user = userEvent.setup();
    const rows = (await screen.findAllByRole('row')).slice(1);

    rows[1]?.focus();
    await user.keyboard('{Enter}');

    expect(rows[1]).toHaveAttribute('aria-selected', 'true');
    expect(await screen.findByText('TKF-2026-003 — REVİZYON GEÇMİŞİ')).toBeInTheDocument(); // fixture detail
  });

  it('S-2: no quotes at all offers "Yeni teklif"', async () => {
    signedIn();
    server.use(
      http.get('*/api/quotes', () =>
        HttpResponse.json({ ...pipeline, openTotal: '0.00', openCount: 0, inRevisionCount: 0, items: [] }),
      ),
    );
    renderApp('/teklifler');

    expect(await screen.findByText('Henüz teklif yok')).toBeInTheDocument();
    expect(screen.getByRole('heading', { name: 'Açık teklifler — ₺0' })).toBeInTheDocument();
    expect(screen.getAllByRole('button', { name: '+ Yeni teklif' })).toHaveLength(2);
  });

  it('S-3: nothing matches the filters → "Filtreleri temizle" restores the default', async () => {
    signedIn();
    const queries: string[] = [];
    server.use(
      http.get('*/api/quotes', ({ request }) => {
        const search = new URL(request.url).search;
        queries.push(search);
        return HttpResponse.json(search === '?status=Lost' ? { ...pipeline, items: [] } : pipeline);
      }),
    );
    renderApp('/teklifler');
    const user = userEvent.setup();

    await user.selectOptions(await screen.findByLabelText(/Durum:/), 'Lost');
    expect(await screen.findByText('Bu filtreye uyan teklif yok')).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Filtreleri temizle' }));

    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(queries.at(-1)).toBe('?status=Open');
  });

  it('S-4: shows the skeleton list while loading', async () => {
    signedIn();
    server.use(http.get('*/api/quotes', () => new Promise(() => {})));
    renderApp('/teklifler');

    expect(await screen.findByRole('status')).toHaveTextContent('Teklif hattı yükleniyor…');
    expect(screen.getAllByTestId('skeleton-row')).toHaveLength(4);
  });

  it('S-5: a failed load offers "Tekrar dene", which loads again', async () => {
    signedIn();
    let recovered = false;
    server.use(
      http.get('*/api/quotes', () =>
        recovered ? HttpResponse.json(pipeline) : new HttpResponse(null, { status: 500 }),
      ),
    );
    renderApp('/teklifler');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Teklif hattı yüklenemedi');
    recovered = true;
    await userEvent.setup().click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByRole('table')).toBeInTheDocument();
  });

  it('Finance reads the pipeline but cannot open a quote', async () => {
    signedIn('Finance');
    renderApp('/teklifler');

    expect(await screen.findByRole('table')).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: '+ Yeni teklif' })).not.toBeInTheDocument();
  });

  it('spec 0003, G5: /teklifler?teklif=<id> pins that quote in the panel, even when it is not in the "Açık" list', async () => {
    signedIn();
    server.use(
      http.get('*/api/quotes/:id', ({ params }) =>
        HttpResponse.json(
          quoteDetail({
            id: String(params.id),
            number: 'TKF-2025-001',
            title: 'Fabrika enerji izleme sistemi',
            status: 'Won',
          }),
        ),
      ),
    );
    renderApp('/teklifler?teklif=q-7');

    const panel = await screen.findByRole('region', { name: 'TKF-2025-001 ayrıntısı' });
    expect(panel).toHaveTextContent('Fabrika enerji izleme sistemi');
    expect(screen.getByRole('combobox', { name: /Durum/ })).toHaveValue('Open');
    const rows = within(screen.getByRole('table')).getAllByRole('row').slice(1);
    expect(rows.some((r) => r.getAttribute('aria-selected') === 'true')).toBe(false);
  });
});
