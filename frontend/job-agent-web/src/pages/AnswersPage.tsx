import { useEffect, useState } from 'react';
import { api } from '../api';
import type { AnswerCategory, ApplicationAnswer } from '../types';

const categories: AnswerCategory[] = [
  'Personal', 'Experience', 'Technical', 'Salary', 'Availability',
  'WorkAuthorization', 'Education', 'Management', 'Other',
];

const empty = { question: '', answer: '', category: 'Other' as AnswerCategory, isVerified: false };

export function AnswersPage() {
  const [items, setItems] = useState<ApplicationAnswer[]>([]);
  const [form, setForm] = useState(empty);
  const [editId, setEditId] = useState<string | null>(null);
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('');
  const [matchQ, setMatchQ] = useState('');
  const [matchResult, setMatchResult] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const load = async () => {
    const params = new URLSearchParams();
    if (search) params.set('search', search);
    if (category) params.set('category', category);
    setItems(await api.getAnswers(params.toString()));
  };

  useEffect(() => {
    void load().catch((err) => setError(err instanceof Error ? err.message : 'Failed to load'));
  }, [search, category]);

  const save = async () => {
    setError(null);
    setMessage(null);
    try {
      if (editId) {
        await api.updateAnswer(editId, form);
        setMessage('Answer updated.');
      } else {
        await api.createAnswer(form);
        setMessage('Answer created.');
      }
      setForm(empty);
      setEditId(null);
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Save failed');
    }
  };

  const runMatch = async () => {
    setMatchResult(null);
    try {
      const result = await api.matchAnswer(matchQ);
      setMatchResult(
        result.needsReview
          ? `NeedsReview (confidence ${result.confidence.toFixed(2)})`
          : `Matched: ${result.answer} (confidence ${result.confidence.toFixed(2)})`,
      );
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Match failed');
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Answer Bank</h1>
          <p>Reusable application answers for Phase 3 automation.</p>
        </div>
      </header>
      {message && <div className="alert success">{message}</div>}
      {error && <div className="alert error">{error}</div>}

      <section className="panel form">
        <h2>{editId ? 'Edit answer' : 'Add answer'}</h2>
        <label>Question<input value={form.question} onChange={(e) => setForm({ ...form, question: e.target.value })} /></label>
        <label>Answer<textarea rows={3} value={form.answer} onChange={(e) => setForm({ ...form, answer: e.target.value })} /></label>
        <label>Category
          <select value={form.category} onChange={(e) => setForm({ ...form, category: e.target.value as AnswerCategory })}>
            {categories.map((c) => <option key={c}>{c}</option>)}
          </select>
        </label>
        <label className="checkbox">
          <input type="checkbox" checked={form.isVerified} onChange={(e) => setForm({ ...form, isVerified: e.target.checked })} />
          Verified
        </label>
        <button className="btn primary" type="button" onClick={() => void save()}>{editId ? 'Update' : 'Create'}</button>
      </section>

      <section className="panel">
        <h2>Match a question</h2>
        <div className="filters">
          <input placeholder="Incoming application question" value={matchQ} onChange={(e) => setMatchQ(e.target.value)} />
          <button className="btn" type="button" onClick={() => void runMatch()}>Match</button>
        </div>
        {matchResult && <p>{matchResult}</p>}
      </section>

      <section className="panel">
        <div className="filters">
          <input placeholder="Search" value={search} onChange={(e) => setSearch(e.target.value)} />
          <select value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="">All categories</option>
            {categories.map((c) => <option key={c}>{c}</option>)}
          </select>
        </div>
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>Question</th>
                <th>Answer</th>
                <th>Category</th>
                <th>Verified</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {items.map((item) => (
                <tr key={item.id}>
                  <td>{item.question}</td>
                  <td>{item.answer}</td>
                  <td>{item.category}</td>
                  <td>{item.isVerified ? 'Yes' : 'No'}</td>
                  <td className="actions">
                    <button className="btn" type="button" onClick={() => {
                      setEditId(item.id);
                      setForm({
                        question: item.question,
                        answer: item.answer,
                        category: item.category,
                        isVerified: item.isVerified,
                      });
                    }}>Edit</button>
                    <button className="btn danger" type="button" onClick={() => void api.deleteAnswer(item.id).then(load)}>Delete</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
