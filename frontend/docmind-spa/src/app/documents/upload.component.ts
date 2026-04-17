import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { ApiService } from '../shared/api.service';

const MAX_BYTES = 50 * 1024 * 1024;
const ALLOWED_MIME = 'application/pdf';

@Component({
  selector: 'app-upload',
  standalone: true,
  imports: [CommonModule],
  template: `
    <section class="upload">
      <h2>Upload de documento</h2>
      <label class="drop">
        <input
          type="file"
          accept="application/pdf"
          (change)="onFile($any($event.target).files)"
          [disabled]="busy()"
        />
        <span>Selecione um PDF (máx 50MB)</span>
      </label>

      @if (errorMessage()) {
        <p class="error">{{ errorMessage() }}</p>
      }

      @if (busy()) {
        <progress [value]="progress()" max="100"></progress>
        <span>{{ progress() }}%</span>
      }
    </section>
  `,
  styles: [
    `
      .upload {
        display: flex;
        flex-direction: column;
        gap: 1rem;
      }
      .drop {
        border: 2px dashed #aaa;
        padding: 2rem;
        text-align: center;
        cursor: pointer;
      }
      .error {
        color: #b00020;
      }
      progress {
        width: 100%;
      }
    `,
  ],
})
export class UploadComponent {
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);

  readonly busy = signal(false);
  readonly progress = signal(0);
  readonly errorMessage = signal<string | null>(null);

  onFile(files: FileList | null): void {
    this.errorMessage.set(null);
    if (!files || files.length === 0) return;
    const file = files[0];

    const validation = this.validate(file);
    if (validation) {
      this.errorMessage.set(validation);
      return;
    }

    this.busy.set(true);
    this.progress.set(0);
    this.api.uploadDocument(file).subscribe({
      next: (evt) => {
        this.progress.set(evt.percent);
        if (evt.kind === 'done' && evt.documentId) {
          this.router.navigate(['/documents', evt.documentId]);
        }
      },
      error: (err: unknown) => {
        this.busy.set(false);
        this.errorMessage.set(this.describeError(err));
      },
      complete: () => this.busy.set(false),
    });
  }

  /** Validação client-side, replicada pelo backend (UP-01/02). */
  validate(file: File): string | null {
    if (file.size === 0) return 'Arquivo vazio.';
    if (file.size > MAX_BYTES) return 'Arquivo excede o limite de 50MB.';
    if (file.type !== ALLOWED_MIME) return 'Apenas PDF é aceito.';
    return null;
  }

  private describeError(err: unknown): string {
    if (typeof err === 'object' && err !== null && 'status' in err) {
      const status = (err as { status: number }).status;
      if (status === 409) return 'Este documento já foi enviado antes.';
      if (status === 413) return 'Arquivo muito grande.';
      if (status === 429) return 'Muitas tentativas. Aguarde um minuto.';
    }
    return 'Falha no upload. Tente novamente.';
  }
}
