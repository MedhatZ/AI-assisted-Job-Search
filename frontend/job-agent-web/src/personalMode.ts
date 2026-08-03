/**
 * Personal Mode hides enterprise/SaaS surfaces while keeping routes and APIs intact.
 * Set VITE_PERSONAL_MODE=false to restore the full navigation.
 */
export const personalMode = import.meta.env.VITE_PERSONAL_MODE !== 'false';

export type NavLink = { to: string; label: string };

export const personalNavLinks: NavLink[] = [
  { to: '/', label: 'Home' },
  { to: '/profile', label: 'Profile' },
  { to: '/skills', label: 'Skills' },
  { to: '/cvs', label: 'CV' },
  { to: '/search-profiles', label: 'Search' },
  { to: '/target-companies', label: 'Target Companies' },
  { to: '/jobs', label: 'Jobs' },
  { to: '/review', label: 'Review' },
  { to: '/applications', label: 'Applications' },
];

export const fullNavLinks: NavLink[] = [
  { to: '/', label: 'Today' },
  { to: '/search-profiles', label: 'Search Profiles' },
  { to: '/target-companies', label: 'Target Companies' },
  { to: '/responses', label: 'Responses' },
  { to: '/matching', label: 'Matching' },
  { to: '/dashboard', label: 'Dashboard' },
  { to: '/jobs', label: 'Jobs' },
  { to: '/queue', label: 'Application Queue' },
  { to: '/review', label: 'Review Queue' },
  { to: '/analytics', label: 'Analytics' },
  { to: '/profile', label: 'Candidate Profile' },
  { to: '/skills', label: 'Skills' },
  { to: '/cvs', label: 'CV Management' },
  { to: '/answers', label: 'Answer Bank' },
  { to: '/settings', label: 'Settings' },
];
