import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

const signedIn = () => server.use(http.post('*/api/auth/refresh', () => token()));

describe('ScorecardPage', () => {
  it('S-2: shows every section of the empty scorecard', async () => {
    signedIn();
    renderApp('/');

    expect(await screen.findByRole('heading', { name: 'Çeyreğin durumu' })).toBeInTheDocument();
    expect(screen.getByText('Tüm tutarlar KDV hariç')).toBeInTheDocument();
    for (const label of [
      'Q4 HEDEFİ → GERÇEKLEŞEN',
      'AÇIK TEKLİF HATTI',
      'BU AY GELİR − GİDER',
      'GECİKEN TAHSİLAT',
    ]) {
      const card = screen.getByRole('region', { name: label });
      expect(within(card).getByText('Henüz veri yok')).toBeInTheDocument();
    }
    expect(
      within(screen.getByRole('region', { name: 'Aylık hedef vs gerçekleşme' })).getByText(
        'Henüz gösterilecek veri yok',
      ),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Geciken tahsilatlar' })).getByText('Henüz veri yok'),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Gider dağılımı' })).getByText('Henüz veri yok'),
    ).toBeInTheDocument();
  });

  it('labels follow the API period, not the browser clock', async () => {
    signedIn();
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({ ...emptyScorecard, quarter: '2027 Q1', month: 1 }),
      ),
    );
    renderApp('/');

    expect(await screen.findByRole('region', { name: 'Q1 HEDEFİ → GERÇEKLEŞEN' })).toBeInTheDocument();
    expect(screen.getByText('GİDER DAĞILIMI — OCAK')).toBeInTheDocument();
  });

  it('S-12: the open pipeline card shows the total and "N teklif · M\'i revizyonda", linking to Teklif Hattı', async () => {
    signedIn();
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({
          ...emptyScorecard,
          heroCards: emptyScorecard.heroCards.map((c) =>
            c.key === 'open-pipeline' ? { ...c, value: '1855000.00', count: 4, subCount: 1 } : c,
          ),
        }),
      ),
    );
    const { router } = renderApp('/');

    const card = await screen.findByRole('link', { name: 'AÇIK TEKLİF HATTI' });
    expect(card).toHaveTextContent('₺1.855.000');
    expect(card).toHaveTextContent("4 teklif · 1'i revizyonda");
    expect(
      within(screen.getByRole('region', { name: 'GECİKEN TAHSİLAT' })).getByText('Henüz veri yok'),
    ).toBeInTheDocument();
    await userEvent.setup().click(card);
    expect(router.state.location.pathname).toBe('/teklifler');
  });

  it('S-12: for a Viewer the card is not a link', async () => {
    signedIn();
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({
          ...emptyScorecard,
          role: 'Viewer',
          heroCards: emptyScorecard.heroCards.map((c) =>
            c.key === 'open-pipeline' ? { ...c, value: '1855000.00', count: 4, subCount: 1 } : c,
          ),
        }),
      ),
    );
    renderApp('/');

    expect(await screen.findByRole('region', { name: 'AÇIK TEKLİF HATTI' })).toHaveTextContent('₺1.855.000');
    expect(screen.queryByRole('link', { name: 'AÇIK TEKLİF HATTI' })).not.toBeInTheDocument();
  });

  it('S-3: shows the skeleton while loading', async () => {
    signedIn();
    server.use(http.get('*/api/scorecard', () => new Promise(() => {})));
    renderApp('/');

    expect(await screen.findByRole('status')).toHaveTextContent('Karne yükleniyor…');
    expect(screen.getAllByTestId('skeleton-card')).toHaveLength(4);
  });

  it('S-4: a failed load offers "Tekrar dene", which loads again', async () => {
    signedIn();
    let serverRecovered = false;
    let callsAfterRecovery = 0;
    server.use(
      http.get('*/api/scorecard', () => {
        if (!serverRecovered) return new HttpResponse(null, { status: 500 });
        callsAfterRecovery += 1;
        return HttpResponse.json(emptyScorecard);
      }),
    );
    renderApp('/');

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('Karne yüklenemedi');
    serverRecovered = true;
    await userEvent.setup().click(within(alert).getByRole('button', { name: 'Tekrar dene' }));

    expect(await screen.findByRole('heading', { name: 'Çeyreğin durumu' })).toBeInTheDocument();
    expect(callsAfterRecovery).toBeGreaterThanOrEqual(1);
  });
});
