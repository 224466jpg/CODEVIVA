import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { StepIndicatorComponent } from '../../components/step-indicator.component';
import { RiskItem, SubmissionDetail } from '../../models/submission.model';
import { SubmissionsService } from '../../services/submissions.service';

@Component({
  selector: 'app-viva',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink, StepIndicatorComponent],
  template: `
    <div class="cv-page-enter">
      @if (loading) {
        <div class="cv-card p-5 text-center" role="status" aria-live="polite">
          <div class="spinner-border" style="color: var(--cv-indigo);" aria-hidden="true"></div>
          <p class="text-secondary mt-3 mb-0">Loading submission and viva questions...</p>
        </div>
      } @else if (loadError) {
        <div class="cv-card p-4">
          <div class="alert alert-danger mb-3" role="alert">{{ loadError }}</div>
          <a routerLink="/submit" class="btn btn-cv-primary">Back to Submit</a>
        </div>
      } @else if (submission) {
        <app-step-indicator [currentStep]="hasScores() ? 3 : 2"></app-step-indicator>

        <div class="d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-2 mb-4">
          <div>
            <h1 class="h3 fw-bold mb-1">{{ submission.title }}</h1>
            <div class="text-secondary small">
              Submission #{{ submission.id }} &middot; {{ submission.createdAt | date:'medium' }}
            </div>
          </div>
          <div class="d-flex align-items-center gap-2">
            <span class="badge rounded-pill px-3 py-2 fs-6" [ngClass]="resultBadgeClass(submission.result)">
              {{ submission.result }}
            </span>
          </div>
        </div>

        @if (submission.errorMessage || submitError) {
          <div class="alert alert-danger mb-4" role="alert">
            <strong>Error:</strong> {{ submitError || submission.errorMessage }}
          </div>
        }

        <div class="row g-4">
          <!-- Left column: Dark IDE-style Code Inspector with highlighted risky lines -->
          <div class="col-12 col-lg-6">
            <div class="cv-ide-shell h-100 d-flex flex-column">
              <div class="cv-ide-topbar">
                <div class="d-flex align-items-center gap-2">
                  <span class="cv-dot" style="background-color: #ef4444;" aria-hidden="true"></span>
                  <span class="cv-dot" style="background-color: #f59e0b;" aria-hidden="true"></span>
                  <span class="cv-dot" style="background-color: #22c55e;" aria-hidden="true"></span>
                  <span class="cv-mono small ms-2 text-white fw-semibold">Submission.cs</span>
                </div>
                <span class="cv-mono small" style="color: #94a3b8;">
                  {{ codeLines.length }} lines
                  @if (submission.risks.length > 0) {
                    &middot; {{ submission.risks.length }} risk{{ submission.risks.length === 1 ? '' : 's' }}
                  }
                </span>
              </div>

              <div class="cv-code-viewer cv-mono small flex-grow-1">
                @for (line of codeLines; track $index) {
                  @let lineNum = $index + 1;
                  @let lineRisk = topRiskForLine(lineNum);
                  <div
                    [id]="'code-line-' + lineNum"
                    class="cv-code-line d-flex align-items-start px-3 py-1"
                    [ngClass]="lineHighlightClass(lineRisk)"
                    [class.cv-line-spotlight]="spotlightLine === lineNum"
                  >
                    <span class="cv-line-num">{{ lineNum }}</span>
                    <pre class="mb-0 flex-grow-1 cv-mono">{{ line || ' ' }}</pre>
                    @if (lineRisk) {
                      <span class="badge ms-3 flex-shrink-0" [ngClass]="severityBadgeClass(lineRisk.severity)">
                        {{ lineRisk.severity }}
                      </span>
                    }
                  </div>
                }
              </div>
            </div>
          </div>

          <!-- Right column: Verdict with Score Ring & Confetti, Risks, and Viva Questions -->
          <div class="col-12 col-lg-6 d-flex flex-column gap-4">
            @if (hasScores() && submission.score !== null) {
              <section
                aria-label="Final result"
                class="cv-verdict-card p-4"
                [ngClass]="verdictCardClass(submission.result)"
              >
                @if (submission.result === 'PASS') {
                  <div class="cv-confetti-container" aria-hidden="true">
                    @for (piece of confettiPieces; track piece) {
                      <span class="cv-confetti"></span>
                    }
                  </div>
                }

                <div class="d-flex align-items-center justify-content-between flex-wrap gap-3">
                  <div class="d-flex align-items-center gap-3">
                    <!-- Animated SVG Score Ring -->
                    <div class="cv-score-ring-wrap" aria-label="Average score ring">
                      <svg class="cv-score-ring" viewBox="0 0 100 100">
                        <circle class="cv-score-ring-track" cx="50" cy="50" r="44"></circle>
                        <circle
                          class="cv-score-ring-progress"
                          cx="50"
                          cy="50"
                          r="44"
                          [attr.stroke]="ringStrokeColor(submission.result)"
                          [attr.stroke-dasharray]="ringCircumference"
                          [attr.stroke-dashoffset]="ringOffset(submission.score)"
                        ></circle>
                      </svg>
                      <div class="cv-score-ring-label cv-mono">
                        <span class="fs-4 fw-bold lh-1">{{ submission.score }}</span>
                        <span style="font-size: 0.7rem; color: #94a3b8;">/ 10</span>
                      </div>
                    </div>

                    <div>
                      <div class="small text-uppercase fw-semibold mb-1" style="color: #94a3b8; letter-spacing: 0.06em;">
                        Final Viva Verdict
                      </div>
                      <span class="badge rounded-pill px-4 py-2 fs-5" [ngClass]="resultBadgeClass(submission.result)">
                        {{ submission.result }}
                      </span>
                    </div>
                  </div>
                </div>

                <p class="small mt-3 mb-0" style="color: #e2e8f0;">
                  @if (submission.result === 'BLOCK') {
                    Blocked because at least one high-severity risk was detected in this code.
                  } @else if (submission.result === 'PASS') {
                    Passed with an average score of 7 or higher and no high-severity risks.
                  } @else if (submission.result === 'REVIEW') {
                    Marked for review because the average score is below 7.
                  }
                </p>
              </section>
            }

            <!-- Risks card -->
            <section aria-label="Detected risks" class="cv-card cv-card-hover">
              <div class="cv-card-header px-4 py-3 d-flex justify-content-between align-items-center">
                <h2 class="h6 fw-bold mb-0">Risks Found</h2>
                <span class="badge rounded-pill bg-light text-dark border cv-mono">{{ submission.risks.length }}</span>
              </div>
              <div class="p-4">
                @if (submission.risks.length === 0) {
                  <div class="p-3 rounded-3 border bg-light text-success fw-medium small mb-0">
                    No risks detected in this code snippet.
                  </div>
                } @else {
                  <div class="d-flex flex-column gap-2">
                    @for (risk of submission.risks; track $index) {
                      <button
                        type="button"
                        class="btn p-3 rounded-3 border bg-light cv-risk-item-btn"
                        (click)="focusLine(risk.line)"
                      >
                        <div class="d-flex align-items-center justify-content-between gap-2 mb-1">
                          <div class="d-flex align-items-center gap-2">
                            <span class="badge" [ngClass]="severityBadgeClass(risk.severity)">
                              {{ risk.severity }}
                            </span>
                            <span class="fw-bold small text-dark cv-mono">Line {{ risk.line }}</span>
                          </div>
                          <span class="small text-secondary">Jump to line &rarr;</span>
                        </div>
                        <p class="mb-0 text-secondary small">{{ risk.explanation }}</p>
                      </button>
                    }
                  </div>
                }
              </div>
            </section>

            <!-- Viva Questions / Answer Feedback card -->
            <section aria-label="Viva questions" class="cv-card cv-card-hover">
              <div class="cv-card-header px-4 py-3 d-flex justify-content-between align-items-center">
                <h2 class="h6 fw-bold mb-0">
                  {{ hasScores() ? 'Answer Feedback' : 'Viva Questions' }}
                </h2>
                <span class="small text-secondary">{{ submission.questions.length }} questions</span>
              </div>

              <div class="p-4">
                @if (submission.questions.length === 0) {
                  <p class="text-danger small mb-3">
                    Questions could not be generated because the AI request failed.
                  </p>
                  <a routerLink="/submit" class="btn btn-cv-primary">Try Another Submission</a>
                } @else if (hasScores()) {
                  <div class="d-flex flex-column gap-3">
                    @for (q of submission.questions; track $index) {
                      <div
                        class="p-3 rounded-3 border bg-light"
                        [style.border-left]="'4px solid ' + ((q.score ?? 0) >= 7 ? '#15803d' : '#b45309')"
                      >
                        <div class="d-flex justify-content-between align-items-start gap-2 mb-2">
                          <h3 class="h6 fw-semibold mb-0">{{ $index + 1 }}. {{ q.question }}</h3>
                          <span
                            class="badge cv-mono text-nowrap px-2 py-1"
                            [ngClass]="(q.score ?? 0) >= 7 ? 'cv-badge-pass' : 'cv-badge-review'"
                          >
                            {{ q.score }} / 10
                          </span>
                        </div>
                        <p class="mb-1 small">
                          <span class="fw-semibold text-dark">Your answer:</span>
                          <span class="text-secondary"> {{ q.answer }}</span>
                        </p>
                        <p class="mb-0 small">
                          <span class="fw-semibold text-dark">Feedback:</span>
                          <span class="text-secondary"> {{ q.reason }}</span>
                        </p>
                      </div>
                    }
                  </div>

                  <div class="d-flex flex-wrap gap-2 mt-4">
                    <a routerLink="/history" class="btn btn-outline-secondary">View History</a>
                    <a routerLink="/submit" class="btn btn-cv-primary">Submit Another Snippet &rarr;</a>
                  </div>
                } @else {
                  <form [formGroup]="answersForm" (ngSubmit)="onSubmitAnswers()">
                    @for (q of submission.questions; track $index) {
                      <div class="mb-4">
                        <label [for]="'answer-' + $index" class="form-label fw-semibold">
                          {{ $index + 1 }}. {{ q.question }}
                        </label>
                        <textarea
                          [id]="'answer-' + $index"
                          rows="3"
                          class="form-control"
                          [formControlName]="controlName($index)"
                          placeholder="Explain your reasoning clearly..."
                          [attr.aria-invalid]="answersForm.get(controlName($index))?.touched && answersForm.get(controlName($index))?.invalid"
                          [class.is-invalid]="answersForm.get(controlName($index))?.touched && answersForm.get(controlName($index))?.invalid"
                        ></textarea>
                        <div class="invalid-feedback">Please write an answer for question {{ $index + 1 }}.</div>
                      </div>
                    }

                    <button type="submit" class="btn btn-cv-primary btn-lg w-100" [disabled]="submitting">
                      @if (submitting) {
                        <span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                        AI is Grading Your Answers...
                      } @else {
                        Submit Answers &rarr;
                      }
                    </button>
                  </form>
                }
              </div>
            </section>
          </div>
        </div>
      }
    </div>
  `
})
export class VivaComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(SubmissionsService);

  readonly ringCircumference = 2 * Math.PI * 44; // ~276.46
  readonly confettiPieces = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12];

  submission: SubmissionDetail | null = null;
  codeLines: string[] = [];
  spotlightLine: number | null = null;
  loading = true;
  submitting = false;
  loadError = '';
  submitError = '';

  answersForm = this.fb.nonNullable.group({
    answer0: ['', Validators.required],
    answer1: ['', Validators.required],
    answer2: ['', Validators.required]
  });

  ngOnInit(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!id) {
      this.loading = false;
      this.loadError = 'Invalid submission id.';
      return;
    }

    this.api.getById(id).subscribe({
      next: (data) => {
        this.submission = data;
        this.codeLines = data.code.replace(/\r\n/g, '\n').split('\n');
        this.loading = false;
      },
      error: (err) => {
        this.loading = false;
        this.loadError = err?.status === 0
          ? 'Could not reach the CodeViva API. Make sure the backend is running.'
          : (err?.error?.error || 'Could not load this submission.');
      }
    });
  }

  controlName(index: number): 'answer0' | 'answer1' | 'answer2' {
    return `answer${index}` as 'answer0' | 'answer1' | 'answer2';
  }

  hasScores(): boolean {
    return !!this.submission && this.submission.questions.some((q) => q.score !== null);
  }

  ringOffset(score: number): number {
    const clamped = Math.max(0, Math.min(10, score));
    return this.ringCircumference * (1 - clamped / 10);
  }

  ringStrokeColor(result: string): string {
    switch (result) {
      case 'PASS': return '#22c55e';
      case 'REVIEW': return '#f59e0b';
      default: return '#ef4444';
    }
  }

  focusLine(lineNumber: number): void {
    this.spotlightLine = lineNumber;
    const el = document.getElementById(`code-line-${lineNumber}`);
    if (el) {
      el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }
  }

  onSubmitAnswers(): void {
    this.submitError = '';
    if (!this.submission) return;

    if (this.answersForm.invalid) {
      this.answersForm.markAllAsTouched();
      return;
    }

    const raw = this.answersForm.getRawValue();
    const answers = [raw.answer0, raw.answer1, raw.answer2];
    if (answers.some((a) => !a.trim())) {
      this.submitError = 'All 3 answers must contain text.';
      return;
    }

    this.submitting = true;

    this.api.submitAnswers(this.submission.id, answers).subscribe({
      next: (updated) => {
        this.submission = updated;
        this.submitting = false;
      },
      error: (err) => {
        this.submitting = false;
        if (err?.error?.id) {
          this.submission = err.error;
        }
        if (err?.status === 429) {
          this.submitError = err?.error?.error || 'Too many AI requests right now. Please wait a minute and try again.';
          return;
        }
        this.submitError = err?.status === 0
          ? 'Could not reach the CodeViva API. Make sure the backend is running.'
          : (err?.error?.errorMessage || err?.error?.error || 'AI scoring failed. Your submission was not passed.');
      }
    });
  }

  topRiskForLine(lineNumber: number): RiskItem | undefined {
    const matches = this.submission?.risks.filter((r) => r.line === lineNumber) ?? [];
    if (matches.length === 0) return undefined;

    const priority = (s: string) => {
      switch (s.toLowerCase()) {
        case 'high': return 3;
        case 'medium': return 2;
        default: return 1;
      }
    };

    return matches.reduce((best, curr) => priority(curr.severity) > priority(best.severity) ? curr : best);
  }

  lineHighlightClass(risk: RiskItem | undefined): string {
    if (!risk) return '';
    switch (risk.severity.toLowerCase()) {
      case 'high':
        return 'cv-risk-high';
      case 'medium':
        return 'cv-risk-medium';
      default:
        return 'cv-risk-low';
    }
  }

  severityBadgeClass(severity: string): string {
    switch (severity.toLowerCase()) {
      case 'high':
        return 'cv-badge-block';
      case 'medium':
        return 'cv-badge-review';
      default:
        return 'text-bg-primary';
    }
  }

  resultBadgeClass(result: string): string {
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

  verdictCardClass(result: string): string {
    switch (result) {
      case 'PASS':
        return 'cv-verdict-pass';
      case 'REVIEW':
        return 'cv-verdict-review';
      case 'BLOCK':
        return 'cv-verdict-block';
      default:
        return '';
    }
  }
}
