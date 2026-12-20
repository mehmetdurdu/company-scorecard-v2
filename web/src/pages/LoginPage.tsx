import { useState, type FormEvent } from 'react';
import { Navigate } from 'react-router';
import { ApiError } from '../auth/apiClient';
import { useAuth } from '../auth/AuthProvider';

const SESSION_EXPIRED = 'Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.';
const GENERIC = 'Giriş şu anda yapılamıyor. Biraz sonra tekrar deneyin.';

export function LoginPage() {
  const { status, sessionExpired, signIn } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  if (status === 'authenticated') return <Navigate to="/" replace />;

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setSubmitting(true);
    setError(null);
    try {
      await signIn(email, password);
    } catch (e) {
      // S-6 / S-7: the server's message is shown as-is; it never says which field was wrong.
      setError(e instanceof ApiError && e.status === 401 ? e.message : GENERIC);
      setSubmitting(false);
    }
  }

  const message = error ?? (sessionExpired ? SESSION_EXPIRED : null);

  return (
    <div className="login">
      <div className="login-hero">
        <div className="brand">
          ŞİRKET <span>KARNESİ</span>
        </div>
        <div className="login-pitch">
          <h1>Hedefin neresindesiniz?</h1>
          <p>
            Teklif, iş, gelir planı ve tahsilat tek zincirde. Hedef gerçekleşmesi elle girilmez, zincirden
            akar.
          </p>
        </div>
        <div className="login-note">Tüm tutarlar KDV hariç yönetim rakamlarıdır.</div>
      </div>
      <div className="login-panel">
        <form className="login-form" onSubmit={onSubmit} noValidate>
          <div className="stack-6">
            <h2>Giriş yap</h2>
            <p className="muted">Kurumunuzun hesabıyla devam edin.</p>
          </div>
          {message && (
            <div className="alert" role="alert">
              {message}
            </div>
          )}
          <div className="field">
            <label htmlFor="email">E-posta</label>
            <input
              id="email"
              type="email"
              autoComplete="username"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
            />
          </div>
          <div className="field">
            <label htmlFor="password">Parola</label>
            <input
              id="password"
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </div>
          <button type="submit" className="btn-primary" disabled={submitting}>
            {submitting ? 'Giriş yapılıyor…' : 'Giriş yap'}
          </button>
          <p className="muted small">Hesabınız yok mu? Kurum yöneticinizden davet isteyin.</p>
        </form>
      </div>
    </div>
  );
}
