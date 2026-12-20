import { http, HttpResponse } from 'msw';
import { setupServer } from 'msw/node';
import type { Scorecard } from '../scorecard/useScorecard';

export const emptyScorecard: Scorecard = {
  organizationName: 'Boreas Mühendislik A.Ş.',
  userDisplayName: 'Selim Boreas',
  role: 'Owner',
  quarter: '2026 Q4',
  month: 12,
  heroCards: [
    { key: 'target-vs-actual', value: null },
    { key: 'open-pipeline', value: null },
    { key: 'month-income-minus-expense', value: null },
    { key: 'overdue-collections', value: null },
  ],
};

export const problem = (status: number, code: string, title: string) =>
  HttpResponse.json(
    { status, code, title },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  );

export const token = (accessToken = 'access-1') =>
  HttpResponse.json({ accessToken, expiresAt: '2026-12-20T09:15:00Z' });

/** Default world: no session cookie; a valid sign-in works; the scorecard is empty. */
export const handlers = [
  http.post('*/api/auth/refresh', () => problem(401, 'auth/session-expired', 'Oturumunuzun süresi doldu.')),
  http.post('*/api/auth/login', () => token()),
  http.post('*/api/auth/logout', () => new HttpResponse(null, { status: 204 })),
  http.get('*/api/scorecard', ({ request }) =>
    request.headers.get('Authorization')
      ? HttpResponse.json(emptyScorecard)
      : problem(401, 'unauthorized', 'Giriş gerekli.'),
  ),
];

export const server = setupServer(...handlers);
