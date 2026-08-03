import { useEffect, useState } from 'react';
import { api } from '../api';

export function MailboxPage() {
  const [connections, setConnections] = useState<any[]>([]);
  const [providers, setProviders] = useState<any[]>([]);
  const [error, setError] = useState('');
  const load = () => Promise.all([api.getMailbox(), api.getMailboxProviders()]).then(([items, available]) => { setConnections(items); setProviders(available); }).catch((e: Error) => setError(e.message));
  useEffect(() => { void load(); }, []);
  return <section><h1>Mailbox</h1><p>Connect a mailbox to import application responses. OAuth providers are only enabled when their credentials are configured.</p>
    {error && <p className="error">{error}</p>}
    <button onClick={() => api.connectMockMailbox().then(load).catch((e: Error) => setError(e.message))}>Connect mock mailbox</button>
    <button onClick={() => api.syncMailbox().then(load).catch((e: Error) => setError(e.message))}>Sync now</button>
    {providers.filter(x => x.provider !== 'Mock' && x.available).map(x => <button key={x.provider} onClick={() => { window.location.assign(`${apiBase()}${x.connectUrl}`); }}>Connect {x.provider}</button>)}
    <ul>{connections.map(x => <li key={x.id}>{x.provider}: {x.emailAddress} — {x.status} · last sync: {x.lastSuccessfulSyncAt ?? 'never'} <button onClick={() => api.syncMailbox(x.id).then(load).catch((e: Error) => setError(e.message))}>Sync now</button> <button onClick={() => api.disconnectMailbox(x.id).then(load).catch((e: Error) => setError(e.message))}>Disconnect</button></li>)}</ul>
  </section>;
}

function apiBase() {
  return import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5186';
}
