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

  it.each(['Sales', 'Finance', 'Viewer'])(
    'spec 0006, S-6: %s opening /hedefler by address sees "Bu sayfaya erişiminiz yok" and gets back to the scorecard',
    async (role) => {
      let targetsAsked = false;
      server.use(
        http.post('*/api/auth/refresh', () => token()),
        http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
        http.get('*/api/targets', () => {
          targetsAsked = true;
          return HttpResponse.json({});
        }),
      );
      const { router } = renderApp('/hedefler');

      expect(await screen.findByRole('heading', { name: 'Bu sayfaya erişiminiz yok' })).toBeInTheDocument();
      expect(screen.getByText(/Hedefler'i yalnız Sahip görür\./)).toBeInTheDocument();
      expect(targetsAsked).toBe(false);
      await userEvent.setup().click(screen.getByRole('link', { name: 'Karneye dön' }));
      await waitFor(() => expect(router.state.location.pathname).toBe('/'));
    },
  );

  it.each(['Sales', 'Viewer'])(
    'spec 0007, S-8: %s opening /giderler by address sees "Bu sayfaya erişiminiz yok" and gets back to the scorecard',
    async (role) => {
      let expensesAsked = false;
      server.use(
        http.post('*/api/auth/refresh', () => token()),
        http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
        http.get('*/api/expenses', () => {
          expensesAsked = true;
          return HttpResponse.json({});
        }),
      );
      const { router } = renderApp('/giderler');

      expect(await screen.findByRole('heading', { name: 'Bu sayfaya erişiminiz yok' })).toBeInTheDocument();
      expect(screen.getByText(/Giderler'i Sahip ve Finans görür\./)).toBeInTheDocument();
      expect(expensesAsked).toBe(false);
      await userEvent.setup().click(screen.getByRole('link', { name: 'Karneye dön' }));
      await waitFor(() => expect(router.state.location.pathname).toBe('/'));
    },
  );

  it.each(['Owner', 'Finance'])('spec 0007: %s opens /giderler', async (role) => {
    server.use(
      http.post('*/api/auth/refresh', () => token()),
      http.get('*/api/scorecard', () => HttpResponse.json({ ...emptyScorecard, role })),
    );
    renderApp('/giderler');

    expect(await screen.findByRole('heading', { name: 'Giderler', level: 1 })).toBeInTheDocument();
    expect(screen.getByText('Aralık 2026 toplamı')).toBeInTheDocument();
  });

  it('spec 0006: the Owner opens /hedefler', async () => {
    server.use(http.post('*/api/auth/refresh', () => token()));
    renderApp('/hedefler');

    expect(await screen.findByRole('heading', { name: 'Hedefler' })).toBeInTheDocument();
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
