import { http, HttpResponse } from 'msw';
import { server, token } from '../test/handlers';
import { apiFetch, login, setSessionExpiredHandler } from './apiClient';

describe('apiClient', () => {
  it('renews an expired access token silently and retries once', async () => {
    await login('sahip@boreas.example', 'x');
    server.use(
      http.post('*/api/auth/refresh', () => token('access-2')),
      http.get('*/api/scorecard', ({ request }) =>
        request.headers.get('Authorization') === 'Bearer access-2'
          ? HttpResponse.json({ ok: true })
          : new HttpResponse(null, { status: 401 }),
      ),
    );

    const response = await apiFetch('/api/scorecard');

    expect(response.status).toBe(200);
  });

  it('shares one refresh between concurrent requests (a rotated token is never replayed)', async () => {
    await login('sahip@boreas.example', 'x');
    let refreshes = 0;
    server.use(
      http.post('*/api/auth/refresh', async () => {
        refreshes += 1;
        await new Promise((r) => setTimeout(r, 10));
        return token('access-2');
      }),
      http.get('*/api/scorecard', ({ request }) =>
        request.headers.get('Authorization') === 'Bearer access-2'
          ? HttpResponse.json({ ok: true })
          : new HttpResponse(null, { status: 401 }),
      ),
    );

    await Promise.all([apiFetch('/api/scorecard'), apiFetch('/api/scorecard'), apiFetch('/api/scorecard')]);

    expect(refreshes).toBe(1);
  });

  it('reports an expired session when renewal fails', async () => {
    const expired = vi.fn();
    setSessionExpiredHandler(expired);
    server.use(http.get('*/api/scorecard', () => new HttpResponse(null, { status: 401 })));

    await expect(apiFetch('/api/scorecard')).rejects.toMatchObject({ status: 401 });
    expect(expired).toHaveBeenCalledOnce();
  });
});
