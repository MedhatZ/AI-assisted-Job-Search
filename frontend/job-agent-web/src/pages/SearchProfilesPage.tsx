import { useEffect, useState } from 'react';
import { api } from '../api';

const empty = { name: '', enabled: true, titles: [], requiredSkills: [], preferredSkills: [], excludedKeywords: [], locations: [], workModes: [], minimumSalary: null, seniority: null, sources: [], priority: 50 };
const list = (value: string) => value.split(',').map(x => x.trim()).filter(Boolean);

export function SearchProfilesPage() {
  const [profiles, setProfiles] = useState<any[]>([]);
  const [name, setName] = useState('');
  const [titles, setTitles] = useState('');
  const [error, setError] = useState<string | null>(null);
  const load = () => api.getSearchProfiles().then(setProfiles).catch(e => setError(e.message));
  useEffect(() => { void load(); }, []);
  const create = async (e: React.FormEvent) => { e.preventDefault(); await api.createSearchProfile({ ...empty, name, titles: list(titles) }); setName(''); setTitles(''); await load(); };
  return <div className="page"><header className="page-header"><div><h1>Search Profiles</h1><p>Reusable job criteria and source filters.</p></div></header>{error && <div className="alert error">{error}</div>}
    <section className="panel"><form className="filters" onSubmit={(e) => void create(e)}><input required placeholder="Profile name" value={name} onChange={e => setName(e.target.value)} /><input placeholder="Titles, comma-separated" value={titles} onChange={e => setTitles(e.target.value)} /><button className="btn primary">Add profile</button></form></section>
    <section className="panel"><table><thead><tr><th>Name</th><th>Titles</th><th>Priority</th><th>Last run</th><th></th></tr></thead><tbody>{profiles.map(p => <tr key={p.id}><td>{p.name}</td><td>{p.titles?.join(', ')}</td><td>{p.priority}</td><td>{p.lastRunAt ? new Date(p.lastRunAt).toLocaleString() : 'Never'}</td><td className="actions"><button className="btn" onClick={() => void api.runSearchProfile(p.id).then(load)}>Run</button><button className="btn" onClick={() => void api.duplicateSearchProfile(p.id).then(load)}>Duplicate</button><button className="btn" onClick={() => void api.deleteSearchProfile(p.id).then(load)}>Delete</button></td></tr>)}</tbody></table></section>
  </div>;
}
