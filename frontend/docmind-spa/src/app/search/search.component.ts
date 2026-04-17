import { Component, inject, signal } from '@angular/core';
import { CommonModule, DecimalPipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService, RagAnswer, SearchResult } from '../shared/api.service';

@Component({
  selector: 'app-search',
  standalone: true,
  imports: [CommonModule, FormsModule, DecimalPipe, RouterLink],
  template: `
    <section>
      <h2>Busca</h2>

      <nav class="tabs">
        <button
          [class.active]="mode() === 'semantic'"
          (click)="mode.set('semantic')"
        >
          Busca semântica
        </button>
        <button [class.active]="mode() === 'rag'" (click)="mode.set('rag')">
          Pergunta (RAG)
        </button>
      </nav>

      <form (submit)="run(); $event.preventDefault()">
        <input
          type="text"
          [(ngModel)]="query"
          name="query"
          placeholder="{{
            mode() === 'semantic'
              ? 'termos para buscar...'
              : 'sua pergunta sobre os documentos...'
          }}"
        />
        <button type="submit" [disabled]="loading() || !query.trim()">
          {{ loading() ? 'Buscando…' : 'Buscar' }}
        </button>
      </form>

      @if (error()) {
        <p class="error">{{ error() }}</p>
      }

      @if (mode() === 'semantic' && results().length > 0) {
        <ul class="results">
          @for (r of results(); track r.documentId + '/' + r.chunkIndex) {
            <li>
              <a [routerLink]="['/documents', r.documentId]">{{ r.title }}</a>
              <span class="score">{{ r.score | number: '1.2-2' }}</span>
              <p>{{ r.excerpt }}</p>
            </li>
          }
        </ul>
      }

      @if (mode() === 'rag' && answer()) {
        <article class="rag">
          <h3>Resposta</h3>
          <p>{{ answer()!.answer }}</p>
          @if (answer()!.references.length > 0) {
            <h4>Referências</h4>
            <ol>
              @for (ref of answer()!.references; track ref.chunkIndex) {
                <li>
                  <a [routerLink]="['/documents', ref.documentId]">
                    doc {{ ref.documentId.substring(0, 8) }}…
                  </a>
                  (score {{ ref.score | number: '1.2-2' }})
                  <p>{{ ref.excerpt }}</p>
                </li>
              }
            </ol>
          }
        </article>
      }
    </section>
  `,
  styles: [
    `
      .tabs {
        display: flex;
        gap: 0.5rem;
        margin: 1rem 0;
      }
      .tabs button.active {
        font-weight: 600;
        text-decoration: underline;
      }
      form {
        display: flex;
        gap: 0.5rem;
      }
      input {
        flex: 1;
        padding: 0.5rem;
      }
      .results {
        list-style: none;
        padding: 0;
      }
      .results li {
        padding: 0.75rem 0;
        border-bottom: 1px solid #eee;
      }
      .score {
        margin-left: 0.5rem;
        color: #666;
      }
      .rag {
        margin-top: 1rem;
      }
      .error {
        color: #b00020;
      }
    `,
  ],
})
export class SearchComponent {
  private readonly api = inject(ApiService);

  query = '';
  readonly mode = signal<'semantic' | 'rag'>('semantic');
  readonly loading = signal(false);
  readonly results = signal<SearchResult[]>([]);
  readonly answer = signal<RagAnswer | null>(null);
  readonly error = signal<string | null>(null);

  run(): void {
    const q = this.query.trim();
    if (!q) return;
    this.error.set(null);
    this.loading.set(true);

    if (this.mode() === 'semantic') {
      this.api.search(q).subscribe({
        next: (r) => {
          this.results.set(r.results);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Falha na busca.');
          this.loading.set(false);
        },
      });
    } else {
      this.api.ask(q).subscribe({
        next: (a) => {
          this.answer.set(a);
          this.loading.set(false);
        },
        error: () => {
          this.error.set('Falha ao processar a pergunta.');
          this.loading.set(false);
        },
      });
    }
  }
}
