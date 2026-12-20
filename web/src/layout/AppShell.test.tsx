import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

describe('AppShell', () => {
  beforeEach(() => server.use(http.post('*/api/auth/refresh', () => token())));

  it('shows quarter, organization, user name and role; the menu has only "Karne"', async () => {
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
    ).toEqual(['Karne']);
  });

  it.each([
    ['Sales', 'Satış'],
    ['Finance', 'Finans'],
    ['Viewer', 'Görüntüleyici'],
  ] as const)('shows the %s role in Turkish', async (role, label) => {
    server.use(http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })));
    renderApp('/');
    expect(await screen.findByText(label)).toBeInTheDocument();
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
