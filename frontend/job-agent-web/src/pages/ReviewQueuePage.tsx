import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { API_BASE, api } from '../api';
import type { ApplicationReviewItem } from '../types';

export function ReviewQueuePage() {
  const [items, setItems] = useState<ApplicationReviewItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [answers, setAnswers] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState<string | null>(null);

  const load = async () => {
    setItems(await api.getReviewQueue());
  };

  useEffect(() => {
    load().catch((err) => setError(err instanceof Error ? err.message : 'Failed to load'));
  }, []);

  const resolve = async (item: ApplicationReviewItem, useSuggested: boolean, saveToBank: boolean) => {
    setBusy(item.id);
    setError(null);
    try {
      await api.resolveReview(item.id, {
        resolvedAnswer: useSuggested ? undefined : answers[item.id],
        useSuggested,
        saveToAnswerBank: saveToBank,
      });
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Resolve failed');
    } finally {
      setBusy(null);
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>Review Queue</h1>
          <p>Human-in-the-loop items that blocked application automation.</p>
        </div>
      </header>
      {error && <div className="alert error">{error}</div>}

      {items.length === 0 ? (
        <section className="panel"><p>No pending review items.</p></section>
      ) : (
        items.map((item) => (
          <section className="panel" key={item.id}>
            <h2>{item.jobTitle ?? 'Job'} · {item.company ?? ''}</h2>
            <p><strong>Reason:</strong> {item.reason}</p>
            <p><strong>Question / issue:</strong> {item.questionText}</p>
            <p>
              Suggested: {item.suggestedAnswer ?? '—'}
              {item.matchConfidence != null ? ` (confidence ${item.matchConfidence.toFixed(2)})` : ''}
            </p>
            <p>Created: {new Date(item.createdAt).toLocaleString()}</p>
            {item.screenshotUrl && (
              <p>
                <img
                  src={`${API_BASE}${item.screenshotUrl}`}
                  alt="Review screenshot"
                  style={{ maxWidth: 420, borderRadius: 8 }}
                />
              </p>
            )}
            <div className="actions" style={{ flexWrap: 'wrap', gap: 8 }}>
              <input
                placeholder="Enter answer"
                value={answers[item.id] ?? ''}
                onChange={(e) => setAnswers((prev) => ({ ...prev, [item.id]: e.target.value }))}
                style={{ minWidth: 240 }}
              />
              <button className="btn" disabled={busy === item.id} onClick={() => void resolve(item, false, false)}>
                Resolve
              </button>
              <button className="btn" disabled={busy === item.id || !item.suggestedAnswer} onClick={() => void resolve(item, true, false)}>
                Use suggested
              </button>
              <button className="btn success" disabled={busy === item.id} onClick={() => void resolve(item, false, true)}>
                Resolve + save to Answer Bank
              </button>
              <button className="btn danger" disabled={busy === item.id} onClick={() => void api.skipReview(item.id).then(load)}>
                Skip application
              </button>
              <Link className="btn" to={`/applications/${item.applicationId}`}>Open application</Link>
              <button
                className="btn"
                disabled={busy === item.id}
                onClick={() => void api.resumeApplication(item.applicationId).then(load)}
              >
                Retry / Resume
              </button>
            </div>
          </section>
        ))
      )}
    </div>
  );
}
