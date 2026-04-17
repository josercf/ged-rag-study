import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule, DatePipe, DecimalPipe } from '@angular/common';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ApiService, DocumentDetail } from '../shared/api.service';

@Component({
  selector: 'app-document-detail',
  standalone: true,
  imports: [CommonModule, DatePipe, DecimalPipe, RouterLink],
  template: `
    <section>
      <a routerLink="/documents">← Voltar</a>

      @if (doc()) {
        <h2>{{ doc()!.filename }}</h2>

        @if (doc()!.summary) {
          <section class="summary">
            <h3>Resumo</h3>
            <p>{{ doc()!.summary }}</p>
          </section>
        }

        @if (doc()!.labels.length > 0) {
          <section class="chips">
            <h3>Labels</h3>
            <ul>
              @for (label of doc()!.labels; track label.name) {
                <li
                  class="chip"
                  [class.chip--ai]="label.source === 'Ai'"
                  [class.chip--human]="label.source === 'Human'"
                >
                  <span class="chip-name">{{ label.name }}</span>
                  <span class="chip-meta"
                    >{{ label.confidence | number: '1.2-2' }} ·
                    {{ label.source === 'Ai' ? 'IA' : 'humano' }}</span
                  >
                </li>
              }
            </ul>
          </section>
        }

        @if (doc()!.topics.length > 0) {
          <section class="chips">
            <h3>Tópicos</h3>
            <ul>
              @for (topic of doc()!.topics; track topic) {
                <li class="chip chip--topic">{{ topic }}</li>
              }
            </ul>
          </section>
        }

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
      .summary {
        margin: 1rem 0;
        padding: 0.75rem 1rem;
        background: #f5f5f5;
        border-left: 4px solid #1565c0;
        border-radius: 2px;
      }
      .summary h3 {
        margin: 0 0 0.5rem 0;
        font-size: 1rem;
      }
      .summary p {
        margin: 0;
      }
      .chips {
        margin: 1rem 0;
      }
      .chips h3 {
        margin: 0 0 0.5rem 0;
        font-size: 0.95rem;
      }
      .chips ul {
        list-style: none;
        padding: 0;
        margin: 0;
        display: flex;
        flex-wrap: wrap;
        gap: 0.5rem;
      }
      .chip {
        display: inline-flex;
        align-items: center;
        gap: 0.4rem;
        padding: 0.25rem 0.6rem;
        border-radius: 999px;
        font-size: 0.85rem;
        border: 1px solid transparent;
      }
      .chip--ai {
        background: #e3f2fd;
        color: #0d47a1;
        border-color: #bbdefb;
      }
      .chip--human {
        background: #e8f5e9;
        color: #1b5e20;
        border-color: #c8e6c9;
      }
      .chip--topic {
        background: #f3e5f5;
        color: #4a148c;
        border-color: #e1bee7;
      }
      .chip-meta {
        opacity: 0.7;
        font-size: 0.75rem;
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
