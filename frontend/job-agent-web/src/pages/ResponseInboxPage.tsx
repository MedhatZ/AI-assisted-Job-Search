import { useEffect, useState } from 'react';
import { api } from '../api';

export function ResponseInboxPage() {
  const [responses, setResponses] = useState<any[]>([]);
  const [subject, setSubject] = useState('');
  const [snippet, setSnippet] = useState('');
  const [error, setError] = useState<string | null>(null);
  const load = () => api.getResponses().then(setResponses).catch(e => setError(e.message));
  useEffect(() => { void load(); }, []);
  const importResponse = async (e: React.FormEvent) => { e.preventDefault(); await api.importResponse({ source: 'ManualImport', externalReference: null, sender: null, subject, snippet, receivedAt: new Date().toISOString() }); setSubject(''); setSnippet(''); await load(); };
  return <div className="page"><header className="page-header"><div><h1>Response Inbox</h1><p>Import and confirm recruiter responses. Nothing is changed until confirmed.</p></div></header>{error && <div className="alert error">{error}</div>}
    <section className="panel"><form className="filters" onSubmit={(e) => void importResponse(e)}><input required placeholder="Subject" value={subject} onChange={e => setSubject(e.target.value)} /><input placeholder="Message snippet" value={snippet} onChange={e => setSnippet(e.target.value)} /><button className="btn primary">Import</button></form></section>
    <section className="panel"><table><thead><tr><th>Received</th><th>Subject</th><th>Classification</th><th>Confidence</th><th>Status</th><th></th></tr></thead><tbody>{responses.map(r => <tr key={r.id}><td>{new Date(r.receivedAt).toLocaleString()}</td><td>{r.subject ?? r.snippet}</td><td>{r.classification}</td><td>{Math.round(r.confidence * 100)}%</td><td>{r.status}</td><td className="actions"><button className="btn" disabled={!r.applicationId || !r.proposedOutcome} onClick={() => void api.confirmResponse(r.id).then(load)}>Confirm</button><button className="btn" onClick={() => void api.ignoreResponse(r.id).then(load)}>Ignore</button></td></tr>)}</tbody></table></section>
  </div>;
}
