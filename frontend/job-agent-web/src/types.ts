export type WorkMode = 'Remote' | 'Hybrid' | 'OnSite' | 'Unknown';
export type MatchDecision = 'Skip' | 'Review' | 'Apply';
export type ApplicationStatus =
  | 'Discovered'
  | 'Analyzed'
  | 'Qualified'
  | 'NeedsReview'
  | 'Applying'
  | 'Applied'
  | 'Failed'
  | 'Skipped'
  | 'Rejected'
  | 'Interview'
  | 'Offer'
  | 'ReadyForSubmit';
export type ProficiencyLevel = 'Beginner' | 'Intermediate' | 'Advanced' | 'Expert';
export type AnswerCategory =
  | 'Personal'
  | 'Experience'
  | 'Technical'
  | 'Salary'
  | 'Availability'
  | 'WorkAuthorization'
  | 'Education'
  | 'Management'
  | 'Other';
export type AiAnalysisStatus = 'Pending' | 'Succeeded' | 'Failed' | 'Skipped';

export interface CandidateSkill {
  skillId: string;
  skillName: string;
  yearsOfExperience: number;
  proficiencyLevel: ProficiencyLevel;
  isCore: boolean;
}

export interface CandidateProfile {
  id: string;
  fullName: string;
  currentTitle: string;
  yearsOfExperience: number;
  preferredWorkMode: WorkMode;
  preferredLocations: string[];
  minimumSalary?: number | null;
  currency?: string | null;
  createdAt: string;
  updatedAt: string;
  skills: CandidateSkill[];
}

export interface Skill {
  id: string;
  name: string;
}

export interface CvItem {
  id: string;
  candidateProfileId: string;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  isPrimary: boolean;
  uploadedAt: string;
}

export interface JobListItem {
  id: string;
  title: string;
  company: string;
  location?: string | null;
  workMode: WorkMode;
  source: string;
  matchScore?: number | null;
  deterministicScore?: number | null;
  aiFitScore?: number | null;
  decision?: MatchDecision | null;
  status?: ApplicationStatus | null;
  hasAiAnalysis: boolean;
  discoveredAt: string;
}

export interface JobMatch {
  id: string;
  jobId: string;
  score: number;
  deterministicScore: number;
  aiFitScore?: number | null;
  aiConfidence?: number | null;
  decision: MatchDecision;
  explanation: string;
  matchingSkills: string[];
  missingSkills: string[];
  isBlocked: boolean;
  blockReason?: string | null;
  isManualOverride: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface JobAiAnalysis {
  id: string;
  jobId: string;
  provider: string;
  model: string;
  fitScore: number;
  recommendation: MatchDecision;
  summary: string;
  strongMatches: string[];
  missingSkills: string[];
  blockers: string[];
  risks: string[];
  seniorityFit: string;
  locationFit: string;
  salaryFit: string;
  confidence: number;
  promptTokens?: number | null;
  completionTokens?: number | null;
  totalTokens?: number | null;
  estimatedCost?: number | null;
  durationMs: number;
  status: AiAnalysisStatus;
  errorMessage?: string | null;
  createdAt: string;
}

export interface ApplicationItem {
  id: string;
  jobId: string;
  status: ApplicationStatus;
  createdAt: string;
  updatedAt: string;
  provider?: string | null;
  selectedCvId?: string | null;
  readyForSubmitAt?: string | null;
  appliedAt?: string | null;
  failureCode?: string | null;
  failureMessage?: string | null;
}

export interface ApplicationReviewItem {
  id: string;
  applicationId: string;
  jobId: string;
  questionText: string;
  normalizedQuestion: string;
  fieldType?: string | null;
  suggestedAnswer?: string | null;
  matchConfidence?: number | null;
  reason: string;
  status: string;
  resolvedAnswer?: string | null;
  screenshotUrl?: string | null;
  createdAt: string;
  resolvedAt?: string | null;
  jobTitle?: string | null;
  company?: string | null;
}

export interface ApplicationAutomationRun {
  id: string;
  applicationId: string;
  provider: string;
  startedAt: string;
  completedAt?: string | null;
  status: string;
  dryRun: boolean;
  stepsCompleted: number;
  failureCode?: string | null;
  failureMessage?: string | null;
  finalUrl?: string | null;
  screenshotUrl?: string | null;
  createdAt: string;
}

export interface ApplicationDetail extends ApplicationItem {
  selectedCvFileName?: string | null;
  lastScreenshotUrl?: string | null;
  jobTitle: string;
  company: string;
  source: string;
  applicationUrl?: string | null;
  matchScore?: number | null;
  deterministicScore?: number | null;
  aiFitScore?: number | null;
  decision?: MatchDecision | null;
  filledFields?: Record<string, string> | null;
  reviewItems: ApplicationReviewItem[];
  runs: ApplicationAutomationRun[];
  canSubmit: boolean;
  validationErrors: string[];
  validationWarnings: string[];
}

export interface ApplicationAutomationResult {
  applicationId: string;
  outcome: string;
  provider: string;
  failureCode?: string | null;
  failureMessage?: string | null;
  finalUrl?: string | null;
  screenshotUrl?: string | null;
  steps: { action: string; fieldName?: string; result: string; message?: string; durationMs: number }[];
  reviewIssues: { questionText: string; reason: string; suggestedAnswer?: string; matchConfidence?: number }[];
  filledFields: Record<string, string>;
}

export interface JobDetail {
  id: string;
  externalId: string;
  source: string;
  title: string;
  company: string;
  location?: string | null;
  workMode: WorkMode;
  description: string;
  applicationUrl?: string | null;
  salaryMin?: number | null;
  salaryMax?: number | null;
  currency?: string | null;
  postedAt?: string | null;
  discoveredAt: string;
  match?: JobMatch | null;
  application?: ApplicationItem | null;
  aiAnalysis?: JobAiAnalysis | null;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface DashboardMetrics {
  jobsFound: number;
  qualified: number;
  apply: number;
  needReview: number;
  skipped: number;
  jobsDiscoveredToday: number;
  jobsDiscoveredThisWeek: number;
  aiAnalyzed: number;
  aiFailures: number;
  averageFinalScore?: number | null;
  aiAnalysesToday?: number;
  tokensToday?: number;
  estimatedCostToday?: number | null;
  totalDiscovered?: number;
  relevantJobs?: number;
  irrelevantJobs?: number;
}

export interface DiscoverSummary {
  found: number;
  newJobs: number;
  duplicates: number;
  apply: number;
  review: number;
  skip: number;
  relevant?: number;
  irrelevant?: number;
  aiAnalyzed: number;
  providers?: Record<string, { found: number; newJobs: number; duplicates: number; failed: boolean; errorMessage?: string }>;
  discoveryRunId?: string;
}

export interface ApplicationAnswer {
  id: string;
  question: string;
  answer: string;
  category: AnswerCategory;
  isVerified: boolean;
  createdAt: string;
  updatedAt: string;
}

export interface RuntimeSettings {
  jobDiscovery: {
    enabled: boolean;
    cron: string;
    keywords?: string | null;
    maxResults: number;
  };
  ai: {
    enabled: boolean;
    provider: string;
    model: string;
    minimumDeterministicScore: number;
    maxJobsPerDiscoveryRun: number;
    maxDailyAnalyses: number;
    apiKeyConfigured: boolean;
  };
  matching: {
    applyThreshold: number;
    reviewThreshold: number;
    deterministicWeight: number;
    aiWeight: number;
  };
  jobSources: {
    mockEnabled: boolean;
    remotiveEnabled: boolean;
  };
  applicationAutomation: {
    enabled: boolean;
    dryRunByDefault: boolean;
    autoSubmitEnabled: boolean;
    backgroundExecutionEnabled: boolean;
    answerConfidenceThreshold: number;
    screenshotEnabled: boolean;
    maxConcurrentApplications: number;
  };
}

export interface AiUsageSummary {
  analysesToday: number;
  analysesTotal: number;
  tokensToday: number;
  tokensTotal: number;
  estimatedCostToday?: number | null;
  estimatedCostTotal?: number | null;
  failuresToday: number;
  failuresTotal: number;
}

export interface DiscoveryRun {
  id: string;
  startedAt: string;
  completedAt?: string | null;
  status: string;
  triggeredBy: string;
  providersAttempted: number;
  jobsFound: number;
  newJobs: number;
  duplicates: number;
  aiAnalyzed: number;
  applyCount: number;
  reviewCount: number;
  skipCount: number;
  errorSummary?: string | null;
  duplicatesPreRelevance?: number;
  apiCalls?: number;
  queriesExecuted?: number;
  dotNetEvidence?: number;
  geoEligible?: number;
  relevantCount?: number;
  providers?: DiscoveryProviderFunnel[];
  queries?: DiscoveryQueryFunnel[];
}

export interface DiscoveryProviderFunnel {
  providerName: string;
  sourceKind: string;
  found: number;
  newJobs: number;
  duplicates: number;
  duplicatesPreRelevance: number;
  dotNetEvidence: number;
  geoEligible: number;
  relevant: number;
  aiCandidates: number;
  apiCalls: number;
  queriesExecuted: number;
  durationMs: number;
  failed: boolean;
  errorMessage?: string | null;
}

export interface DiscoveryQueryFunnel {
  providerName: string;
  family: string;
  term: string;
  geoLabel: string;
  profileName?: string | null;
  fetched: number;
  uniqueNew: number;
  dotNetEvidence: number;
  geoEligible: number;
  relevant: number;
  apiCalls: number;
  durationMs: number;
  failed: boolean;
  errorMessage?: string | null;
}

export interface PersonalReadinessItem {
  key: string;
  label: string;
  ready: boolean;
  detail?: string | null;
}

export interface PersonalTodayJob {
  jobId: string;
  title: string;
  company: string;
  source: string;
  score: number;
  decision: MatchDecision;
  dryRunStatus: string;
  applicationId?: string | null;
  canSubmit: boolean;
  applicationUrl?: string | null;
}

export interface PersonalDailyRun {
  id: string;
  startedAt: string;
  completedAt?: string | null;
  status: string;
  jobsDiscovered: number;
  newJobs: number;
  qualifiedJobs: number;
  dryRunsAttempted: number;
  dryRunsReady: number;
  actionsCreated: number;
  summary?: string | null;
}

export interface PersonalTodayDashboard {
  latestRun?: PersonalDailyRun | null;
  readiness: PersonalReadinessItem[];
  isReadyToApply: boolean;
  topJobs: PersonalTodayJob[];
  actions: Array<{
    id: string;
    title: string;
    reason: string;
    jobId?: string | null;
    applicationId?: string | null;
    type: string;
    priority: number;
  }>;
  catalog?: {
    discovered: number;
    relevant: number;
    irrelevant: number;
    apply: number;
    review: number;
  } | null;
  summary: string;
}
