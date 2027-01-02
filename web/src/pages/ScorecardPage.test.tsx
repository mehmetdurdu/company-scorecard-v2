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
    for (const label of ['Q4 HEDEFİ → GERÇEKLEŞEN', 'AÇIK TEKLİF HATTI', 'GECİKEN TAHSİLAT']) {
      const card = screen.getByRole('region', { name: label });
      expect(within(card).getByText('Henüz veri yok')).toBeInTheDocument();
    }
    // Spec 0006, G5 (plan R1 c, R-02, MehmetDurdu25, 2026-12-27): the sections outside this slice say so.
    // Spec 0007 (plan 0007 R1 b): the income − expense card and the breakdown are filled now; their empty state is S-11/S-12.
    expect(
      within(screen.getByRole('region', { name: 'BU AY GELİR − GİDER' })).getByText('Bu ay gider girilmemiş'),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Aylık hedef vs gerçekleşme' })).getByText(
        'Grafik sonraki sürümde',
      ),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Geciken tahsilatlar' })).getByText(
        'Liste sonraki sürümde · toplam yukarıdaki kartta',
      ),
    ).toBeInTheDocument();
    expect(
      within(screen.getByRole('region', { name: 'Gider dağılımı' })).getByText("Aralık'ta gider yok"),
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

  /** The scorecard with spec 0006's cards filled as given. */
  const withCards = (target: object, overdue: object = {}, role = 'Owner') =>
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({
          ...emptyScorecard,
          role,
          heroCards: emptyScorecard.heroCards.map((c) =>
            c.key === 'target-vs-actual'
              ? { ...c, ...target }
              : c.key === 'overdue-collections'
                ? { ...c, value: '180583.59', count: 3, subCount: 2, ...overdue }
                : c,
          ),
        }),
      ),
    );

  it('S-7: the target card shows actual, target, the rounded-down percent, a bar and the manual-target note', async () => {
    signedIn();
    withCards({ value: '172250.00', target: '250000.00', percent: 68, monthsTotal: '240000.00' });
    renderApp('/');

    const card = await screen.findByRole('region', { name: 'Q4 HEDEFİ → GERÇEKLEŞEN' });
    expect(card).toHaveTextContent('₺172.250');
    expect(card).toHaveTextContent('hedef ₺250.000 · %68');
    const bar = within(card).getByRole('progressbar', { name: 'Q4 hedefinin gerçekleşmesi' });
    expect(bar).toHaveAttribute('aria-valuenow', '68');
    expect(bar).toHaveAttribute('aria-valuetext', '%68');
    expect(within(card).getByText('elle hedef · aylar toplamı ₺240.000')).toBeInTheDocument();
    expect(within(card).queryByRole('link', { name: /Hedef gir/ })).not.toBeInTheDocument();
    const overdue = screen.getByRole('region', { name: 'GECİKEN TAHSİLAT' });
    expect(overdue).toHaveTextContent('₺180.583,59');
    expect(overdue).toHaveTextContent('3 satır · 2 iş');
  });

  it('S-8: no target — "Hedef girilmemiş"; the Owner gets "Hedef gir", which opens Hedefler', async () => {
    signedIn();
    withCards({ value: '171250.50', target: null, percent: null, monthsTotal: null });
    const { router } = renderApp('/');

    const card = await screen.findByRole('region', { name: 'Q4 HEDEFİ → GERÇEKLEŞEN' });
    expect(card).toHaveTextContent('₺171.250,50');
    expect(card).toHaveTextContent('Hedef girilmemiş');
    expect(within(card).queryByRole('progressbar')).not.toBeInTheDocument();
    await userEvent.setup().click(within(card).getByRole('link', { name: 'Hedef gir →' }));
    expect(router.state.location.pathname).toBe('/hedefler');
  });

  it.each(['Sales', 'Finance', 'Viewer'])('S-8: for %s there is no "Hedef gir" link', async (role) => {
    signedIn();
    withCards({ value: '171250.50', target: null, percent: null }, {}, role);
    renderApp('/');

    const card = await screen.findByRole('region', { name: 'Q4 HEDEFİ → GERÇEKLEŞEN' });
    expect(card).toHaveTextContent('Hedef girilmemiş');
    expect(within(card).queryByRole('link')).not.toBeInTheDocument();
  });

  it('S-9: over the target — the percent passes 100, the bar stays full', async () => {
    signedIn();
    withCards({ value: '268900.00', target: '240000.00', percent: 112, monthsTotal: null });
    renderApp('/');

    const card = await screen.findByRole('region', { name: 'Q4 HEDEFİ → GERÇEKLEŞEN' });
    expect(card).toHaveTextContent('hedef ₺240.000 · %112');
    expect(within(card).getByRole('progressbar')).toHaveAttribute('aria-valuenow', '100');
    expect(within(card).queryByText(/elle hedef/)).not.toBeInTheDocument();
  });

  it('a ₺0 target shows "hedef ₺0", no percent and no bar', async () => {
    signedIn();
    withCards({ value: '5000.00', target: '0.00', percent: null, monthsTotal: null });
    renderApp('/');

    const card = await screen.findByRole('region', { name: 'Q4 HEDEFİ → GERÇEKLEŞEN' });
    expect(card).toHaveTextContent('hedef ₺0');
    expect(card).not.toHaveTextContent('%');
    expect(within(card).queryByRole('progressbar')).not.toBeInTheDocument();
  });

  it('S-10: no overdue collection — "₺0" and "Geciken tahsilat yok"', async () => {
    signedIn();
    withCards({ value: '0.00', target: '240000.00', percent: 0 }, { value: '0.00', count: 0, subCount: 0 });
    renderApp('/');

    const card = await screen.findByRole('region', { name: 'GECİKEN TAHSİLAT' });
    expect(card).toHaveTextContent('₺0');
    expect(card).toHaveTextContent('Geciken tahsilat yok');
    expect(card).not.toHaveTextContent('satır');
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

describe('ScorecardPage — spec 0007: income − expense card and expense breakdown', () => {
  const card = (over: Record<string, unknown>) =>
    emptyScorecard.heroCards.map((c) => (c.key === 'month-income-minus-expense' ? { ...c, ...over } : c));

  const december = {
    ...emptyScorecard,
    heroCards: card({ value: '-72030.50', count: 5, income: '96400.00', expense: '168430.50' }),
    expenseBreakdown: [
      { category: 'Maaş', amount: '120000.00', percent: 71, belowOne: false },
      { category: 'Kira', amount: '35000.00', percent: 20, belowOne: false },
      { category: 'Pazarlama', amount: '8000.00', percent: 4, belowOne: false },
      { category: 'Yazılım', amount: '4250.50', percent: 2, belowOne: false },
      { category: 'Ofis', amount: '1180.00', percent: 0, belowOne: true },
    ],
  };

  it('S-9: a minus difference shows "−", the loss label and income and expense; the breakdown lists shares', async () => {
    signedIn();
    server.use(http.get('*/api/scorecard', () => HttpResponse.json(december)));
    renderApp('/');

    const region = await screen.findByRole('region', { name: 'BU AY GELİR − GİDER' });
    expect(within(region).getByText('BU AY GELİR − GİDER · ARALIK')).toBeInTheDocument();
    expect(within(region).getByText('−₺72.030,50')).toBeInTheDocument();
    expect(within(region).getByText('zarar')).toBeInTheDocument();
    expect(within(region).getByText('gelir ₺96.400 · gider ₺168.430,50')).toBeInTheDocument();
    expect(within(region).queryByText('Bu ay gider girilmemiş')).not.toBeInTheDocument();

    const breakdown = screen.getByRole('region', { name: 'Gider dağılımı' });
    expect(within(breakdown).getByText('GİDER DAĞILIMI — ARALIK')).toBeInTheDocument();
    const rows = within(breakdown)
      .getAllByRole('listitem')
      .map((li) => li.textContent);
    expect(rows).toEqual([
      'Maaş₺120.000%71',
      'Kira₺35.000%20',
      'Pazarlama₺8.000%4',
      'Yazılım₺4.250,50%2',
      'Ofis₺1.180<%1',
    ]);
    expect(within(breakdown).getByText('Toplam').parentElement).toHaveTextContent('Toplam₺168.430,50');
  });

  it.each([
    ['55150.00', '+₺55.150', '41250.00'],
    ['0.00', '₺0', '96400.00'],
  ])('S-10: a difference of %s shows %s and no label', async (value, shown, expense) => {
    signedIn();
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({
          ...emptyScorecard,
          heroCards: card({ value, count: 2, income: '96400.00', expense }),
        }),
      ),
    );
    renderApp('/');

    const region = await screen.findByRole('region', { name: 'BU AY GELİR − GİDER' });
    expect(within(region).getByText(shown)).toBeInTheDocument();
    expect(within(region).queryByText('zarar')).not.toBeInTheDocument();
  });

  it('S-11: no expense this month — expense ₺0 and "Bu ay gider girilmemiş"', async () => {
    signedIn();
    server.use(
      http.get('*/api/scorecard', () =>
        HttpResponse.json({
          ...emptyScorecard,
          heroCards: card({ value: '96400.00', count: 0, income: '96400.00', expense: '0.00' }),
        }),
      ),
    );
    renderApp('/');

    const region = await screen.findByRole('region', { name: 'BU AY GELİR − GİDER' });
    expect(within(region).getByText('+₺96.400')).toBeInTheDocument();
    expect(within(region).getByText('gelir ₺96.400 · gider ₺0')).toBeInTheDocument();
    expect(within(region).getByText('Bu ay gider girilmemiş')).toBeInTheDocument();
  });

  it('S-11, S-12: nothing at all — ₺0, "gelir ₺0 · gider ₺0", "Aralık\'ta gider yok"', async () => {
    signedIn();
    renderApp('/');

    const region = await screen.findByRole('region', { name: 'BU AY GELİR − GİDER' });
    expect(within(region).getByText('₺0')).toBeInTheDocument();
    expect(within(region).getByText('gelir ₺0 · gider ₺0')).toBeInTheDocument();
    const breakdown = screen.getByRole('region', { name: 'Gider dağılımı' });
    expect(within(breakdown).getByText("Aralık'ta gider yok")).toBeInTheDocument();
    expect(within(breakdown).queryByRole('list')).not.toBeInTheDocument();
  });

  it.each([
    [1, "Ocak'ta gider yok"],
    [4, "Nisan'da gider yok"],
    [9, "Eylül'de gider yok"],
  ])('S-12: month %i says "%s"', async (month, text) => {
    signedIn();
    server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, month })));
    renderApp('/');

    expect(await screen.findByText(text)).toBeInTheDocument();
  });

  it.each([
    ['Owner', true],
    ['Finance', true],
    ['Sales', false],
    ['Viewer', false],
  ] as const)('the breakdown\'s "Giderler →" link: %s → %s', async (role, shown) => {
    signedIn();
    server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...december, role })));
    renderApp('/');

    const breakdown = await screen.findByRole('region', { name: 'Gider dağılımı' });
    // Every role reads the card and the breakdown (Requirement 13).
    expect(within(breakdown).getByText('Maaş')).toBeInTheDocument();
    const link = within(breakdown).queryByRole('link', { name: 'Giderler →' });
    if (shown) expect(link).toHaveAttribute('href', '/giderler');
    else expect(link).not.toBeInTheDocument();
  });
});
