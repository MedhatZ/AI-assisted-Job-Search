import { NavLink, Outlet } from 'react-router-dom';
import './Layout.css';
import { useAuth } from '../AuthContext';
import { fullNavLinks, personalMode, personalNavLinks } from '../personalMode';

export function Layout() {
  const { auth } = useAuth();
  const roles = auth?.roles ?? [];
  const mayManageMailbox = roles.some(role => ['Owner', 'Admin', 'Operator'].includes(role));
  const mayAdminister = roles.some(role => ['Owner', 'Admin'].includes(role));

  const baseLinks = personalMode ? personalNavLinks : fullNavLinks;
  const visibleLinks = personalMode
    ? baseLinks
    : [
        ...baseLinks,
        ...(mayManageMailbox ? [{ to: '/mailbox', label: 'Mailbox' }] : []),
        ...(mayAdminister ? [{ to: '/operations', label: 'Operations' }, { to: '/users', label: 'Users' }] : []),
      ];

  return (
    <div className="app-shell">
      <aside className="sidebar">
        <div className="brand">
          <span className="brand-mark">JA</span>
          <div>
            <strong>JobAgent</strong>
            <p>{personalMode ? 'Personal' : 'Phase 6'}</p>
          </div>
        </div>
        <nav>
          {visibleLinks.map((link) => (
            <NavLink key={link.to} to={link.to} end={link.to === '/'}>
              {link.label}
            </NavLink>
          ))}
        </nav>
      </aside>
      <main className="content">
        <Outlet />
      </main>
    </div>
  );
}
