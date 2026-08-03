import { useEffect, useState } from 'react';
import { api } from '../api';

export function MatchingOptimizationPage() {
  const [suggestions, setSuggestions] = useState<any[]>([]);
  const [configs, setConfigs] = useState<any[]>([]);
  const [result, setResult] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const load = async () => { try { const [s, c] = await Promise.all([api.getMatchingOptimization(), api.getMatchingConfigurations()]); setSuggestions(s); setConfigs(c); } catch (e) { setError(e instanceof Error ? e.message : 'Failed to load matching data'); } };
  useEffect(() => { void load(); }, []);
  const backtest = async (id: string) => { const data = await api.backtestMatchingSuggestion(id); setResult(`${data.label}: ${data.proposedWouldQualify} jobs would qualify. ${data.caution}`); };
  return <div className="page"><header className="page-header"><div><h1>Matching Optimization</h1><p>Outcome-based suggestions require explicit approval.</p></div></header>{error && <div className="alert error">{error}</div>}{result && <div className="alert success">{result}</div>}
    <section className="panel"><h2>Suggestions</h2><table><thead><tr><th>Parameter</th><th>Current</th><th>Suggested</th><th>Confidence</th><th>Status</th><th></th></tr></thead><tbody>{suggestions.map(s => <tr key={s.id}><td>{s.parameterName}</td><td>{s.currentValue}</td><td>{s.suggestedValue}</td><td>{Math.round(s.confidence * 100)}%</td><td>{s.status}</td><td className="actions"><button className="btn" onClick={() => void backtest(s.id)}>Backtest</button><button className="btn primary" disabled={s.status !== 'Proposed'} onClick={() => void api.approveMatchingSuggestion(s.id).then(load)}>Approve</button><button className="btn" disabled={s.status !== 'Proposed'} onClick={() => void api.rejectMatchingSuggestion(s.id).then(load)}>Reject</button></td></tr>)}</tbody></table></section>
    <section className="panel"><h2>Configuration history</h2>{configs.map(c => <div className="list-row" key={c.id}><div><strong>Version {c.version}</strong><p>{c.reason}</p></div><div className="actions">{c.isActive ? <span className="badge apply">Active</span> : <button className="btn" onClick={() => void api.activateMatchingConfiguration(c.id).then(load)}>Activate</button>}</div></div>)}</section>
  </div>;
}
