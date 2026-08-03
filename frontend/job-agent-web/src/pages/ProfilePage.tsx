import { useEffect, useState } from 'react';
import { api } from '../api';
import type { CandidateProfile, WorkMode } from '../types';

const emptyForm = {
  fullName: '',
  currentTitle: '',
  yearsOfExperience: 0,
  preferredWorkMode: 'Hybrid' as WorkMode,
  preferredLocations: '',
  minimumSalary: '',
  currency: 'EUR',
};

export function ProfilePage() {
  const [form, setForm] = useState(emptyForm);
  const [profile, setProfile] = useState<CandidateProfile | null>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.getProfile()
      .then((p) => {
        setProfile(p);
        setForm({
          fullName: p.fullName,
          currentTitle: p.currentTitle,
          yearsOfExperience: p.yearsOfExperience,
          preferredWorkMode: p.preferredWorkMode,
          preferredLocations: p.preferredLocations.join(', '),
          minimumSalary: p.minimumSalary?.toString() ?? '',
          currency: p.currency ?? 'EUR',
        });
      })
      .catch(() => {
        // profile may not exist yet
      });
  }, []);

  const save = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setMessage(null);
    try {
      const saved = await api.upsertProfile({
        fullName: form.fullName,
        currentTitle: form.currentTitle,
        yearsOfExperience: Number(form.yearsOfExperience),
        preferredWorkMode: form.preferredWorkMode,
        preferredLocations: form.preferredLocations
          .split(',')
          .map((x) => x.trim())
          .filter(Boolean),
        minimumSalary: form.minimumSalary ? Number(form.minimumSalary) : null,
        currency: form.currency || null,
      });
      setProfile(saved);
      setMessage('Profile saved.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Save failed');
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Candidate Profile</h1>
          <p>Used by the deterministic matching engine.</p>
        </div>
      </header>
      {message && <div className="alert success">{message}</div>}
      {error && <div className="alert error">{error}</div>}
      <form className="panel form" onSubmit={(e) => void save(e)}>
        <label>Full name<input value={form.fullName} onChange={(e) => setForm({ ...form, fullName: e.target.value })} required /></label>
        <label>Job title<input value={form.currentTitle} onChange={(e) => setForm({ ...form, currentTitle: e.target.value })} required /></label>
        <label>Years of experience<input type="number" step="0.1" value={form.yearsOfExperience} onChange={(e) => setForm({ ...form, yearsOfExperience: Number(e.target.value) })} /></label>
        <label>Preferred work mode
          <select value={form.preferredWorkMode} onChange={(e) => setForm({ ...form, preferredWorkMode: e.target.value as WorkMode })}>
            <option value="Remote">Remote</option>
            <option value="Hybrid">Hybrid</option>
            <option value="OnSite">On-site</option>
            <option value="Unknown">Unknown</option>
          </select>
        </label>
        <label>Preferred locations (comma-separated)
          <input value={form.preferredLocations} onChange={(e) => setForm({ ...form, preferredLocations: e.target.value })} />
        </label>
        <label>Minimum salary
          <input type="number" value={form.minimumSalary} onChange={(e) => setForm({ ...form, minimumSalary: e.target.value })} />
        </label>
        <label>Currency
          <input value={form.currency} onChange={(e) => setForm({ ...form, currency: e.target.value })} />
        </label>
        <button className="btn primary" type="submit">Save profile</button>
      </form>

      {profile && (
        <section className="panel">
          <h2>Assigned skills</h2>
          <ul>
            {profile.skills.map((s) => (
              <li key={s.skillId}>
                {s.skillName} {s.isCore ? '(core)' : ''} — {s.yearsOfExperience} yrs, {s.proficiencyLevel}
              </li>
            ))}
          </ul>
          <p>Manage skill assignments on the Skills page.</p>
        </section>
      )}
    </div>
  );
}
