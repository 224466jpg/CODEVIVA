export interface RiskItem {
  line: number;
  severity: 'Low' | 'Medium' | 'High' | string;
  category?: string;
  explanation: string;
}

export interface QuestionItem {
  question: string;
  answer: string | null;
  score: number | null;
  reason: string | null;
}

export interface SubmissionSummary {
  id: number;
  title: string;
  score: number | null;
  result: string;
  originalResult?: string | null;
  overrideReason?: string | null;
  overriddenAt?: string | null;
  createdAt: string;
}

export interface SubmissionDetail {
  id: number;
  title: string;
  code: string;
  risks: RiskItem[];
  questions: QuestionItem[];
  score: number | null;
  result: string;
  errorMessage: string | null;
  originalResult?: string | null;
  overrideReason?: string | null;
  overriddenAt?: string | null;
  createdAt: string;
  timeLimitSeconds: number;
  vivaExpiresAt: string;
}

export interface RiskCategoryCount {
  category: string;
  count: number;
}

export interface DashboardSummary {
  totalSubmissions: number;
  passCount: number;
  reviewCount: number;
  blockCount: number;
  averageScore: number | null;
  topRiskCategories: RiskCategoryCount[];
}
