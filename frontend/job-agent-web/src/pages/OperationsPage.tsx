import { useEffect, useState } from 'react';
import { api } from '../api';

export function OperationsPage() {
  const [snapshot, setSnapshot] = useState<any>();
  const [alerts, setAlerts] = useState<any[]>([]);
  const [readiness, setReadiness] = useState<any>();
  const [version, setVersion] = useState<any>();
  const [error, setError] = useState('');
  useEffect(() => { Promise.all([api.getOperations(), api.getOperationalAlerts(), api.getReleaseReadiness(), api.getVersion()]).then(([operations, activeAlerts, release, currentVersion]) => { setSnapshot(operations); setAlerts(activeAlerts); setReadiness(release); setVersion(currentVersion); }).catch((e: Error) => setError(e.message)); }, []);
  if (error) return <section><h1>Operations</h1><p className="error">{error}</p></section>;
  return <section><h1>Operations</h1>{!snapshot ? <p>Loading…</p> : <>
    <p>Database: {snapshot.databaseOk ? 'healthy' : 'unavailable'} · Hangfire worker: {snapshot.hangfireWorkerAvailable ? 'available' : 'unavailable'}</p>
    <p>Application queue: {snapshot.applicationQueuePending} · Rematch queue: {snapshot.rematchPending} · Failed tasks: {snapshot.failedTasks}</p>
    <p>Release readiness: {readiness?.status ?? 'loading'} · Version: {version?.version ?? 'unknown'}</p>
    <h2>Alerts</h2><ul>{alerts.length ? alerts.map(x => <li key={x.id}>{x.severity}: {x.component} — {x.message} ({x.occurrenceCount} occurrences)</li>) : <li>No active alerts.</li>}</ul>
    <h2>Sources</h2><ul>{snapshot.sources.map((x: any) => <li key={x.source}>{x.source}: {x.isHealthy ? 'healthy' : 'degraded'}</li>)}</ul>
  </>}</section>;
}
