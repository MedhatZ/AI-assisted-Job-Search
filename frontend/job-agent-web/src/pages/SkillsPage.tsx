import { useEffect, useState } from 'react';
import { api } from '../api';
import type { CandidateProfile, ProficiencyLevel, Skill } from '../types';

interface DraftSkill {
  skillId?: string;
  skillName: string;
  yearsOfExperience: number;
  proficiencyLevel: ProficiencyLevel;
  isCore: boolean;
}

export function SkillsPage() {
  const [skills, setSkills] = useState<Skill[]>([]);
  const [profile, setProfile] = useState<CandidateProfile | null>(null);
  const [newSkill, setNewSkill] = useState('');
  const [draft, setDraft] = useState<DraftSkill[]>([]);
  const [message, setMessage] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const reload = async () => {
    const [allSkills, p] = await Promise.all([
      api.getSkills(),
      api.getProfile().catch(() => null),
    ]);
    setSkills(allSkills);
    setProfile(p);
    if (p) {
      setDraft(
        p.skills.map((s) => ({
          skillId: s.skillId,
          skillName: s.skillName,
          yearsOfExperience: s.yearsOfExperience,
          proficiencyLevel: s.proficiencyLevel,
          isCore: s.isCore,
        })),
      );
    }
  };

  useEffect(() => {
    void reload().catch((err) => setError(err instanceof Error ? err.message : 'Failed to load'));
  }, []);

  const createSkill = async () => {
    if (!newSkill.trim()) return;
    setError(null);
    try {
      await api.createSkill(newSkill.trim());
      setNewSkill('');
      await reload();
      setMessage('Skill created.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Create failed');
    }
  };

  const addToProfile = (skill: Skill) => {
    if (draft.some((d) => d.skillId === skill.id || d.skillName === skill.name)) return;
    setDraft((prev) => [
      ...prev,
      {
        skillId: skill.id,
        skillName: skill.name,
        yearsOfExperience: 1,
        proficiencyLevel: 'Advanced',
        isCore: false,
      },
    ]);
  };

  const saveProfileSkills = async () => {
    setError(null);
    setMessage(null);
    try {
      const updated = await api.setProfileSkills({
        skills: draft.map((d) => ({
          skillId: d.skillId,
          skillName: d.skillName,
          yearsOfExperience: d.yearsOfExperience,
          proficiencyLevel: d.proficiencyLevel,
          isCore: d.isCore,
        })),
      });
      setProfile(updated);
      setMessage('Profile skills updated.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Save failed');
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Skills</h1>
          <p>Catalog skills and assign core/additional skills to your profile.</p>
        </div>
      </header>
      {message && <div className="alert success">{message}</div>}
      {error && <div className="alert error">{error}</div>}

      <section className="panel">
        <h2>Skill catalog</h2>
        <div className="filters">
          <input placeholder="New skill name" value={newSkill} onChange={(e) => setNewSkill(e.target.value)} />
          <button className="btn primary" type="button" onClick={() => void createSkill()}>Add skill</button>
        </div>
        <ul className="chip-list">
          {skills.map((skill) => (
            <li key={skill.id}>
              <button type="button" className="chip" onClick={() => addToProfile(skill)}>{skill.name} +</button>
            </li>
          ))}
        </ul>
      </section>

      <section className="panel">
        <h2>Profile skills {profile ? '' : '(create a profile first)'}</h2>
        {draft.map((item, index) => (
          <div className="skill-row" key={`${item.skillName}-${index}`}>
            <strong>{item.skillName}</strong>
            <label>
              Years
              <input
                type="number"
                value={item.yearsOfExperience}
                onChange={(e) => {
                  const value = Number(e.target.value);
                  setDraft((prev) => prev.map((d, i) => (i === index ? { ...d, yearsOfExperience: value } : d)));
                }}
              />
            </label>
            <label>
              Level
              <select
                value={item.proficiencyLevel}
                onChange={(e) => {
                  const value = e.target.value as ProficiencyLevel;
                  setDraft((prev) => prev.map((d, i) => (i === index ? { ...d, proficiencyLevel: value } : d)));
                }}
              >
                <option>Beginner</option>
                <option>Intermediate</option>
                <option>Advanced</option>
                <option>Expert</option>
              </select>
            </label>
            <label className="checkbox">
              <input
                type="checkbox"
                checked={item.isCore}
                onChange={(e) => {
                  const checked = e.target.checked;
                  setDraft((prev) => prev.map((d, i) => (i === index ? { ...d, isCore: checked } : d)));
                }}
              />
              Core
            </label>
            <button className="btn danger" type="button" onClick={() => setDraft((prev) => prev.filter((_, i) => i !== index))}>
              Remove
            </button>
          </div>
        ))}
        <button className="btn primary" type="button" onClick={() => void saveProfileSkills()} disabled={!profile && draft.length === 0}>
          Save profile skills
        </button>
      </section>
    </div>
  );
}
