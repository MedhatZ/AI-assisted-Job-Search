import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api';

export function ApplicationQueuePage() {
  const [items, setItems] = useState<any[]>([]);
  const [error, setError] = useState<string | null>(null);

  const load = () => api.getApplicationQueue().then(setItems).catch((e) => setError(e.message));
  useEffect(() => { void load(); }, []);

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Application Queue</h1>
          <p>Sequential dry-run processing. Manual submit still required.</p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}
      <section className="panel">
        <table className="data-table">
          <thead>
            <tr>
              <th>Priority</th>
              <th>Job</th>
              <th>Company</th>
              <th>Match</th>
              <th>Provider</th>
              <th>CV</th>
              <th>Status</th>
              <th>Attempts</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {items.map((item) => (
              <tr key={item.id}>
                <td>{item.priority}</td>
                <td>{item.jobTitle}</td>
                <td>{item.company}</td>
                <td>{item.matchScore ?? '—'}</td>
                <td>{item.provider ?? '—'}</td>
                <td>{item.cvFileName ?? '—'}</td>
                <td>{item.status}</td>
                <td>{item.attemptCount}</td>
                <td className="actions">
                  <Link className="btn" to={`/applications/${item.applicationId}`}>Open</Link>
                  <button className="btn" onClick={() => void api.retryQueueItem(item.id).then(load)}>Retry</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  );
}
