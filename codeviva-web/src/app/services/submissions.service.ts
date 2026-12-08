import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { SubmissionDetail, SubmissionSummary } from '../models/submission.model';

@Injectable({ providedIn: 'root' })
export class SubmissionsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = environment.apiUrl;

  getAll(): Observable<SubmissionSummary[]> {
    return this.http.get<SubmissionSummary[]>(this.baseUrl);
  }

  getById(id: number): Observable<SubmissionDetail> {
    return this.http.get<SubmissionDetail>(`${this.baseUrl}/${id}`);
  }

  create(title: string, code: string): Observable<SubmissionDetail> {
    return this.http.post<SubmissionDetail>(this.baseUrl, { title, code });
  }

  submitAnswers(id: number, answers: string[]): Observable<SubmissionDetail> {
    return this.http.post<SubmissionDetail>(`${this.baseUrl}/${id}/answers`, { answers });
  }
}
