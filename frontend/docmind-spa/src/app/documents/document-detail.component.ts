import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService, DocumentDetail } from '../shared/api.service';

@Component({
  selector: 'app-document-detail',
  standalone: true,
  imports: [CommonModule, DatePipe, RouterLink],
  template: `
    <section>
      <a routerLink="/documents">← Voltar</a>

      @if (doc()) {
        <h2>{{ doc()!.filename }}</h2>
        <dl>
          <dt>Status</dt>
          <dd>{{ doc()!.status }}</dd>
          <dt>Tamanho</dt>
          <dd>{{ doc()!.sizeBytes }} bytes</dd>
          <dt>Hash</dt>
          <dd>
            <code>{{ doc()!.hash }}</code>
          </dd>
          <dt>Criado em</dt>
          <dd>{{ doc()!.createdAt | date: 'medium' }}</dd>
          <dt>Atualizado em</dt>
          <dd>{{ doc()!.updatedAt | date: 'medium' }}</dd>
          @if (doc()!.failureReason) {
            <dt>Falha</dt>
            <dd class="error">{{ doc()!.failureReason }}</dd>
          }
        </dl>
      } @else if (error()) {
        <p class="error">Documento não encontrado ou acesso negado.</p>
      } @else {
        <p>Carregando…</p>
      }
    </section>
  `,
  styles: [
    `
      dt {
        font-weight: 600;
        margin-top: 0.5rem;
      }
      dd {
        margin-left: 1rem;
      }
      .error {
        color: #b00020;
      }
    `,
  ],
})
export class DocumentDetailComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);

  readonly doc = signal<DocumentDetail | null>(null);
  readonly error = signal<boolean>(false);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) {
      this.error.set(true);
      return;
    }
    this.api.getDocument(id).subscribe({
      next: (d) => this.doc.set(d),
      error: () => this.error.set(true),
    });
  }
}
