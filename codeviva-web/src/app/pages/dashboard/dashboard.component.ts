import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardSummary } from '../../models/submission.model';
import { SubmissionsService } from '../../services/submissions.service';

@Component({
  selector: 'app-dashboard',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <div class="cv-page-enter">
      <div class="d-flex justify-content-between align-items-center mb-4 flex-wrap gap-2">
        <div>
          <h1 class="h3 fw-bold mb-1">Dashboard</h1>
          <p class="text-secondary small mb-0">Live summary from recorded CodeViva submissions.</p>
        </div>
        <a routerLink="/submit" class="btn btn-cv-primary">+ New Submission</a>
      </div>

      @if (loading) {
        <div class="cv-card p-5 text-center" role="status" aria-live="polite">
          <div class="spinner-border" style="color: var(--cv-indigo);" aria-hidden="true"></div>
          <p class="text-secondary mt-3 mb-0">Loading dashboard...</p>
        </div>
      } @else if (errorMessage) {
        <div class="cv-card p-4">
          <div class="alert alert-danger mb-3" role="alert">{{ errorMessage }}</div>
          <button type="button" class="btn btn-outline-secondary" (click)="loadDashboard()">Retry</button>
        </div>
      } @else if (data) {
        <!-- Summary Cards -->
        <div class="row g-3 mb-4">
          <div class="col-6 col-md-4 col-lg">
            <div class="cv-card cv-card-hover p-3 h-100">
              <div class="text-secondary small fw-semibold">Total Submissions</div>
              <div class="display-6 fw-bold cv-mono mt-1">{{ data.totalSubmissions }}</div>
            </div>
          </div>
          <div class="col-6 col-md-4 col-lg">
            <div class="cv-card cv-card-hover p-3 h-100">
              <div class="text-secondary small fw-semibold">PASS</div>
              <div class="display-6 fw-bold cv-mono mt-1 text-success">{{ data.passCount }}</div>
            </div>
          </div>
          <div class="col-6 col-md-4 col-lg">
            <div class="cv-card cv-card-hover p-3 h-100">
              <div class="text-secondary small fw-semibold">REVIEW</div>
              <div class="display-6 fw-bold cv-mono mt-1 text-warning">{{ data.reviewCount }}</div>
            </div>
          </div>
          <div class="col-6 col-md-6 col-lg">
            <div class="cv-card cv-card-hover p-3 h-100">
              <div class="text-secondary small fw-semibold">BLOCK</div>
              <div class="display-6 fw-bold cv-mono mt-1 text-danger">{{ data.blockCount }}</div>
            </div>
          </div>
          <div class="col-12 col-md-6 col-lg">
            <div class="cv-card cv-card-hover p-3 h-100">
              <div class="text-secondary small fw-semibold">Average Score</div>
              <div class="display-6 fw-bold cv-mono mt-1">
                {{ data.averageScore !== null ? data.averageScore + ' / 10' : '—' }}
              </div>
            </div>
          </div>
        </div>

        @if (data.totalSubmissions === 0) {
          <div class="cv-hero-banner p-5 text-center">
            <h2 class="h4 fw-bold mb-2">No submissions recorded yet</h2>
            <p class="mb-4 mx-auto" style="color: #cbd5e1; max-width: 28rem;">
              Submit a C# snippet to see real decision counts and risk categories here.
            </p>
            <a routerLink="/submit" class="btn btn-cv-primary px-4">Start Your First Viva &rarr;</a>
          </div>
        } @else {
          <div class="row g-4">
            <!-- CSS/Bootstrap Result Breakdown Chart -->
            <div class="col-12 col-lg-6">
              <section class="cv-card cv-card-hover h-100" aria-label="Decision breakdown chart">
                <div class="cv-card-header px-4 py-3">
                  <h2 class="h6 fw-bold mb-0">Decision Breakdown</h2>
                </div>
                <div class="p-4 d-flex flex-column gap-3">
                  @for (bar of decisionBars(); track bar.label) {
                    <div>
                      <div class="d-flex justify-content-between small fw-semibold mb-1">
                        <span>{{ bar.label }}</span>
                        <span class="cv-mono">{{ bar.count }} ({{ bar.percent }}%)</span>
                      </div>
                      <div class="progress" style="height: 14px; background-color: #e2e8f0;">
                        <div
                          class="progress-bar"
                          role="progressbar"
                          [style.width.%]="bar.percent"
                          [style.background-color]="bar.color"
                          [attr.aria-valuenow]="bar.count"
                          aria-valuemin="0"
                          [attr.aria-valuemax]="data.totalSubmissions"
                        ></div>
                      </div>
                    </div>
                  }
                </div>
              </section>
            </div>

            <!-- Most Common Risk Categories Chart -->
            <div class="col-12 col-lg-6">
              <section class="cv-card cv-card-hover h-100" aria-label="Most common risk categories">
                <div class="cv-card-header px-4 py-3">
                  <h2 class="h6 fw-bold mb-0">Most Common Risk Categories</h2>
                </div>
                <div class="p-4">
                  @if (data.topRiskCategories.length === 0) {
                    <p class="text-secondary small mb-0">No risks have been detected across submissions yet.</p>
                  } @else {
                    <div class="d-flex flex-column gap-3">
                      @for (cat of data.topRiskCategories; track cat.category) {
                        <div>
                          <div class="d-flex justify-content-between small fw-semibold mb-1">
                            <span>{{ cat.category }}</span>
                            <span class="cv-mono">{{ cat.count }}</span>
                          </div>
                          <div class="progress" style="height: 12px; background-color: #e2e8f0;">
                            <div
                              class="progress-bar"
                              role="progressbar"
                              style="background: var(--cv-gradient);"
                              [style.width.%]="riskPercent(cat.count)"
                              [attr.aria-valuenow]="cat.count"
                              aria-valuemin="0"
                              [attr.aria-valuemax]="maxRiskCount()"
                            ></div>
                          </div>
                        </div>
                      }
                    </div>
                  }
                </div>
              </section>
            </div>
          </div>
        }
      }
    </div>
  `
})
export class DashboardComponent implements OnInit {
  private readonly api = inject(SubmissionsService);

  data: DashboardSummary | null = null;
  loading = true;
  errorMessage = '';

  ngOnInit(): void {
    this.loadDashboard();
  }

  loadDashboard(): void {
    this.loading = true;
    this.errorMessage = '';

    this.api.getDashboard().subscribe({
      next: (summary) => {
        this.data = summary;
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.errorMessage = err?.status === 0
          ? 'Could not reach the CodeViva API. Make sure the backend is running.'
          : 'Could not load dashboard metrics right now.';
      }
    });
  }

  decisionBars(): Array<{ label: string; count: number; percent: number; color: string }> {
    if (!this.data) return [];
    const total = Math.max(1, this.data.totalSubmissions);
    return [
      {
        label: 'PASS',
        count: this.data.passCount,
        percent: Math.round((this.data.passCount / total) * 100),
        color: '#15803d'
      },
      {
        label: 'REVIEW',
        count: this.data.reviewCount,
        percent: Math.round((this.data.reviewCount / total) * 100),
        color: '#b45309'
      },
      {
        label: 'BLOCK',
        count: this.data.blockCount,
        percent: Math.round((this.data.blockCount / total) * 100),
        color: '#b91c1c'
      }
    ];
  }

  maxRiskCount(): number {
    if (!this.data || this.data.topRiskCategories.length === 0) return 1;
    return Math.max(1, ...this.data.topRiskCategories.map((c) => c.count));
  }

  riskPercent(count: number): number {
    return Math.round((count / this.maxRiskCount()) * 100);
  }
}

