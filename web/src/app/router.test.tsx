import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

describe('router', () => {
  it('sends a visitor without a session from the scorecard to sign-in', async () => {
    const { router } = renderApp('/');

    await waitFor(() => expect(router.state.location.pathname).toBe('/giris'));
    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('S-11: a Viewer opening /teklifler by address sees "no access" and gets back to the scorecard', async () => {
    let pipelineAsked = false;
    server.use(
      http.post('*/api/auth/refresh', () => token()),
      http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role: 'Viewer' })),
      http.get('*/api/quotes', () => {
        pipelineAsked = true;
        return HttpResponse.json({});
      }),
    );
    const { router } = renderApp('/teklifler');

    expect(
      await screen.findByRole('heading', { name: 'Bu sayfayı görüntüleme yetkiniz yok' }),
    ).toBeInTheDocument();
    expect(screen.getByText(/Rolünüz: Görüntüleyici/)).toBeInTheDocument();
    expect(pipelineAsked).toBe(false);
    await userEvent.setup().click(screen.getByRole('link', { name: 'Karneye dön' }));
    await waitFor(() => expect(router.state.location.pathname).toBe('/'));
  });
});
