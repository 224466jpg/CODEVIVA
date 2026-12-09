import { CommonModule } from '@angular/common';
import { Component, inject } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { SubmissionsService } from '../../services/submissions.service';

@Component({
  selector: 'app-reviewer',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  template: `
    <div class="row justify-content-center cv-page-enter">
      <div class="col-12 col-md-8 col-lg-6">
        <div class="cv-card cv-card-hover">
          <div class="cv-card-header p-4">
            <h1 class="h4 fw-bold mb-1">Reviewer Access</h1>
            <p class="text-secondary small mb-0">
              Enter the server's reviewer code to unlock manual result overrides on any Viva page.
            </p>
          </div>

          <div class="p-4">
            @if (isUnlocked()) {
              <div class="alert alert-success" role="status">
                <strong>Reviewer mode unlocked</strong> for this browser tab. You can now override results on any submission.
              </div>
              <div class="d-flex flex-wrap gap-2">
                <a routerLink="/history" class="btn btn-cv-primary">Go to History &rarr;</a>
                <button type="button" class="btn btn-outline-secondary" (click)="clearCode()">
                  Lock Reviewer Mode
                </button>
              </div>
            } @else {
              @if (errorMessage) {
                <div class="alert alert-danger" role="alert">{{ errorMessage }}</div>
              }

              <form [formGroup]="form" (ngSubmit)="onVerify()">
                <div class="mb-3">
                  <label for="reviewerCode" class="form-label fw-semibold">Reviewer Code</label>
                  <input
                    id="reviewerCode"
                    type="password"
                    class="form-control form-control-lg"
                    formControlName="code"
                    placeholder="Enter reviewer code..."
                    [attr.aria-invalid]="form.controls.code.touched && form.controls.code.invalid"
                    [class.is-invalid]="form.controls.code.touched && form.controls.code.invalid"
                  />
                  <div class="invalid-feedback">Please enter the reviewer code.</div>
                </div>

                <button type="submit" class="btn btn-cv-primary w-100" [disabled]="loading">
                  @if (loading) {
                    <span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>
                    Verifying...
                  } @else {
                    Unlock Reviewer Mode
                  }
                </button>
              </form>
            }
          </div>
        </div>
      </div>
    </div>
  `
})
export class ReviewerComponent {
  private readonly fb = inject(FormBuilder);
  private readonly api = inject(SubmissionsService);

  loading = false;
  errorMessage = '';

  form = this.fb.nonNullable.group({
    code: ['', Validators.required]
  });

  isUnlocked(): boolean {
    return !!this.api.getReviewerCode();
  }

  onVerify(): void {
    this.errorMessage = '';
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const code = this.form.controls.code.value.trim();
    if (!code) {
      this.errorMessage = 'Please enter the reviewer code.';
      return;
    }

    this.loading = true;
    this.api.verifyReviewerCode(code).subscribe({
      next: () => {
        this.loading = false;
        this.api.setReviewerCode(code);
        this.form.reset();
      },
      error: (err) => {
        this.loading = false;
        this.errorMessage = err?.status === 0
          ? 'Could not reach the CodeViva API.'
          : (err?.error?.error || 'Could not verify reviewer code.');
      }
    });
  }

  clearCode(): void {
    this.api.clearReviewerCode();
    this.errorMessage = '';
  }
}

