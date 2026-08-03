const API_BASE = import.meta.env.VITE_API_BASE_URL ?? 'http://localhost:5186';
const auth = () => {
  const raw = sessionStorage.getItem('jobagent.auth');
  return raw ? (JSON.parse(raw) as { token?: string }).token : undefined;
};

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    cache: 'no-store',
    ...init,
    headers: {
      ...(init?.body instanceof FormData ? {} : { 'Content-Type': 'application/json' }),
      ...(auth() ? { Authorization: `Bearer ${auth()}` } : {}),
      ...init?.headers,
    },
  });

  if (!response.ok) {
    if (response.status === 401 && !path.startsWith('/api/auth/login')) {
      sessionStorage.removeItem('jobagent.auth');
      window.location.assign('/login');
    }
    let message = `Request failed (${response.status})`;
    if (response.status === 403) message = 'You do not have permission to perform this action.';
    if (response.status === 429) message = 'Too many requests. Please wait and try again.';
    if (response.status >= 500) message = 'The service encountered an error. Please try again shortly.';
    try {
      const payload = await response.json();
      message = payload.message ?? message;
    } catch {
      // ignore
    }
    throw new Error(message);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return response.json() as Promise<T>;
}

export const api = {
  login: (email: string, password: string) => request<{ token?: string; user?: { email: string; roles: string[] } }>('/api/auth/login', { method: 'POST', body: JSON.stringify({ email, password }) }),
  getDashboard: () => request<import('./types').DashboardMetrics>('/api/dashboard'),
  getProfile: () => request<import('./types').CandidateProfile>('/api/profile'),
  upsertProfile: (body: unknown) =>
    request<import('./types').CandidateProfile>('/api/profile', { method: 'PUT', body: JSON.stringify(body) }),
  setProfileSkills: (body: unknown) =>
    request<import('./types').CandidateProfile>('/api/profile/skills', { method: 'PUT', body: JSON.stringify(body) }),
  getSkills: () => request<import('./types').Skill[]>('/api/skills'),
  createSkill: (name: string) =>
    request<import('./types').Skill>('/api/skills', { method: 'POST', body: JSON.stringify({ name }) }),
  deleteSkill: (id: string) => request<void>(`/api/skills/${id}`, { method: 'DELETE' }),
  getCvs: () => request<import('./types').CvItem[]>('/api/cvs'),
  uploadCv: (file: File) => {
    const form = new FormData();
    form.append('file', file);
    return request<import('./types').CvItem>('/api/cvs', { method: 'POST', body: form });
  },
  setPrimaryCv: (id: string) => request<void>(`/api/cvs/${id}/primary`, { method: 'POST' }),
  deleteCv: (id: string) => request<void>(`/api/cvs/${id}`, { method: 'DELETE' }),
  getJobs: (query: string) =>
    request<import('./types').PagedResult<import('./types').JobListItem>>(`/api/jobs?${query}`),
  getJob: (id: string) => request<import('./types').JobDetail>(`/api/jobs/${id}`),
  discoverJobs: () =>
    request<import('./types').DiscoverSummary>('/api/jobs/discover', { method: 'POST' }),
  rematchJob: (id: string) =>
    request<import('./types').JobMatch>(`/api/jobs/${id}/match`, { method: 'POST' }),
  analyzeJob: (id: string) =>
    request<import('./types').JobAiAnalysis>(`/api/jobs/${id}/analyze`, { method: 'POST' }),
  updateDecision: (id: string, decision: string) =>
    request<import('./types').JobDetail>(`/api/jobs/${id}/decision`, {
      method: 'POST',
      body: JSON.stringify({ decision }),
    }),
  getApplications: () => request<import('./types').ApplicationItem[]>('/api/applications'),
  getApplication: (id: string) =>
    request<import('./types').ApplicationDetail>(`/api/applications/${id}`),
  prepareApplication: (jobId: string) =>
    request<import('./types').ApplicationDetail>(`/api/applications/${jobId}/prepare`, { method: 'POST' }),
  runApplication: (id: string, dryRun = true) =>
    request<import('./types').ApplicationAutomationResult>(
      `/api/applications/${id}/run?dryRun=${dryRun}`,
      { method: 'POST' },
    ),
  resumeApplication: (id: string) =>
    request<import('./types').ApplicationAutomationResult>(`/api/applications/${id}/resume`, { method: 'POST' }),
  submitApplication: (id: string) =>
    request<import('./types').ApplicationAutomationResult>(`/api/applications/${id}/submit`, { method: 'POST' }),
  /** Loads an artifact with the JWT; use blob URLs for img src. */
  fetchArtifactObjectUrl: async (artifactPath: string) => {
    const response = await fetch(`${API_BASE}${artifactPath}`, {
      cache: 'no-store',
      headers: auth() ? { Authorization: `Bearer ${auth()}` } : {},
    });
    if (!response.ok) {
      throw new Error(`Screenshot failed (${response.status})`);
    }
    return URL.createObjectURL(await response.blob());
  },
  skipApplication: (id: string) =>
    request<import('./types').ApplicationDetail>(`/api/applications/${id}/skip`, { method: 'POST' }),
  getReviewQueue: () => request<import('./types').ApplicationReviewItem[]>('/api/review'),
  resolveReview: (id: string, body: { resolvedAnswer?: string; useSuggested?: boolean; saveToAnswerBank?: boolean }) =>
    request<import('./types').ApplicationReviewItem>(`/api/review/${id}/resolve`, {
      method: 'POST',
      body: JSON.stringify(body),
    }),
  skipReview: (id: string) =>
    request<import('./types').ApplicationReviewItem>(`/api/review/${id}/skip`, { method: 'POST' }),
  getApplicationProviders: () =>
    request<{ name: string; enabled: boolean; autoSubmitAllowed: boolean; urlHints: string[] }[]>(
      '/api/application-providers',
    ),
  getAnswers: (query = '') =>
    request<import('./types').ApplicationAnswer[]>(`/api/answers${query ? `?${query}` : ''}`),
  createAnswer: (body: unknown) =>
    request<import('./types').ApplicationAnswer>('/api/answers', { method: 'POST', body: JSON.stringify(body) }),
  updateAnswer: (id: string, body: unknown) =>
    request<import('./types').ApplicationAnswer>(`/api/answers/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteAnswer: (id: string) => request<void>(`/api/answers/${id}`, { method: 'DELETE' }),
  matchAnswer: (question: string) =>
    request<{ answerId?: string; question?: string; answer?: string; confidence: number; needsReview: boolean; status: string }>(
      '/api/answers/match',
      { method: 'POST', body: JSON.stringify({ question }) },
    ),
  getSettings: () => request<import('./types').RuntimeSettings>('/api/settings'),
  getAiUsage: () => request<import('./types').AiUsageSummary>('/api/ai/usage'),
  getDiscoveryRuns: () => request<import('./types').DiscoveryRun[]>('/api/discovery/runs'),
  getApplicationQueue: () => request<any[]>('/api/application-queue'),
  retryQueueItem: (id: string) => request<any>(`/api/application-queue/${id}/retry`, { method: 'POST' }),
  enqueueApplication: (id: string, priority?: number) =>
    request<any>(`/api/applications/${id}/queue`, { method: 'POST', body: JSON.stringify({ priority }) }),
  removeFromQueue: (id: string) => request<void>(`/api/applications/${id}/queue`, { method: 'DELETE' }),
  getApplicationEvents: (id: string) => request<any[]>(`/api/applications/${id}/events`),
  addApplicationEvent: (id: string, body: unknown) =>
    request<any>(`/api/applications/${id}/events`, { method: 'POST', body: JSON.stringify(body) }),
  getInterviewProbability: (id: string) => request<any>(`/api/applications/${id}/interview-probability`),
  tailorCv: (jobId: string) => request<any>(`/api/jobs/${jobId}/cv/tailor`, { method: 'POST' }),
  getCvVersions: (jobId: string) => request<any[]>(`/api/jobs/${jobId}/cv/versions`),
  approveCvVersion: (id: string) => request<any>(`/api/cv-versions/${id}/approve`, { method: 'POST' }),
  rejectCvVersion: (id: string) => request<any>(`/api/cv-versions/${id}/reject`, { method: 'POST' }),
  generateCoverLetter: (jobId: string) =>
    request<any>(`/api/jobs/${jobId}/cover-letter/generate`, { method: 'POST' }),
  getCoverLetters: (jobId: string) => request<any[]>(`/api/jobs/${jobId}/cover-letters`),
  approveCoverLetter: (id: string) => request<any>(`/api/cover-letters/${id}/approve`, { method: 'POST' }),
  rejectCoverLetter: (id: string) => request<any>(`/api/cover-letters/${id}/reject`, { method: 'POST' }),
  updateCoverLetter: (id: string, content: string) =>
    request<any>(`/api/cover-letters/${id}`, { method: 'PUT', body: JSON.stringify({ content }) }),
  parseCv: (id: string) => request<any[]>(`/api/cvs/${id}/parse`, { method: 'POST' }),
  getCandidateFacts: () => request<any[]>('/api/candidate-facts'),
  verifyFact: (id: string, verification: string) =>
    request<any>(`/api/candidate-facts/${id}/verification`, {
      method: 'POST',
      body: JSON.stringify({ verification }),
    }),
  getAnalyticsFunnel: () => request<any>('/api/analytics/funnel'),
  getAnalyticsRoles: () => request<any[]>('/api/analytics/roles'),
  getAnalyticsSources: () => request<any[]>('/api/analytics/sources'),
  getAnalyticsScores: () => request<any[]>('/api/analytics/scores'),
  getAnalyticsCvs: () => request<any[]>('/api/analytics/cvs'),
  getAnalyticsStrategy: () => request<any[]>('/api/analytics/strategy'),
  getToday: () => request<any>('/api/agent/today'),
  runDailyAgent: () => request<any>('/api/agent/run', { method: 'POST' }),
  getPersonalToday: () => request<import('./types').PersonalTodayDashboard>('/api/agent/personal/today'),
  runPersonalDaily: () => request<import('./types').PersonalDailyRun>('/api/agent/personal/run', { method: 'POST' }),
  getDailyAgentRuns: () => request<any[]>('/api/agent/runs'),
  getActions: (date?: string) => request<any[]>(`/api/actions${date ? `?date=${date}` : ''}`),
  completeAction: (id: string) => request<any>(`/api/actions/${id}/complete`, { method: 'POST' }),
  dismissAction: (id: string) => request<any>(`/api/actions/${id}/dismiss`, { method: 'POST' }),
  getSearchProfiles: () => request<any[]>('/api/search-profiles'),
  createSearchProfile: (body: unknown) => request<any>('/api/search-profiles', { method: 'POST', body: JSON.stringify(body) }),
  updateSearchProfile: (id: string, body: unknown) => request<any>(`/api/search-profiles/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteSearchProfile: (id: string) => request<void>(`/api/search-profiles/${id}`, { method: 'DELETE' }),
  runSearchProfile: (id: string) => request<any>(`/api/search-profiles/${id}/run`, { method: 'POST' }),
  duplicateSearchProfile: (id: string) => request<any>(`/api/search-profiles/${id}/duplicate`, { method: 'POST' }),
  getTargetCompanies: () => request<any[]>('/api/target-companies'),
  createTargetCompany: (body: unknown) => request<any>('/api/target-companies', { method: 'POST', body: JSON.stringify(body) }),
  updateTargetCompany: (id: string, body: unknown) => request<any>(`/api/target-companies/${id}`, { method: 'PUT', body: JSON.stringify(body) }),
  deleteTargetCompany: (id: string) => request<void>(`/api/target-companies/${id}`, { method: 'DELETE' }),
  getResponses: () => request<any[]>('/api/responses'),
  importResponse: (body: unknown) => request<any>('/api/responses/import', { method: 'POST', body: JSON.stringify(body) }),
  confirmResponse: (id: string) => request<any>(`/api/responses/${id}/confirm`, { method: 'POST' }),
  ignoreResponse: (id: string) => request<void>(`/api/responses/${id}/ignore`, { method: 'POST' }),
  matchResponse: (id: string, applicationId: string) => request<void>(`/api/responses/${id}/match`, { method: 'POST', body: JSON.stringify({ applicationId }) }),
  getMatchingOptimization: () => request<any[]>('/api/matching/optimization'),
  approveMatchingSuggestion: (id: string) => request<any>(`/api/matching/optimization/${id}/approve`, { method: 'POST' }),
  rejectMatchingSuggestion: (id: string) => request<void>(`/api/matching/optimization/${id}/reject`, { method: 'POST' }),
  backtestMatchingSuggestion: (id: string) => request<any>(`/api/matching/optimization/${id}/backtest`, { method: 'POST' }),
  getMatchingConfigurations: () => request<any[]>('/api/matching/configurations'),
  activateMatchingConfiguration: (id: string) => request<void>(`/api/matching/configurations/${id}/activate`, { method: 'POST' }),
  getNotifications: () => request<any[]>('/api/notifications'),
  markNotificationRead: (id: string) => request<void>(`/api/notifications/${id}/read`, { method: 'POST' }),
  getSourceHealth: () => request<any[]>('/api/source-health'),
  getMailbox: () => request<any[]>('/api/mailbox'),
  getMailboxProviders: () => request<any[]>('/api/mailbox/providers'),
  connectMockMailbox: () => request<any>('/api/mailbox/mock/connect', { method: 'POST' }),
  disconnectMailbox: (id: string) => request<void>(`/api/mailbox/${id}`, { method: 'DELETE' }),
  syncMailbox: (connectionId?: string) => request<number>(`/api/mailbox/sync${connectionId ? `?connectionId=${connectionId}` : ''}`, { method: 'POST' }),
  getOperations: () => request<any>('/api/operations'),
  getOperationalAlerts: () => request<any[]>('/api/operations/alerts'),
  getReleaseReadiness: () => request<any>('/api/operations/release-readiness'),
  getVersion: () => request<any>('/api/version'),
  getUsers: () => request<any[]>('/api/users'),
};

export { API_BASE };
