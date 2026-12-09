import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { DashboardSummary, SubmissionDetail, SubmissionSummary } from '../models/submission.model';

const REVIEWER_CODE_KEY = 'codeviva_reviewer_code';

@Injectable({ providedIn: 'root' })
export class SubmissionsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiUrl;

  getDashboard(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>(`${this.baseUrl}/dashboard`);
  }

  getAll(): Observable<SubmissionSummary[]> {
    return this.http.get<SubmissionSummary[]>(this.baseUrl);
  }

  getById(id: number): Observable<SubmissionDetail> {
    return this.http.get<SubmissionDetail>(`${this.baseUrl}/${id}`);
  }

  create(title: string, code: string): Observable<SubmissionDetail> {
    return this.http.post<SubmissionDetail>(this.baseUrl, { title, code });
  }

  submitAnswers(id: number, answers: string[], timedOut = false): Observable<SubmissionDetail> {
    return this.http.post<SubmissionDetail>(`${this.baseUrl}/${id}/answers`, { answers, timedOut });
  }

  verifyReviewerCode(code: string): Observable<{ valid: boolean }> {
    return this.http.post<{ valid: boolean }>(`${this.baseUrl}/verify-reviewer`, { code });
  }

  overrideResult(id: number, newResult: string, reason: string, reviewerCode: string): Observable<SubmissionDetail> {
    const headers = new HttpHeaders({ 'X-Reviewer-Code': reviewerCode });
    return this.http.post<SubmissionDetail>(
      `${this.baseUrl}/${id}/override`,
      { newResult, reason },
      { headers }
    );
  }

  getReviewerCode(): string {
    return sessionStorage.getItem(REVIEWER_CODE_KEY) ?? '';
  }

  setReviewerCode(code: string): void {
    sessionStorage.setItem(REVIEWER_CODE_KEY, code);
  }

  clearReviewerCode(): void {
    sessionStorage.removeItem(REVIEWER_CODE_KEY);
  }
}
