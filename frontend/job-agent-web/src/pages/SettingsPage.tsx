import { useEffect, useState } from 'react';
import { api } from '../api';
import type { AiUsageSummary, DiscoveryRun, RuntimeSettings } from '../types';

export function SettingsPage() {
  const [settings, setSettings] = useState<RuntimeSettings | null>(null);
  const [usage, setUsage] = useState<AiUsageSummary | null>(null);
  const [runs, setRuns] = useState<DiscoveryRun[]>([]);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    Promise.all([api.getSettings(), api.getAiUsage(), api.getDiscoveryRuns()])
      .then(([s, u, r]) => {
        setSettings(s);
        setUsage(u);
        setRuns(r);
      })
      .catch((err) => setError(err instanceof Error ? err.message : 'Failed to load settings'));
  }, []);

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Settings</h1>
          <p>Read-only runtime configuration (secrets are never exposed).</p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}

      {settings && (
        <>
          <section className="panel">
            <h2>Job Discovery</h2>
            <ul>
              <li>Scheduler enabled: {settings.jobDiscovery.enabled ? 'Yes' : 'No'}</li>
              <li>Cron: <code>{settings.jobDiscovery.cron}</code></li>
              <li>Keywords: {settings.jobDiscovery.keywords ?? '—'}</li>
              <li>Max results: {settings.jobDiscovery.maxResults}</li>
            </ul>
          </section>

          <section className="panel">
            <h2>Job Sources</h2>
            <ul>
              <li>Mock: {settings.jobSources.mockEnabled ? 'Enabled' : 'Disabled'}</li>
              <li>Remotive: {settings.jobSources.remotiveEnabled ? 'Enabled' : 'Disabled'}</li>
            </ul>
          </section>

          <section className="panel">
            <h2>AI</h2>
            <ul>
              <li>Enabled: {settings.ai.enabled ? 'Yes' : 'No'}</li>
              <li>Provider: {settings.ai.provider}</li>
              <li>Model: {settings.ai.model}</li>
              <li>API key configured: {settings.ai.apiKeyConfigured ? 'Yes' : 'No'}</li>
              <li>Min deterministic score: {settings.ai.minimumDeterministicScore}</li>
              <li>Max analyses / run: {settings.ai.maxJobsPerDiscoveryRun}</li>
              <li>Daily limit: {settings.ai.maxDailyAnalyses}</li>
            </ul>
          </section>

          <section className="panel">
            <h2>Matching</h2>
            <ul>
              <li>Apply threshold: {settings.matching.applyThreshold}</li>
              <li>Review threshold: {settings.matching.reviewThreshold}</li>
              <li>Deterministic weight: {settings.matching.deterministicWeight}</li>
              <li>AI weight: {settings.matching.aiWeight}</li>
            </ul>
            <p>Change values via environment variables / appsettings and restart the API.</p>
          </section>

          <section className="panel">
            <h2>Application Automation</h2>
            <ul>
              <li>Enabled: {settings.applicationAutomation.enabled ? 'Yes' : 'No'}</li>
              <li>Dry run by default: {settings.applicationAutomation.dryRunByDefault ? 'Yes' : 'No'}</li>
              <li>Auto-submit: {settings.applicationAutomation.autoSubmitEnabled ? 'Yes' : 'No'}</li>
              <li>Background execution: {settings.applicationAutomation.backgroundExecutionEnabled ? 'Yes' : 'No'}</li>
              <li>Answer confidence threshold: {settings.applicationAutomation.answerConfidenceThreshold}</li>
              <li>Screenshots: {settings.applicationAutomation.screenshotEnabled ? 'Yes' : 'No'}</li>
              <li>Max concurrent: {settings.applicationAutomation.maxConcurrentApplications}</li>
            </ul>
          </section>
        </>
      )}

      {usage && (
        <section className="panel">
          <h2>AI Usage</h2>
          <ul>
            <li>Today: {usage.analysesToday} analyses / {usage.tokensToday} tokens / cost {usage.estimatedCostToday ?? 'n/a'}</li>
            <li>Total: {usage.analysesTotal} analyses / {usage.tokensTotal} tokens / cost {usage.estimatedCostTotal ?? 'n/a'}</li>
            <li>Failures today: {usage.failuresToday}</li>
          </ul>
        </section>
      )}

      <section className="panel">
        <h2>Discovery Runs</h2>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Started</th>
                <th>Trigger</th>
                <th>Status</th>
                <th>Found</th>
                <th>New</th>
                <th>AI</th>
                <th>Apply/Review/Skip</th>
              </tr>
            </thead>
            <tbody>
              {runs.map((run) => (
                <tr key={run.id}>
                  <td>{new Date(run.startedAt).toLocaleString()}</td>
                  <td>{run.triggeredBy}</td>
                  <td>{run.status}</td>
                  <td>{run.jobsFound}</td>
                  <td>{run.newJobs}</td>
                  <td>{run.aiAnalyzed}</td>
                  <td>{run.applyCount}/{run.reviewCount}/{run.skipCount}</td>
                </tr>
              ))}
              {runs.length === 0 && <tr><td colSpan={7}>No discovery runs yet.</td></tr>}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
