import { useEffect, useState } from 'react';
import { api } from '../api';

const PROVIDERS = ['Greenhouse', 'Lever', 'Ashby', 'Workday', 'Generic'];

export function TargetCompaniesPage() {
  const [companies, setCompanies] = useState<any[]>([]);
  const [name, setName] = useState('');
  const [url, setUrl] = useState('');
  const [boardToken, setBoardToken] = useState('');
  const [provider, setProvider] = useState('Greenhouse');
  const [error, setError] = useState<string | null>(null);
  const load = () => api.getTargetCompanies().then(setCompanies).catch(e => setError(e.message));
  useEffect(() => { void load(); }, []);
  const create = async (e: React.FormEvent) => {
    e.preventDefault();
    await api.createTargetCompany({
      name,
      careersUrl: url || null,
      preferred: true,
      priority: 50,
      enabled: true,
      detectedProvider: provider || null,
      boardToken: boardToken || null,
    });
    setName('');
    setUrl('');
    setBoardToken('');
    await load();
  };
  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Target Companies</h1>
          <p>
            Greenhouse, Lever, and Ashby discovery require a board token per company.
            Use the careers board URL (for example https://boards.greenhouse.io/gitlab) or set the board token explicitly (gitlab).
          </p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}
      <section className="panel">
        <form className="filters" onSubmit={(e) => void create(e)}>
          <input required placeholder="Company name" value={name} onChange={e => setName(e.target.value)} />
          <input placeholder="Careers / board URL" value={url} onChange={e => setUrl(e.target.value)} />
          <input placeholder="Board token (e.g. gitlab)" value={boardToken} onChange={e => setBoardToken(e.target.value)} />
          <select value={provider} onChange={e => setProvider(e.target.value)}>
            {PROVIDERS.map(p => <option key={p} value={p}>{p}</option>)}
          </select>
          <button className="btn primary">Add company</button>
        </form>
      </section>
      <section className="panel">
        <table>
          <thead>
            <tr>
              <th>Company</th>
              <th>Provider</th>
              <th>Board token</th>
              <th>Preferred</th>
              <th>Checked</th>
              <th></th>
            </tr>
          </thead>
          <tbody>
            {companies.map(c => (
              <tr key={c.id}>
                <td>{c.name}</td>
                <td>{c.detectedProvider ?? '—'}</td>
                <td>{c.boardToken ?? '—'}</td>
                <td>{c.preferred ? 'Yes' : 'No'}</td>
                <td>{c.lastCheckedAt ? new Date(c.lastCheckedAt).toLocaleString() : 'Never'}</td>
                <td><button className="btn" onClick={() => void api.deleteTargetCompany(c.id).then(load)}>Delete</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </section>
    </div>
  );
}
