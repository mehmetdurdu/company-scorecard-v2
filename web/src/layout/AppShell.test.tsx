import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

describe('AppShell', () => {
  beforeEach(() => server.use(http.post('*/api/auth/refresh', () => token())));

  it('shows quarter, organization, user name and role; the menu has "Karne", "Teklif Hattı", "İş ve Gelir Planı" and "Hedefler"', async () => {
    renderApp('/');

    expect(await screen.findByText('Selim Boreas')).toBeInTheDocument();
    expect(screen.getByText('Sahip')).toBeInTheDocument();
    expect(screen.getByText(/Karne — 2026 Q4/)).toBeInTheDocument();
    expect(screen.getByText(/Boreas Mühendislik A\.Ş\./)).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Ana menü' });
    expect(
      within(nav)
        .getAllByRole('link')
        .map((l) => l.textContent?.trim()),
    ).toEqual(['Karne', 'Teklif Hattı', 'İş ve Gelir Planı', 'Hedefler']);
  });

  it.each(['Sales', 'Finance', 'Viewer'] as const)(
    'spec 0006: %s has no "Hedefler" in the menu',
    async (role) => {
      server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })));
      renderApp('/');

      expect(await screen.findByText(/Karne — 2026 Q4/)).toBeInTheDocument();
      const nav = screen.getByRole('navigation', { name: 'Ana menü' });
      expect(within(nav).getByRole('link', { name: 'Karne' })).toBeInTheDocument();
      expect(within(nav).queryByRole('link', { name: 'Hedefler' })).not.toBeInTheDocument();
    },
  );

  it.each(['Sales', 'Finance'] as const)(
    'spec 0003: %s sees "İş ve Gelir Planı" in the menu',
    async (role) => {
      server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })));
      renderApp('/');

      const nav = await screen.findByRole('navigation', { name: 'Ana menü' });
      expect(await within(nav).findByRole('link', { name: 'İş ve Gelir Planı' })).toHaveAttribute(
        'href',
        '/isler',
      );
    },
  );

  it('S-11: a Viewer\'s menu has no "Teklif Hattı"', async () => {
    server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role: 'Viewer' })));
    renderApp('/');

    expect(await screen.findByText('Görüntüleyici')).toBeInTheDocument();
    const nav = screen.getByRole('navigation', { name: 'Ana menü' });
    expect(within(nav).queryByRole('link', { name: 'Teklif Hattı' })).not.toBeInTheDocument();
    expect(within(nav).queryByRole('link', { name: 'İş ve Gelir Planı' })).not.toBeInTheDocument();
  });

  it('"Çıkış" ends the session and returns to sign-in', async () => {
    let loggedOut = false;
    server.use(
      http.post('*/api/auth/logout', () => {
        loggedOut = true;
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { router } = renderApp('/');

    await userEvent.setup().click(await screen.findByRole('button', { name: 'Çıkış' }));

    await waitFor(() => expect(router.state.location.pathname).toBe('/giris'));
    expect(loggedOut).toBe(true);
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
