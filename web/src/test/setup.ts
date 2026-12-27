import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterAll, afterEach, beforeAll } from 'vitest';
import { clearSession } from '../auth/apiClient';
import { server } from './handlers';

// Spec 0006 plan A-7 (R-03): findBy/waitFor wait on state; the deadline only catches a real hang. The default 1000 ms
// was a race with the CPU load of parallel test files, not with the app. It stays under Vitest's 5000 ms test timeout.
configure({ asyncUtilTimeout: 4500 });

beforeAll(() => server.listen({ onUnhandledFrame: 'error' }));
afterEach(() => {
  cleanup();
  server.resetHandlers();
  clearSession();
});
afterAll(() => server.close());
