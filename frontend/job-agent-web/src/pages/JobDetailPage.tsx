import { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { api } from '../api';
import type { ApplicationStatus, JobDetail, MatchDecision } from '../types';
import { formatJobDescription } from '../utils/jobDescription';

function formatAppStatus(status?: ApplicationStatus | null): string {
  if (!status) return 'Not Started';
  switch (status) {
    case 'NeedsReview':
      return 'Needs Review';
    case 'ReadyForSubmit':
      return 'Ready for Submit';
    default:
      return status;
  }
}

export function JobDetailPage() {
  const { id } = useParams();
  const [job, setJob] = useState<JobDetail | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const load = async () => {
    if (!id) return;
    try {
      setJob(await api.getJob(id));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load job');
    }
  };

  useEffect(() => {
    void load();
  }, [id]);

  const setDecision = async (decision: MatchDecision) => {
    if (!id) return;
    setBusy(true);
    setError(null);
    try {
      setJob(await api.updateDecision(id, decision));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update decision');
    } finally {
      setBusy(false);
    }
  };

  const rematch = async () => {
    if (!id) return;
    setBusy(true);
    try {
      await api.rematchJob(id);
      await load();
      window.dispatchEvent(new Event('jobagent:jobs-refresh'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Rematch failed');
    } finally {
      setBusy(false);
    }
  };

  const analyze = async () => {
    if (!id) return;
    setBusy(true);
    setError(null);
    try {
      await api.analyzeJob(id);
      await load();
      window.dispatchEvent(new Event('jobagent:jobs-refresh'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'AI analysis failed');
    } finally {
      setBusy(false);
    }
  };

  const createApplication = async () => {
    if (!id) return;
    if (job?.application) {
      window.location.href = `/applications/${job.application.id}`;
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const app = await api.prepareApplication(id);
      window.location.href = `/applications/${app.id}`;
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create application');
    } finally {
      setBusy(false);
    }
  };

  if (!job) {
    return <div className="page"><p>{error ?? 'Loading…'}</p></div>;
  }

  const ai = job.aiAnalysis;

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <p><Link to="/jobs">← Jobs</Link></p>
          <h1>{job.title}</h1>
          <p>{job.company} · {job.location ?? 'N/A'} · {job.workMode} · {job.source}</p>
        </div>
        <div className="actions">
          <button className="btn" onClick={() => void rematch()} disabled={busy}>Re-match</button>
          <button className="btn" onClick={() => void analyze()} disabled={busy}>Run AI Analysis</button>
          <button className="btn success" onClick={() => void setDecision('Apply')} disabled={busy}>Apply</button>
          <button className="btn warning" onClick={() => void setDecision('Review')} disabled={busy}>Review</button>
          <button className="btn danger" onClick={() => void setDecision('Skip')} disabled={busy}>Skip</button>
          {(job.match?.decision === 'Apply' || job.match?.decision === 'Review') && (
            <button className="btn" onClick={() => void createApplication()} disabled={busy}>
              {job.application ? 'Open Application' : 'Create Application'}
            </button>
          )}
          {job.application && (
            <Link className="btn" to={`/applications/${job.application.id}`}>Application details</Link>
          )}
          <button
            className="btn"
            disabled={busy}
            onClick={() => void (async () => {
              setBusy(true);
              try {
                await api.tailorCv(job.id);
                await load();
              } catch (err) {
                setError(err instanceof Error ? err.message : 'Tailor failed');
              } finally {
                setBusy(false);
              }
            })()}
          >
            Generate Tailored CV
          </button>
          <button
            className="btn"
            disabled={busy}
            onClick={() => void (async () => {
              setBusy(true);
              try {
                await api.generateCoverLetter(job.id);
                await load();
              } catch (err) {
                setError(err instanceof Error ? err.message : 'Cover letter failed');
              } finally {
                setBusy(false);
              }
            })()}
          >
            Generate Cover Letter
          </button>
        </div>
      </header>

      {error && <div className="alert error">{error}</div>}

      <section className="score-strip">
        <div><span>Deterministic</span><strong>{job.match?.deterministicScore ?? '—'}</strong></div>
        <div><span>AI</span><strong>{job.match?.aiFitScore ?? '—'}</strong></div>
        <div><span>Final</span><strong>{job.match?.score ?? '—'}</strong></div>
        <div><span>Decision</span><strong>{job.match?.decision ?? '—'}</strong></div>
        <div><span>AI Confidence</span><strong>{job.match?.aiConfidence != null ? job.match.aiConfidence.toFixed(2) : '—'}</strong></div>
        <div><span>Application</span><strong>{formatAppStatus(job.application?.status)}</strong></div>
      </section>

      <section className="detail-grid">
        <article className="panel">
          <h2>Description</h2>
          <div className="job-description">{formatJobDescription(job.description)}</div>
          {job.applicationUrl && (
            <p>
              Application URL:{' '}
              <a href={job.applicationUrl} target="_blank" rel="noreferrer">{job.applicationUrl}</a>
            </p>
          )}
          <p>
            Salary:{' '}
            {job.salaryMin || job.salaryMax
              ? `${job.salaryMin ?? '?'} – ${job.salaryMax ?? '?'} ${job.currency ?? ''}`
              : 'Not listed'}
          </p>
          <p>Status: {job.application?.status ?? '—'}</p>
          {job.match?.isManualOverride && <p className="alert warning">Manual override is active.</p>}
        </article>

        <article className="panel">
          <h2>Match explanation</h2>
          {job.match ? (
            <>
              {job.match.isBlocked && <div className="alert error">{job.match.blockReason}</div>}
              <h3>Matching skills</h3>
              <ul>{job.match.matchingSkills.map((s) => <li key={s}>{s}</li>)}</ul>
              <h3>Missing skills</h3>
              <ul>{job.match.missingSkills.map((s) => <li key={s}>{s}</li>)}</ul>
              <h3>Explanation</h3>
              <pre className="job-description">{job.match.explanation}</pre>
            </>
          ) : (
            <p>No match evaluated yet.</p>
          )}
        </article>

        <article className="panel">
          <h2>AI Analysis</h2>
          {!ai || ai.status === 'Skipped' ? (
            <p>AI analysis not available</p>
          ) : ai.status === 'Failed' ? (
            <div className="alert error">AI failed: {ai.errorMessage ?? 'Unknown error'}</div>
          ) : (
            <>
              <p><strong>Provider/Model:</strong> {ai.provider} / {ai.model}</p>
              <p><strong>AI Score:</strong> {ai.fitScore} · Confidence {ai.confidence.toFixed(2)}</p>
              <p><strong>Recommendation:</strong> {ai.recommendation}</p>
              <p>{ai.summary}</p>
              <h3>Strong matches</h3>
              <ul>{ai.strongMatches.map((s) => <li key={s}>{s}</li>)}</ul>
              <h3>Missing skills</h3>
              <ul>{ai.missingSkills.map((s) => <li key={s}>{s}</li>)}</ul>
              <h3>Blockers</h3>
              <ul>{ai.blockers.length ? ai.blockers.map((s) => <li key={s}>{s}</li>) : <li>None</li>}</ul>
              <h3>Risks</h3>
              <ul>{ai.risks.length ? ai.risks.map((s) => <li key={s}>{s}</li>) : <li>None</li>}</ul>
              <p>Seniority: {ai.seniorityFit} · Location: {ai.locationFit} · Salary: {ai.salaryFit}</p>
            </>
          )}
        </article>
      </section>
    </div>
  );
}
