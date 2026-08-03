import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api } from '../api';
import type { ApplicationDetail, ApplicationAutomationResult } from '../types';

export function ApplicationDetailPage() {
  const { id } = useParams();
  const [app, setApp] = useState<ApplicationDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [lastResult, setLastResult] = useState<ApplicationAutomationResult | null>(null);
  const [screenshotSrc, setScreenshotSrc] = useState<string | null>(null);
  const [screenshotError, setScreenshotError] = useState<string | null>(null);

  const load = async () => {
    if (!id) return;
    setApp(await api.getApplication(id));
  };

  useEffect(() => {
    load().catch((err) => setError(err instanceof Error ? err.message : 'Failed to load'));
  }, [id]);

  useEffect(() => {
    let objectUrl: string | null = null;
    setScreenshotSrc(null);
    setScreenshotError(null);
    if (!app?.lastScreenshotUrl) {
      return undefined;
    }

    void api.fetchArtifactObjectUrl(app.lastScreenshotUrl)
      .then((url) => {
        objectUrl = url;
        setScreenshotSrc(url);
      })
      .catch((err) => setScreenshotError(err instanceof Error ? err.message : 'Screenshot failed'));

    return () => {
      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [app?.lastScreenshotUrl]);

  const run = async (fn: () => Promise<ApplicationAutomationResult>) => {
    setBusy(true);
    setError(null);
    try {
      const result = await fn();
      setLastResult(result);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Action failed');
    } finally {
      setBusy(false);
    }
  };

  if (!app) {
    return <div className="page"><p>{error ?? 'Loading…'}</p></div>;
  }

  const isGenericProvider = app.provider?.toLowerCase() === 'generic';
  const isDryRunNote = app.status === 'ReadyForSubmit' && !app.appliedAt;

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <p><Link to={`/jobs/${app.jobId}`}>← Job</Link> · <Link to="/review">Review Queue</Link></p>
          <h1>{app.jobTitle}</h1>
          <p>{app.company} · {app.source} · Provider: {app.provider ?? '—'}</p>
        </div>
        <div className="actions">
          <button className="btn" disabled={busy} onClick={() => void run(() => api.runApplication(app.id, true))}>
            Run Dry Test
          </button>
          <button className="btn" disabled={busy} onClick={() => void run(() => api.resumeApplication(app.id))}>
            Resume
          </button>
          <button
            className="btn"
            disabled={busy}
            onClick={() => void api.enqueueApplication(app.id).then(load).catch((e) => setError(e.message))}
          >
            Queue
          </button>
          <button
            className="btn success"
            disabled={busy || !app.canSubmit}
            title={app.validationErrors.join('; ') || undefined}
            onClick={() => void run(() => api.submitApplication(app.id))}
          >
            Submit Application
          </button>
          <button className="btn danger" disabled={busy} onClick={() => void api.skipApplication(app.id).then(load)}>
            Skip
          </button>
        </div>
      </header>

      {error && <div className="alert error">{error}</div>}

      <section className="panel">
        <h2>Outcome</h2>
        <div className="actions" style={{ flexWrap: 'wrap', gap: 8 }}>
          {['Rejected', 'InterviewInvited', 'TechnicalInterview', 'FinalInterview', 'OfferReceived', 'OfferAccepted', 'OfferDeclined', 'Withdrawn'].map((eventType) => (
            <button
              key={eventType}
              className="btn"
              disabled={busy}
              onClick={() => void api.addApplicationEvent(app.id, { eventType, notes: eventType }).then(load)}
            >
              {eventType}
            </button>
          ))}
        </div>
      </section>
      <section className="score-strip">
        <div><span>Status</span><strong>{app.status}</strong></div>
        <div><span>Match</span><strong>{app.matchScore ?? '—'}</strong></div>
        <div><span>Decision</span><strong>{app.decision ?? '—'}</strong></div>
        <div><span>CV</span><strong>{app.selectedCvFileName ?? '—'}</strong></div>
      </section>

      {!app.canSubmit && app.validationErrors.length > 0 && (
        <div className="alert warning">
          Submit blocked: {app.validationErrors.join('; ')}
        </div>
      )}

      {isGenericProvider && (
        <div className="alert warning">
          Generic provider (typical for Arbeitsagentur links): automation may only fill part of the form.
          Review the screenshot, then submit manually on the company site if needed.
        </div>
      )}

      {isDryRunNote && (
        <div className="alert success">
          Dry-run finished. Review the screenshot, then click Submit Application when ready.
        </div>
      )}

      <section className="detail-grid">
        <article className="panel">
          <h2>Application</h2>
          <p>URL: {app.applicationUrl ? <a href={app.applicationUrl} target="_blank" rel="noreferrer">{app.applicationUrl}</a> : '—'}</p>
          <p>Ready for submit: {app.readyForSubmitAt ? new Date(app.readyForSubmitAt).toLocaleString() : '—'}</p>
          <p>Applied at: {app.appliedAt ? new Date(app.appliedAt).toLocaleString() : '—'}</p>
          {app.failureMessage && (
            <p className={isDryRunNote ? 'alert success' : 'alert error'}>
              {app.failureCode ? `${app.failureCode}: ` : ''}{app.failureMessage}
            </p>
          )}
          <h3>Filled fields</h3>
          <ul>
            {Object.entries(app.filledFields ?? {}).map(([k, v]) => (
              <li key={k}><code>{k}</code>: {v}</li>
            ))}
            {Object.keys(app.filledFields ?? {}).length === 0 && <li>None yet</li>}
          </ul>
        </article>

        <article className="panel">
          <h2>Screenshot</h2>
          {screenshotError && <p className="alert error">{screenshotError}</p>}
          {screenshotSrc ? (
            <img src={screenshotSrc} alt="Application screenshot" style={{ maxWidth: '100%', borderRadius: 8 }} />
          ) : (
            <p>{app.lastScreenshotUrl ? 'Loading screenshot…' : 'No screenshot'}</p>
          )}
        </article>
      </section>

      <section className="panel">
        <h2>Review items</h2>
        {app.reviewItems.length === 0 ? <p>None</p> : (
          <ul>
            {app.reviewItems.map((item) => (
              <li key={item.id}>
                <strong>{item.reason}</strong> — {item.questionText} [{item.status}]
                {' '}<Link to="/review">Open queue</Link>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="panel">
        <h2>Automation runs</h2>
        <table className="data-table">
          <thead>
            <tr>
              <th>Started</th>
              <th>Provider</th>
              <th>Status</th>
              <th>Dry run</th>
              <th>Steps</th>
            </tr>
          </thead>
          <tbody>
            {app.runs.map((run) => (
              <tr key={run.id}>
                <td>{new Date(run.startedAt).toLocaleString()}</td>
                <td>{run.provider}</td>
                <td>{run.status}</td>
                <td>{run.dryRun ? 'Yes' : 'No'}</td>
                <td>{run.stepsCompleted}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>

      {lastResult && (
        <section className="panel">
          <h2>Last result</h2>
          <p>Outcome: <strong>{lastResult.outcome}</strong> via {lastResult.provider}</p>
          {lastResult.failureMessage && <p>{lastResult.failureMessage}</p>}
        </section>
      )}
    </div>
  );
}
