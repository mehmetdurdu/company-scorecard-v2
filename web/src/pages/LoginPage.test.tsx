import { screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { http } from 'msw';
import { problem, server, token } from '../test/handlers';
import { renderApp } from '../test/render';

async function fillAndSubmit(email = 'sahip@boreas.example', password = 'dogru-parola-1') {
  const user = userEvent.setup();
  await user.type(await screen.findByLabelText('E-posta'), email);
  await user.type(screen.getByLabelText('Parola'), password);
  await user.click(screen.getByRole('button', { name: 'Giriş yap' }));
}

describe('LoginPage', () => {
  it('S-1: shows the empty sign-in form', async () => {
    renderApp('/giris');
    expect(await screen.findByRole('heading', { name: 'Giriş yap' })).toBeInTheDocument();
    expect(screen.getByLabelText('E-posta')).toHaveValue('');
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('S-5: disables the button while signing in', async () => {
    let release!: () => void;
    server.use(
      http.post('*/api/auth/login', async () => {
        await new Promise<void>((resolve) => (release = resolve));
        return token();
      }),
    );
    renderApp('/giris');
    await fillAndSubmit();

    const button = await screen.findByRole('button', { name: 'Giriş yapılıyor…' });
    expect(button).toBeDisabled();
    release();
  });

  it('S-1 → S-2: a valid sign-in opens the scorecard', async () => {
    const { router } = renderApp('/giris');
    await fillAndSubmit();

    expect(await screen.findByRole('heading', { name: 'Çeyreğin durumu' })).toBeInTheDocument();
    expect(router.state.location.pathname).toBe('/');
  });

  it('S-6: wrong credentials show the server message without naming a field', async () => {
    server.use(
      http.post('*/api/auth/login', () =>
        problem(401, 'auth/invalid-credentials', 'E-posta veya parola hatalı.'),
      ),
    );
    renderApp('/giris');
    await fillAndSubmit();

    expect(await screen.findByRole('alert')).toHaveTextContent('E-posta veya parola hatalı.');
    expect(screen.getByRole('button', { name: 'Giriş yap' })).toBeEnabled();
  });

  it('S-7: a locked account shows the lockout message', async () => {
    server.use(
      http.post('*/api/auth/login', () =>
        problem(
          401,
          'auth/locked-out',
          'Çok fazla başarısız deneme yapıldı. 15 dakika sonra tekrar deneyin.',
        ),
      ),
    );
    renderApp('/giris');
    await fillAndSubmit();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Çok fazla başarısız deneme yapıldı. 15 dakika sonra tekrar deneyin.',
    );
  });

  it('S-8: a session that cannot be renewed returns to sign-in with the expiry message', async () => {
    server.use(http.get('*/api/scorecard', () => problem(401, 'unauthorized', 'Giriş gerekli.')));
    const { router } = renderApp('/giris');
    await fillAndSubmit();

    expect(await screen.findByRole('alert')).toHaveTextContent(
      'Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.',
    );
    await waitFor(() => expect(router.state.location.pathname).toBe('/giris'));
  });
});
