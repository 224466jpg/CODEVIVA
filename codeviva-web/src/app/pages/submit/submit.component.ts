import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { StepIndicatorComponent } from '../../components/step-indicator.component';
import { SubmissionsService } from '../../services/submissions.service';

interface SampleSnippet {
  buttonLabel: string;
  dotColor: string;
  title: string;
  code: string;
}

const SAMPLE_SNIPPETS: SampleSnippet[] = [
  {
    buttonLabel: 'Load sample: Safe',
    dotColor: '#22c55e',
    title: 'Discount Calculator',
    code: `public decimal CalculateTotal(decimal price, int discountPercent)
{
    if (price < 0)
        throw new ArgumentOutOfRangeException(nameof(price), "Price cannot be negative.");

    if (discountPercent < 0 || discountPercent > 100)
        throw new ArgumentOutOfRangeException(nameof(discountPercent), "Discount must be 0-100.");

    decimal discount = price * discountPercent / 100m;
    return Math.Round(price - discount, 2);
}`
  },
  {
    buttonLabel: 'Load sample: SQL Injection',
    dotColor: '#ef4444',
    title: 'User Lookup Query',
    code: `public string BuildUserQuery(string username)
{
    // Unsafe string concatenation in SQL query
    string sql = "SELECT Id, Email FROM Users WHERE Username = '" + username + "'";
    return sql;
}`
  },
  {
    buttonLabel: 'Load sample: Missing Null Checks',
    dotColor: '#f59e0b',
    title: 'Order Summary Formatter',
    code: `public string FormatOrderLabel(Order order, string promoCode)
{
    // No null check on order, order.Customer, or promoCode
    string customerName = order.Customer.Name.Trim().ToUpper();
    string cleanPromo = promoCode.Trim();
    return $"{customerName} ({cleanPromo})";
}`
  }
];

@Component({
  selector: 'app-submit',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, StepIndicatorComponent],
  template: `
    <div class="row justify-content-center cv-page-enter">
      <div class="col-12 col-xl-10">
        <!-- Hero Section with Animated Code Window -->
        <section class="cv-hero-banner p-4 p-lg-5 mb-4" aria-label="Introduction">
          <div class="row align-items-center g-4">
            <div class="col-12 col-lg-7">
              <div class="cv-mono small text-uppercase mb-2" style="color: #a5b4fc; letter-spacing: 0.08em;">
                AI-Assisted Code Comprehension Check
              </div>
              <h1 class="h2 fw-bold mb-2">
                Prove You Own <span class="cv-gradient-text">Every Line.</span>
              </h1>
              <p class="mb-3" style="color: #cbd5e1;">
                Submit your C# code to scan for security &amp; reliability risks, then defend how it works in a 3-question viva.
              </p>
              <div class="d-flex flex-wrap gap-2">
                <span class="cv-rule-pill">High Risk &rarr; BLOCK</span>
                <span class="cv-rule-pill">Avg &ge; 7 &rarr; PASS</span>
                <span class="cv-rule-pill">Avg &lt; 7 &rarr; REVIEW</span>
              </div>
            </div>

            <div class="col-12 col-lg-5">
              <div class="cv-hero-code-box" aria-hidden="true">
                <div class="cv-ide-topbar py-2 px-3">
                  <div class="d-flex align-items-center gap-1">
                    <span class="cv-dot" style="background-color: #ef4444;"></span>
                    <span class="cv-dot" style="background-color: #f59e0b;"></span>
                    <span class="cv-dot" style="background-color: #22c55e;"></span>
                    <span class="cv-mono ms-2" style="font-size: 0.72rem; color: #94a3b8;">Preview.cs</span>
                  </div>
                  <span class="badge cv-badge-block" style="font-size: 0.65rem;">SCANNER</span>
                </div>
                <div class="p-3 cv-mono" style="font-size: 0.76rem; color: #cbd5e1; line-height: 1.55;">
                  <div><span class="text-secondary me-2">1</span>public string Find(string id) &#123;</div>
                  <div class="cv-hero-risk-pulse px-1 rounded">
                    <span class="text-secondary me-2">2</span>"SELECT * FROM Users WHERE Id=" + id;
                  </div>
                  <div><span class="text-secondary me-2">3</span>// Q: How would you parameterize this?</div>
                  <div><span class="text-secondary me-2">4</span>&#125;</div>
                </div>
                <div class="cv-hero-scan-line"></div>
              </div>
            </div>
          </div>
        </section>

        <app-step-indicator [currentStep]="1"></app-step-indicator>

        <div class="cv-card cv-card-hover">
          <div class="cv-card-header p-4">
            <h2 class="h5 fw-bold mb-1">Submit C# Code</h2>
            <p class="text-secondary mb-0 small">
              Submitted code is treated strictly as plain text and is never executed.
            </p>
          </div>

          <div class="p-4">
            @if (errorMessage) {
              <div class="alert alert-danger d-flex align-items-start gap-2 mb-4" role="alert">
                <strong class="flex-shrink-0">Error:</strong>
                <span>{{ errorMessage }}</span>
              </div>
            }

            <form [formGroup]="form" (ngSubmit)="onSubmit()">
              <div class="mb-4">
                <label for="title" class="form-label fw-semibold">Submission Title</label>
                <input
                  id="title"
                  type="text"
                  class="form-control form-control-lg"
                  formControlName="title"
                  placeholder="e.g. Discount Calculator"
                  [attr.aria-invalid]="form.controls.title.touched && form.controls.title.invalid"
                  [class.is-invalid]="form.controls.title.touched && form.controls.title.invalid"
                />
                @if (form.controls.title.touched && form.controls.title.invalid) {
                  <div class="invalid-feedback">
                    Please enter a title (1 to 150 characters).
                  </div>
                }
              </div>

              <div class="mb-3">
                <div class="d-flex flex-column flex-md-row justify-content-between align-items-md-center gap-2 mb-2">
                  <label for="code" class="form-label fw-semibold mb-0">C# Code Editor</label>
                  <div class="d-flex flex-wrap gap-2" role="group" aria-label="Load sample C# snippets">
                    @for (sample of samples; track sample.title; let i = $index) {
                      <button
                        type="button"
                        class="btn btn-sm btn-cv-sample d-inline-flex align-items-center gap-2"
                        [class.active-sample]="activeSampleIndex === i"
                        (click)="loadSample(i)"
                        [disabled]="loading"
                      >
                        <span
                          class="rounded-circle d-inline-block"
                          style="width: 0.5rem; height: 0.5rem;"
                          [style.background-color]="sample.dotColor"
                          aria-hidden="true"
                        ></span>
                        {{ sample.buttonLabel }}
                      </button>
                    }
                  </div>
                </div>

                <!-- IDE-Style Code Editor Shell with Scanning Overlay -->
                <div class="cv-ide-shell" [class.border-danger]="form.controls.code.touched && form.controls.code.invalid">
                  <div class="cv-ide-topbar">
                    <div class="d-flex align-items-center gap-2">
                      <span class="cv-dot" style="background-color: #ef4444;" aria-hidden="true"></span>
                      <span class="cv-dot" style="background-color: #f59e0b;" aria-hidden="true"></span>
                      <span class="cv-dot" style="background-color: #22c55e;" aria-hidden="true"></span>
                      <span class="cv-mono small ms-2" style="color: #94a3b8;">Submission.cs</span>
                    </div>
                    <span class="cv-mono small" style="color: #94a3b8;">
                      {{ lineCount() }} lines &middot; {{ form.controls.code.value.length }} / 10,000 chars
                    </span>
                  </div>

                  @if (loading) {
                    <div class="cv-scanning-overlay" role="status" aria-live="polite">
                      <div class="cv-scan-laser" aria-hidden="true"></div>
                      <div class="spinner-border text-light mb-3" aria-hidden="true"></div>
                      <div class="text-white fw-semibold">Scanning code for risks &amp; generating 3 viva questions...</div>
                      <div class="small mt-1" style="color: #cbd5e1;">This usually takes a couple of seconds</div>
                    </div>
                  }

                  <textarea
                    id="code"
                    rows="14"
                    spellcheck="false"
                    class="form-control cv-mono cv-code-editor p-3"
                    formControlName="code"
                    placeholder="// Paste your C# method or class here..."
                    [attr.aria-invalid]="form.controls.code.touched && form.controls.code.invalid"
                  ></textarea>
                </div>

                @if (form.controls.code.touched && form.controls.code.invalid) {
                  <div class="text-danger small mt-1">
                    C# code is required (1 to 10,000 characters).
                  </div>
                }
              </div>

              <div class="d-flex flex-column flex-sm-row justify-content-between align-items-sm-center gap-3 pt-2">
                <span class="text-secondary small">
                  AI inspects your snippet for risks and asks 3 tailored questions.
                </span>
                <button type="submit" class="btn btn-cv-primary btn-lg px-5" [disabled]="loading">
                  @if (loading) {
                    <span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                    Scanning Code...
                  } @else {
                    Start Viva &rarr;
                  }
                </button>
              </div>
            </form>
          </div>
        </div>
      </div>
    </div>
  `
})
export class SubmitComponent {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(SubmissionsService);
  private readonly router = inject(Router);

  readonly samples = SAMPLE_SNIPPETS;
  activeSampleIndex: number | null = null;

  loading = false;
  errorMessage = '';

  form = this.fb.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(150)]],
    code: ['', [Validators.required, Validators.maxLength(10000)]]
  });

  lineCount(): number {
    const val = this.form.controls.code.value;
    return val ? val.replace(/\r\n/g, '\n').split('\n').length : 0;
  }

  loadSample(index: number): void {
    const sample = this.samples[index];
    if (!sample) return;

    this.activeSampleIndex = index;
    this.errorMessage = '';
    this.form.setValue({
      title: sample.title,
      code: sample.code
    });
    this.form.markAsPristine();
    this.form.markAsUntouched();
  }

  onSubmit(): void {
    this.errorMessage = '';
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { title, code } = this.form.getRawValue();
    if (!title.trim() || !code.trim()) {
      this.errorMessage = 'Title and C# code cannot be blank.';
      return;
    }

    this.loading = true;

    this.api.create(title, code).subscribe({
      next: (submission) => {
        this.loading = false;
        this.router.navigate(['/viva', submission.id]);
      },
      error: (err) => {
        this.loading = false;
        this.errorMessage = this.toFriendlyError(err);
      }
    });
  }

  private toFriendlyError(err: any): string {
    if (err?.status === 0) {
      return 'Could not reach the CodeViva API. Make sure the backend is running.';
    }
    if (err?.status === 429) {
      return err?.error?.error || 'Too many AI requests right now. Please wait a minute and try again.';
    }
    return (
      err?.error?.errorMessage ||
      err?.error?.error ||
      'We could not analyze your code right now. Please try again.'
    );
  }
}
