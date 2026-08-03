import { useState } from 'react';
import type { FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api } from '../api';
import { useAuth } from '../AuthContext';

export function LoginPage() {
  const [email, setEmail] = useState(''); const [password, setPassword] = useState(''); const [error, setError] = useState('');
  const { setAuth } = useAuth(); const navigate = useNavigate();
  async function submit(event: FormEvent) {
    event.preventDefault(); setError('');
    try { const result = await api.login(email, password); if (!result.token || !result.user) throw new Error('Login failed.'); setAuth({ token: result.token, email: result.user.email, roles: result.user.roles }); navigate('/'); }
    catch (e) { setError(e instanceof Error ? e.message : 'Login failed.'); }
  }
  return <main className="content"><h1>JobAgent sign in</h1><form onSubmit={submit}><label>Email<input type="email" value={email} onChange={e => setEmail(e.target.value)} required /></label><label>Password<input type="password" value={password} onChange={e => setPassword(e.target.value)} required /></label>{error && <p role="alert">{error}</p>}<button>Sign in</button></form></main>;
}
