import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api';
import type { DashboardMetrics, DiscoverSummary, PersonalTodayDashboard } from '../types';
import { personalMode } from '../personalMode';

function dryRunLabel(status: string): string {
  switch (status) {
    case 'ReadyForSubmit':
      return 'Ready for submit';
    case 'NeedsReview':
      return 'Needs review';
    case 'Failed':
      return 'Failed';
    case 'NotAutomatable':
      return 'Not automatable';
    case 'NotStarted':
      return 'Not started';
    default:
      return status;
  }
}

export function TodayPage() {
  const [metrics, setMetrics] = useState<DashboardMetrics | null>(null);
  const [personal, setPersonal] = useState<PersonalTodayDashboard | null>(null);
  const [summary, setSummary] = useState<DiscoverSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [discovering, setDiscovering] = useState(false);
  const [runningDaily, setRunningDaily] = useState(false);

  const load = async () => {
    try {
      setError(null);
      const [dashboard, today] = await Promise.all([
        api.getDashboard(),
        api.getPersonalToday(),
      ]);
      setMetrics(dashboard);
      setPersonal(today);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Failed to load');
    }
  };

  useEffect(() => {
    void load();
  }, []);

  const findJobs = async () => {
    setDiscovering(true);
    setError(null);
    try {
      setSummary(await api.discoverJobs());
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Discovery failed');
    } finally {
      setDiscovering(false);
    }
  };

  const runDaily = async () => {
    setRunningDaily(true);
    setError(null);
    try {
      await api.runPersonalDaily();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Daily run failed');
    } finally {
      setRunningDaily(false);
    }
  };

  if (!personalMode) {
    return <LegacyTodayPage />;
  }

  return (
    <div className="page home-page">
      <header className="page-header">
        <div>
          <h1>Job Search</h1>
          <p>{personal?.summary ?? 'Your personal .NET job finder with daily discovery and dry-run applications.'}</p>
        </div>
        <div className="actions">
          <button className="btn" disabled={discovering || runningDaily} onClick={() => void findJobs()}>
            {discovering ? 'Finding jobs…' : 'Find Jobs'}
          </button>
          <button className="btn primary" disabled={discovering || runningDaily} onClick={() => void runDaily()}>
            {runningDaily ? 'Running daily…' : 'Run daily'}
          </button>
        </div>
      </header>

      {error && <div className="alert error">{error}</div>}
      {summary && (
        <div className="alert success">
          Found {summary.found} — {summary.newJobs} new, {summary.relevant} relevant, AI {summary.aiAnalyzed} —
          Apply {summary.apply}, Review {summary.review}, Skip {summary.skip}
        </div>
      )}

      <section className="cards home-cards">
        <article>
          <span>Jobs found</span>
          <strong>{metrics?.totalDiscovered ?? metrics?.jobsFound ?? '—'}</strong>
        </article>
        <article>
          <span>Relevant</span>
          <strong>{metrics?.relevantJobs ?? personal?.catalog?.relevant ?? '—'}</strong>
        </article>
        <article>
          <span>Apply</span>
          <strong>{metrics?.apply ?? personal?.catalog?.apply ?? '—'}</strong>
        </article>
        <article>
          <span>Review</span>
          <strong>{metrics?.needReview ?? personal?.catalog?.review ?? '—'}</strong>
        </article>
        <article>
          <span>Dry runs ready</span>
          <strong>{personal?.latestRun?.dryRunsReady ?? '—'}</strong>
        </article>
      </section>

      <section className="panel">
        <h2>Readiness</h2>
        <ul className="workflow-steps">
          {personal?.readiness.map((item) => (
            <li key={item.key} className={item.ready ? 'ready' : 'pending'}>
              {item.ready ? '✓' : '○'} {item.label}
              {item.detail && <span className="muted"> — {item.detail}</span>}
            </li>
          )) ?? <li>Loading…</li>}
        </ul>
      </section>

      <section className="panel">
        <h2>Top jobs today</h2>
        {personal?.topJobs.length ? (
          personal.topJobs.map((job) => (
            <div className="list-row" key={job.jobId}>
              <div>
                <strong>
                  <Link to={`/jobs/${job.jobId}`}>{job.title}</Link> @ {job.company}
                </strong>
                <p>
                  {job.source} · Score {job.score} · {job.decision} · {dryRunLabel(job.dryRunStatus)}
                </p>
              </div>
              <div className="actions">
                {job.applicationUrl && (
                  <a className="btn" href={job.applicationUrl} target="_blank" rel="noreferrer">
                    Open job
                  </a>
                )}
                {job.applicationId ? (
                  <Link className="btn" to={`/applications/${job.applicationId}`}>Open application</Link>
                ) : (
                  <Link className="btn" to={`/jobs/${job.jobId}`}>Review</Link>
                )}
                {job.canSubmit && job.applicationId && (
                  <Link className="btn success" to={`/applications/${job.applicationId}`}>Submit manually</Link>
                )}
              </div>
            </div>
          ))
        ) : (
          <p>No top jobs yet. Run discovery or lower the match threshold after reviewing jobs.</p>
        )}
      </section>

      {!!personal?.actions.length && (
        <section className="panel">
          <h2>Today&apos;s actions</h2>
          {personal.actions.map((action) => (
            <div className="list-row" key={action.id}>
              <div>
                <strong>{action.title}</strong>
                <p>{action.reason}</p>
              </div>
              <div className="actions">
                {action.jobId && <Link className="btn" to={`/jobs/${action.jobId}`}>Job</Link>}
                {action.applicationId && (
                  <Link className="btn" to={`/applications/${action.applicationId}`}>Application</Link>
                )}
              </div>
            </div>
          ))}
        </section>
      )}

      <section className="panel home-steps">
        <h2>How to use</h2>
        <ol className="workflow-steps">
          <li><Link to="/profile">Profile</Link> — your title, locations, and preferences</li>
          <li><Link to="/cvs">CV</Link> — upload your resume</li>
          <li><Link to="/search-profiles">Search</Link> — define what roles to look for</li>
          <li><strong>Run daily</strong> — discover, rank top jobs, and dry-run applications</li>
          <li><Link to="/applications">Applications</Link> — review dry-run screenshots</li>
          <li><Link to="/review">Review</Link> — decide Apply, Review, or Skip</li>
        </ol>
      </section>
    </div>
  );
}

/** Full-mode daily agent workspace (unchanged behaviour). */
function LegacyTodayPage() {
  const [data, setData] = useState<any>(null);
  const [error, setError] = useState<string | null>(null);
  const [running, setRunning] = useState(false);
  const load = () => api.getToday().then(setData).catch((e) => setError(e.message));
  useEffect(() => { void load(); }, []);
  const run = async () => {
    setRunning(true);
    try {
      await api.runDailyAgent();
      await load();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Run failed');
    } finally {
      setRunning(false);
    }
  };
  const updateAction = async (id: string, action: 'complete' | 'dismiss') => {
    await (action === 'complete' ? api.completeAction(id) : api.dismissAction(id));
    await load();
  };
  return (
    <div className="page">
      <header className="page-header">
        <div><h1>Today</h1><p>{data?.summary ?? 'Your daily job-search workspace.'}</p></div>
        <button className="btn primary" disabled={running} onClick={() => void run()}>
          {running ? 'Running…' : 'Run daily agent'}
        </button>
      </header>
      {error && <div className="alert error">{error}</div>}
      <section className="cards">
        <article><span>Discovered</span><strong>{data?.catalog?.discovered ?? data?.latestRun?.jobsDiscovered ?? '—'}</strong></article>
        <article><span>Relevant</span><strong>{data?.catalog?.relevant ?? '—'}</strong></article>
        <article><span>Review</span><strong>{data?.catalog?.review ?? '—'}</strong></article>
        <article><span>Apply</span><strong>{data?.catalog?.apply ?? '—'}</strong></article>
        <article><span>Actions</span><strong>{data?.actions?.length ?? 0}</strong></article>
      </section>
      <section className="panel">
        <h2>Actions</h2>
        {data?.actions?.map((a: any) => (
          <div className="list-row" key={a.id}>
            <div><strong>{a.title}</strong><p>{a.reason}</p></div>
            <div className="actions">
              {a.jobId && <Link className="btn" to={`/jobs/${a.jobId}`}>Open</Link>}
              <button className="btn" onClick={() => void updateAction(a.id, 'complete')}>Complete</button>
              <button className="btn" onClick={() => void updateAction(a.id, 'dismiss')}>Dismiss</button>
            </div>
          </div>
        )) ?? <p>No actions yet.</p>}
      </section>
      <section className="panel">
        <h2>Top opportunities</h2>
        {data?.topOpportunities?.map((j: any) => (
          <div className="list-row" key={j.jobId}>
            <Link to={`/jobs/${j.jobId}`}>{j.title} @ {j.company}</Link>
            <strong>{j.matchScore ?? j.priorityScore}{j.decision ? ` · ${j.decision}` : ''}</strong>
          </div>
        )) ?? <p>No relevant opportunities yet.</p>}
      </section>
    </div>
  );
}
