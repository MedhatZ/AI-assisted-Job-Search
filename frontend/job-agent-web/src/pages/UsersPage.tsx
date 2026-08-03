import { useEffect, useState } from 'react';
import { api } from '../api';

export function UsersPage() {
  const [users, setUsers] = useState<any[]>([]);
  const [error, setError] = useState('');
  useEffect(() => { api.getUsers().then(setUsers).catch((e: Error) => setError(e.message)); }, []);
  return <section><h1>Users</h1>{error ? <p className="error">{error}</p> : <ul>{users.map(x => <li key={x.id}>{x.email} — {x.roles?.join(', ')}</li>)}</ul>}</section>;
}
