import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { api } from '../api';
import type { DashboardMetrics, DiscoverSummary, JobListItem } from '../types';

export function DashboardPage() {
  const [metrics, setMetrics] = useState<DashboardMetrics | null>(null);
  const [jobs, setJobs] = useState<JobListItem[]>([]);
  const [summary, setSummary] = useState<DiscoverSummary | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);
  const [decision, setDecision] = useState('');
  const [minScore, setMinScore] = useState('');
  const [workMode, setWorkMode] = useState('');
  const [source, setSource] = useState('');

  const load = async () => {
    try {
      setError(null);
      const params = new URLSearchParams({ page: '1', pageSize: '20', sortBy: 'score', sortDesc: 'true', relevance: 'RelevantOnly' });
      if (decision) params.set('decision', decision);
      if (minScore) params.set('minimumScore', minScore);
      if (workMode) params.set('workMode', workMode);
      if (source) params.set('source', source);
      const [m, j] = await Promise.all([api.getDashboard(), api.getJobs(params.toString())]);
      setMetrics(m);
      setJobs(j.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load dashboard');
    }
  };

  useEffect(() => {
    void load();
  }, [decision, minScore, workMode, source]);

  const discover = async () => {
    setLoading(true);
    setError(null);
    try {
      const result = await api.discoverJobs();
      setSummary(result);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Discovery failed');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Dashboard</h1>
          <p>Track discovered jobs, AI analysis, and match decisions.</p>
        </div>
        <button className="btn primary" onClick={() => void discover()} disabled={loading}>
          {loading ? 'Discovering…' : 'Discover Jobs'}
        </button>
      </header>

      {error && <div className="alert error">{error}</div>}
      {summary && (
        <div className="alert success">
          Found {summary.found}: {summary.newJobs} new, {summary.duplicates} duplicates, AI {summary.aiAnalyzed} —
          Apply {summary.apply}, Review {summary.review}, Skip {summary.skip}
        </div>
      )}

      <section className="cards">
        <article><span>Discovered</span><strong>{metrics?.totalDiscovered ?? metrics?.jobsFound ?? '—'}</strong></article>
        <article><span>Relevant</span><strong>{metrics?.relevantJobs ?? '—'}</strong></article>
        <article><span>Irrelevant</span><strong>{metrics?.irrelevantJobs ?? '—'}</strong></article>
        <article><span>Apply</span><strong>{metrics?.apply ?? '—'}</strong></article>
        <article><span>Need Review</span><strong>{metrics?.needReview ?? '—'}</strong></article>
        <article><span>Today</span><strong>{metrics?.jobsDiscoveredToday ?? '—'}</strong></article>
        <article><span>AI Analyzed</span><strong>{metrics?.aiAnalyzed ?? '—'}</strong></article>
        <article><span>Avg Score (relevant)</span><strong>{metrics?.averageFinalScore?.toFixed(0) ?? '—'}</strong></article>
      </section>

      <section className="panel">
        <div className="filters">
          <select value={decision} onChange={(e) => setDecision(e.target.value)}>
            <option value="">All decisions</option>
            <option value="Apply">Apply</option>
            <option value="Review">Review</option>
            <option value="Skip">Skip</option>
          </select>
          <input type="number" placeholder="Min final score" value={minScore} onChange={(e) => setMinScore(e.target.value)} />
          <select value={workMode} onChange={(e) => setWorkMode(e.target.value)}>
            <option value="">All work modes</option>
            <option value="Remote">Remote</option>
            <option value="Hybrid">Hybrid</option>
            <option value="OnSite">On-site</option>
          </select>
          <select value={source} onChange={(e) => setSource(e.target.value)}>
            <option value="">All sources</option>
            <option value="Remotive">Remotive</option>
            <option value="Greenhouse">Greenhouse</option>
            <option value="Lever">Lever</option>
            <option value="Ashby">Ashby</option>
            <option value="Mock">Mock</option>
          </select>
        </div>

        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Job</th>
                <th>Company</th>
                <th>Source</th>
                <th>Final</th>
                <th>Det</th>
                <th>AI</th>
                <th>Decision</th>
                <th>Discovered</th>
              </tr>
            </thead>
            <tbody>
              {jobs.map((job) => (
                <tr key={job.id}>
                  <td><Link to={`/jobs/${job.id}`}>{job.title}</Link></td>
                  <td>{job.company}</td>
                  <td>{job.source}</td>
                  <td>{job.matchScore ?? '—'}</td>
                  <td>{job.deterministicScore ?? '—'}</td>
                  <td>{job.aiFitScore ?? (job.hasAiAnalysis ? '—' : 'n/a')}</td>
                  <td><span className={`badge ${job.decision?.toLowerCase() ?? ''}`}>{job.decision ?? '—'}</span></td>
                  <td>{new Date(job.discoveredAt).toLocaleDateString()}</td>
                </tr>
              ))}
              {jobs.length === 0 && (
                <tr><td colSpan={8}>No jobs yet. Run Discover Jobs.</td></tr>
              )}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
