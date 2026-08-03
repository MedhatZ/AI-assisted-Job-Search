import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api';
import type { ApplicationItem } from '../types';

export function ApplicationsPage() {
  const [items, setItems] = useState<ApplicationItem[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.getApplications()
      .then(setItems)
      .catch((e) => setError(e instanceof Error ? e.message : 'Failed to load'));
  }, []);

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Applications</h1>
          <p>Dry-run results and prepared applications from your daily workflow.</p>
        </div>
      </header>

      {error && <div className="alert error">{error}</div>}

      <section className="panel">
        {items.length === 0 ? (
          <p>No applications yet. Run the daily workflow on Home or prepare from a job.</p>
        ) : (
          items.map((item) => (
            <div className="list-row" key={item.id}>
              <div>
                <strong>{item.status}</strong>
                <p>Updated {new Date(item.updatedAt).toLocaleString()}</p>
              </div>
              <div className="actions">
                <Link className="btn" to={`/jobs/${item.jobId}`}>Job</Link>
                <Link className="btn primary" to={`/applications/${item.id}`}>Open</Link>
              </div>
            </div>
          ))
        )}
      </section>
    </div>
  );
}
