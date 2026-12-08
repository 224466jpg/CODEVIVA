import { CommonModule } from '@angular/common';
import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-step-indicator',
  standalone: true,
  imports: [CommonModule],
  template: `
    <nav aria-label="Progress" class="mb-4">
      <ol class="list-unstyled d-flex align-items-center justify-content-between gap-2 mb-0 cv-card px-3 px-md-4 py-3">
        @for (step of steps; track step.num; let isLast = $last) {
          <li
            class="d-flex align-items-center gap-2"
            [attr.aria-current]="currentStep === step.num ? 'step' : null"
          >
            <span
              class="rounded-circle d-inline-flex align-items-center justify-content-center fw-bold small"
              style="width: 2rem; height: 2rem; transition: all 0.2s ease;"
              [ngClass]="{
                'text-white': currentStep >= step.num,
                'bg-success': currentStep > step.num,
                'text-secondary border bg-light': currentStep < step.num
              }"
              [style.background-color]="currentStep === step.num ? 'var(--cv-indigo)' : null"
              [style.box-shadow]="currentStep === step.num ? '0 0 0 4px rgba(79, 70, 229, 0.2)' : null"
            >
              @if (currentStep > step.num) {
                &#10003;
              } @else {
                {{ step.num }}
              }
            </span>
            <div class="lh-1">
              <div
                class="small fw-bold"
                [ngClass]="currentStep === step.num ? 'text-dark' : (currentStep > step.num ? 'text-success' : 'text-secondary')"
              >
                {{ step.label }}
              </div>
              <div class="d-none d-md-block text-secondary" style="font-size: 0.72rem;">
                {{ step.hint }}
              </div>
            </div>
          </li>
          @if (!isLast) {
            <li
              aria-hidden="true"
              class="flex-grow-1 mx-2 d-none d-sm-block"
              style="height: 2px; border-radius: 2px;"
              [style.background-color]="currentStep > step.num ? '#198754' : '#e2e8f0'"
            ></li>
          }
        }
      </ol>
    </nav>
  `
})
export class StepIndicatorComponent {
  @Input({ required: true }) currentStep: 1 | 2 | 3 = 1;

  readonly steps: Array<{ num: 1 | 2 | 3; label: string; hint: string }> = [
    { num: 1, label: 'Submit', hint: 'Paste C# code' },
    { num: 2, label: 'Viva', hint: 'Risks & 3 questions' },
    { num: 3, label: 'Result', hint: 'Score & verdict' }
  ];
}
