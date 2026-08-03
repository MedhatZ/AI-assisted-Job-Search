import { useCallback, useEffect, useState } from 'react';
import { Link, useLocation } from 'react-router-dom';
import { api } from '../api';
import type { JobListItem } from '../types';

export function JobsPage() {
  const location = useLocation();
  const [jobs, setJobs] = useState<JobListItem[]>([]);
  const [total, setTotal] = useState(0);
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [decision, setDecision] = useState('');
  const [source, setSource] = useState('');
  const [aiAnalyzed, setAiAnalyzed] = useState('');
  const [minScore, setMinScore] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [relevance, setRelevance] = useState('RelevantOnly');
  const [refreshToken, setRefreshToken] = useState(0);

  const loadJobs = useCallback(() => {
    const params = new URLSearchParams({ page: String(page), pageSize: '20', sortBy: 'score', sortDesc: 'true' });
    if (search) params.set('search', search);
    if (decision) params.set('decision', decision);
    if (source) params.set('source', source);
    if (aiAnalyzed) params.set('aiAnalyzed', aiAnalyzed);
    if (minScore) params.set('minimumScore', minScore);
    if (relevance) params.set('relevance', relevance);

    return api.getJobs(params.toString())
      .then((result) => {
        setJobs(result.items);
        setTotal(result.totalCount);
        setError(null);
      })
      .catch((err) => setError(err instanceof Error ? err.message : 'Failed to load jobs'));
  }, [page, search, decision, source, aiAnalyzed, minScore, relevance]);

  useEffect(() => {
    void loadJobs();
  }, [loadJobs, location.key, refreshToken]);

  useEffect(() => {
    const onPageShow = (event: PageTransitionEvent) => {
      if (event.persisted) {
        setRefreshToken((value) => value + 1);
      }
    };

    const onJobsRefresh = () => setRefreshToken((value) => value + 1);

    window.addEventListener('pageshow', onPageShow);
    window.addEventListener('jobagent:jobs-refresh', onJobsRefresh);
    return () => {
      window.removeEventListener('pageshow', onPageShow);
      window.removeEventListener('jobagent:jobs-refresh', onJobsRefresh);
    };
  }, []);

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Jobs</h1>
          <p>{total} jobs shown{relevance === 'RelevantOnly' ? ' (relevant candidates)' : relevance === 'IrrelevantOnly' ? ' (irrelevant)' : ' (all discovered)'}.</p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}
      <section className="panel">
        <div className="filters">
          <input placeholder="Search title or company" value={search} onChange={(e) => { setPage(1); setSearch(e.target.value); }} />
          <select value={decision} onChange={(e) => { setPage(1); setDecision(e.target.value); }}>
            <option value="">All decisions</option>
            <option value="Apply">Apply</option>
            <option value="Review">Review</option>
            <option value="Skip">Skip</option>
          </select>
          <select value={relevance} onChange={(e) => { setPage(1); setRelevance(e.target.value); }}>
            <option value="RelevantOnly">Relevant only</option>
            <option value="All">All discovered</option>
            <option value="IrrelevantOnly">Irrelevant</option>
          </select>
          <select value={source} onChange={(e) => { setPage(1); setSource(e.target.value); }}>
            <option value="">All sources</option>
            <option value="Remotive">Remotive</option>
            <option value="Greenhouse">Greenhouse</option>
            <option value="Lever">Lever</option>
            <option value="Ashby">Ashby</option>
            <option value="Mock">Mock</option>
          </select>
          <select value={aiAnalyzed} onChange={(e) => { setPage(1); setAiAnalyzed(e.target.value); }}>
            <option value="">AI any</option>
            <option value="true">AI analyzed</option>
            <option value="false">Not analyzed</option>
          </select>
          <input type="number" placeholder="Min final score" value={minScore} onChange={(e) => { setPage(1); setMinScore(e.target.value); }} />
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
                  <td>{job.aiFitScore ?? '—'}</td>
                  <td>{job.decision ?? '—'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <div className="pager">
          <button className="btn" disabled={page <= 1} onClick={() => setPage((p) => p - 1)}>Previous</button>
          <span>Page {page}</span>
          <button className="btn" disabled={page * 20 >= total} onClick={() => setPage((p) => p + 1)}>Next</button>
        </div>
      </section>
    </div>
  );
}
