import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, Output } from '@angular/core';

@Component({
  selector: 'app-report-export-button',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="export-actions no-print">
      <button
        type="button"
        class="export-btn"
        [disabled]="disabled || downloading"
        [attr.title]="disabled && disabledTooltip ? disabledTooltip : null"
        (click)="exportCsv.emit()"
      >
        {{ downloading ? 'Downloading...' : 'Download CSV' }}
      </button>
      <button
        type="button"
        class="export-btn"
        [disabled]="disabled"
        [attr.title]="disabled && disabledTooltip ? disabledTooltip : null"
        (click)="printReport()"
      >
        Print / Save as PDF
      </button>
      @if (error) {
        <div class="export-error" role="alert">{{ error }}</div>
      }
    </div>
  `,
  styles: [`
    .export-actions {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }

    .export-btn {
      padding: 8px 12px;
      border-radius: 10px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-size: 0.88rem;
      font-weight: 600;
      cursor: pointer;
    }

    .export-btn:disabled {
      opacity: 0.6;
      cursor: not-allowed;
    }

    .export-error {
      width: 100%;
      color: var(--danger, #c62828);
      font-size: 0.85rem;
      font-weight: 600;
    }
  `]
})
export class ReportExportButtonComponent {
  @Input() downloading = false;
  @Input() disabled = false;
  @Input() disabledTooltip = '';
  @Input() error: string | null = null;
  @Output() exportCsv = new EventEmitter<void>();

  printReport(): void {
    window.print();
  }
}
