export interface RiskItem {
  line: number;
  severity: 'Low' | 'Medium' | 'High' | string;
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
  createdAt: string;
}

