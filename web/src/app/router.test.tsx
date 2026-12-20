import { screen, waitFor } from '@testing-library/react';
import { renderApp } from '../test/render';

describe('router', () => {
  it('sends a visitor without a session from the scorecard to sign-in', async () => {
    const { router } = renderApp('/');

    await waitFor(() => expect(router.state.location.pathname).toBe('/giris'));
    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});
