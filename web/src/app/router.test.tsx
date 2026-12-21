import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http, HttpResponse } from 'msw';
import { emptyScorecard, pipeline, server, token } from '../test/handlers';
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

  it('S-5 at the role gate: a failed scorecard request offers "Tekrar dene" instead of a blank page', async () => {
    let fail = true;
    server.use(
      http.post('*/api/auth/refresh', () => token()),
      http.get('*/api/scorecard', () =>
        fail ? new HttpResponse(null, { status: 503 }) : HttpResponse.json(emptyScorecard),
      ),
      http.get('*/api/quotes', () => HttpResponse.json(pipeline)),
    );
    renderApp('/teklifler');

    expect(await screen.findByRole('heading', { name: 'Teklif hattı yüklenemedi' })).toBeInTheDocument();
    fail = false;
    await userEvent.setup().click(screen.getByRole('button', { name: 'Tekrar dene' }));
    expect(await screen.findByText(/açık ·/)).toBeInTheDocument();
  });
});
