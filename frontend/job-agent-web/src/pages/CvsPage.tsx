import { useEffect, useState } from 'react';
import { api } from '../api';
import type { CvItem } from '../types';

export function CvsPage() {
  const [cvs, setCvs] = useState<CvItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [message, setMessage] = useState<string | null>(null);

  const load = async () => {
    setCvs(await api.getCvs());
  };

  useEffect(() => {
    void load().catch((err) => setError(err instanceof Error ? err.message : 'Failed to load CVs'));
  }, []);

  const onUpload = async (file: File | null) => {
    if (!file) return;
    setError(null);
    setMessage(null);
    try {
      await api.uploadCv(file);
      await load();
      setMessage('CV uploaded.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Upload failed');
    }
  };

  return (
    <div className="page">
      <header className="page-header">
        <div>
          <h1>CV Management</h1>
          <p>Upload PDF or DOCX. Mark one CV as primary.</p>
        </div>
        <label className="btn primary file-btn">
          Upload CV
          <input
            type="file"
            accept=".pdf,.docx,application/pdf,application/vnd.openxmlformats-officedocument.wordprocessingml.document"
            hidden
            onChange={(e) => void onUpload(e.target.files?.[0] ?? null)}
          />
        </label>
      </header>
      {message && <div className="alert success">{message}</div>}
      {error && <div className="alert error">{error}</div>}
      <section className="panel">
        <div className="table-wrap">
          <table>
            <thead>
              <tr>
                <th>File</th>
                <th>Size</th>
                <th>Primary</th>
                <th>Uploaded</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {cvs.map((cv) => (
                <tr key={cv.id}>
                  <td>{cv.fileName}</td>
                  <td>{(cv.fileSizeBytes / 1024).toFixed(1)} KB</td>
                  <td>{cv.isPrimary ? 'Yes' : 'No'}</td>
                  <td>{new Date(cv.uploadedAt).toLocaleString()}</td>
                  <td className="actions">
                    {!cv.isPrimary && (
                      <button className="btn" type="button" onClick={() => void api.setPrimaryCv(cv.id).then(load)}>
                        Set primary
                      </button>
                    )}
                    <button
                      className="btn danger"
                      type="button"
                      onClick={() => void api.deleteCv(cv.id).then(load).catch((err) => setError(err.message))}
                    >
                      Delete
                    </button>
                  </td>
                </tr>
              ))}
              {cvs.length === 0 && <tr><td colSpan={5}>No CVs uploaded yet.</td></tr>}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
