import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SubmissionSummary } from '../../models/submission.model';
import { SubmissionsService } from '../../services/submissions.service';

@Component({
  selector: 'app-history',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="cv-page-enter">
      <div class="d-flex justify-content-between align-items-center mb-4 flex-wrap gap-2">
        <div>
          <h1 class="h3 fw-bold mb-1">Submission History</h1>
          <p class="text-secondary small mb-0">
            @if (!loading && !errorMessage) {
              {{ submissions.length }} recorded submission{{ submissions.length === 1 ? '' : 's' }}
            } @else {
              Review past code submissions, viva scores, and outcomes.
            }
          </p>
        </div>
        <a routerLink="/submit" class="btn btn-cv-primary">+ New Submission</a>
      </div>

      @if (loading) {
        <div class="cv-card p-5 text-center" role="status" aria-live="polite">
          <div class="spinner-border" style="color: var(--cv-indigo);" aria-hidden="true"></div>
          <p class="text-secondary mt-3 mb-0">Loading submission history...</p>
        </div>
      } @else if (errorMessage) {
        <div class="cv-card p-4">
          <div class="alert alert-danger mb-3" role="alert">{{ errorMessage }}</div>
          <button type="button" class="btn btn-outline-secondary" (click)="loadSubmissions()">
            Retry
          </button>
        </div>
      } @else if (submissions.length === 0) {
        <div class="cv-hero-banner p-5 text-center">
          <div class="cv-mono small text-uppercase mb-2" style="color: #a5b4fc; letter-spacing: 0.08em;">
            Ready When You Are
          </div>
          <h2 class="h4 fw-bold mb-2">No submissions yet</h2>
          <p class="mb-4 mx-auto" style="color: #cbd5e1; max-width: 30rem;">
            Paste a C# snippet or load one of the built-in samples to run your first risk scan and 3-question viva.
          </p>
          <a routerLink="/submit" class="btn btn-cv-primary btn-lg px-4">Start Your First Viva &rarr;</a>
        </div>
      } @else {
        <div class="cv-card cv-card-hover overflow-hidden">
          <div class="table-responsive">
            <table class="table table-hover align-middle mb-0">
              <thead class="table-light">
                <tr>
                  <th scope="col" class="ps-4">#</th>
                  <th scope="col">Title</th>
                  <th scope="col">Score</th>
                  <th scope="col">Result</th>
                  <th scope="col" class="d-none d-md-table-cell">Submitted</th>
                  <th scope="col" class="text-end pe-4">Action</th>
                </tr>
              </thead>
              <tbody>
                @for (item of submissions; track item.id) {
                  <tr>
                    <td class="ps-4 text-secondary cv-mono">#{{ item.id }}</td>
                    <td class="fw-semibold">
                      <div>{{ item.title }}</div>
                      @if (item.originalResult) {
                        <div class="text-secondary small fw-normal">
                          Overridden from <strong>{{ item.originalResult }}</strong>: "{{ item.overrideReason }}"
                          @if (item.overriddenAt) {
                            ({{ item.overriddenAt | date:'short' }})
                          }
                        </div>
                      }
                    </td>
                    <td class="cv-mono fw-semibold">
                      {{ item.score !== null ? item.score + ' / 10' : '—' }}
                    </td>
                    <td>
                      <span class="badge rounded-pill px-3 py-1" [ngClass]="badgeClass(item.result)">
                        {{ item.result }}
                      </span>
                    </td>
                    <td class="text-secondary small d-none d-md-table-cell">
                      {{ item.createdAt | date:'medium' }}
                    </td>
                    <td class="text-end pe-4">
                      <a
                        [routerLink]="['/viva', item.id]"
                        class="btn btn-outline-secondary btn-sm fw-semibold text-nowrap"
                      >
                        Open Viva &rarr;
                      </a>
                    </td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </div>
      }
    </div>
  `
})
export class HistoryComponent implements OnInit {
  private readonly api = inject(SubmissionsService);

  submissions: SubmissionSummary[] = [];
  loading = true;
  errorMessage = '';

  ngOnInit(): void {
    this.loadSubmissions();
  }

  loadSubmissions(): void {
    this.loading = true;
    this.errorMessage = '';

    this.api.getAll().subscribe({
      next: (items) => {
        this.submissions = items;
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.errorMessage = err?.status === 0
          ? 'Could not reach the CodeViva API. Make sure the backend is running.'
          : 'Could not load submission history right now. Please try again.';
      }
    });
  }

  badgeClass(result: string): string {
    switch (result) {
      case 'PASS':
        return 'cv-badge-pass';
      case 'REVIEW':
        return 'cv-badge-review';
      case 'BLOCK':
        return 'cv-badge-block';
      case 'ERROR':
        return 'cv-badge-error';
      default:
        return 'cv-badge-pending';
    }
  }
}
