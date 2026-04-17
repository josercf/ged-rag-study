import { Component, OnInit, inject, signal } from '@angular/core';
import { CommonModule, DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { ApiService, DocumentSummary } from '../shared/api.service';

@Component({
  selector: 'app-document-list',
  standalone: true,
  imports: [CommonModule, DatePipe, RouterLink],
  template: `
    <section>
      <header>
        <h2>Documentos</h2>
        <a routerLink="/upload">+ Novo upload</a>
      </header>

      @if (loading()) {
        <p>Carregando…</p>
      } @else if (documents().length === 0) {
        <p>Nenhum documento ainda.</p>
      } @else {
        <table>
          <thead>
            <tr>
              <th>Nome</th>
              <th>Status</th>
              <th>Tamanho</th>
              <th>Criado em</th>
            </tr>
          </thead>
          <tbody>
            @for (doc of documents(); track doc.id) {
              <tr>
                <td>
                  <a [routerLink]="['/documents', doc.id]">{{ doc.filename }}</a>
                </td>
                <td>{{ doc.status }}</td>
                <td>{{ formatSize(doc.sizeBytes) }}</td>
                <td>{{ doc.createdAt | date: 'short' }}</td>
              </tr>
            }
          </tbody>
        </table>
      }
    </section>
  `,
  styles: [
    `
      header {
        display: flex;
        justify-content: space-between;
        align-items: center;
      }
      table {
        width: 100%;
        border-collapse: collapse;
      }
      th,
      td {
        text-align: left;
        padding: 0.5rem 0.75rem;
        border-bottom: 1px solid #eee;
      }
    `,
  ],
})
export class DocumentListComponent implements OnInit {
  private readonly api = inject(ApiService);

  readonly documents = signal<DocumentSummary[]>([]);
  readonly loading = signal(true);

  ngOnInit(): void {
    this.api.listDocuments().subscribe({
      next: (list) => {
        this.documents.set(list);
        this.loading.set(false);
      },
      error: () => this.loading.set(false),
    });
  }

  formatSize(bytes: number): string {
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }
}
