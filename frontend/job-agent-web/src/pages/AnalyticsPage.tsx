import { useEffect, useState } from 'react';
import { api } from '../api';

export function AnalyticsPage() {
  const [funnel, setFunnel] = useState<any>(null);
  const [roles, setRoles] = useState<any[]>([]);
  const [sources, setSources] = useState<any[]>([]);
  const [scores, setScores] = useState<any[]>([]);
  const [strategy, setStrategy] = useState<any[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([
      api.getAnalyticsFunnel(),
      api.getAnalyticsRoles(),
      api.getAnalyticsSources(),
      api.getAnalyticsScores(),
      api.getAnalyticsStrategy(),
    ])
      .then(([f, r, s, sc, st]) => {
        setFunnel(f);
        setRoles(r);
        setSources(s);
        setScores(sc);
        setStrategy(st);
      })
      .catch((e) => setError(e instanceof Error ? e.message : 'Failed'));
  }, []);

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Outcome Analytics</h1>
          <p>Observed associations with sample sizes. Not causal claims.</p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}

      {funnel && (
        <section className="score-strip">
          <div><span>Discovered</span><strong>{funnel.discovered}</strong></div>
          <div><span>Qualified</span><strong>{funnel.qualified}</strong></div>
          <div><span>Applied</span><strong>{funnel.applied}</strong></div>
          <div><span>Interview</span><strong>{funnel.interview}</strong></div>
          <div><span>Offer</span><strong>{funnel.offer}</strong></div>
          <div><span>Accepted</span><strong>{funnel.accepted}</strong></div>
        </section>
      )}

      <section className="detail-grid">
        <article className="panel">
          <h2>Conversion</h2>
          {funnel && (
            <ul>
              <li>Qualified → Applied: {funnel.qualifiedToApplied ?? '—'}%</li>
              <li>Applied → Interview: {funnel.appliedToInterview ?? '—'}%</li>
              <li>Interview → Offer: {funnel.interviewToOffer ?? '—'}%</li>
              <li>Applied → Offer: {funnel.appliedToOffer ?? '—'}%</li>
            </ul>
          )}
        </article>
        <article className="panel">
          <h2>Strategy recommendations</h2>
          <ul>
            {strategy.map((s, i) => (
              <li key={i}>
                {s.message} <em>(n={s.sampleSize}; {s.caution})</em>
              </li>
            ))}
          </ul>
        </article>
      </section>

      <section className="detail-grid">
        <BucketPanel title="Roles" rows={roles} />
        <BucketPanel title="Sources" rows={sources} />
        <BucketPanel title="Score calibration" rows={scores} />
      </section>
    </div>
  );
}

function BucketPanel({ title, rows }: { title: string; rows: any[] }) {
  return (
    <article className="panel">
      <h2>{title}</h2>
      <table className="data-table">
        <thead>
          <tr>
            <th>Key</th>
            <th>Apps</th>
            <th>Interviews</th>
            <th>Rate</th>
          </tr>
        </thead>
        <tbody>
          {rows.map((r) => (
            <tr key={r.key}>
              <td>{r.key}</td>
              <td>{r.applications}</td>
              <td>{r.interviews}</td>
              <td>{r.interviewRate ?? '—'}%{!r.sampleMeaningful ? ' *' : ''}</td>
            </tr>
          ))}
        </tbody>
      </table>
      <p>* small sample</p>
    </article>
  );
}
