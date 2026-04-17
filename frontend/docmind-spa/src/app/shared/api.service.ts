import { HttpClient, HttpEvent, HttpEventType, HttpRequest } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { environment } from '../../environments/environment';

export interface DocumentSummary {
  id: string;
  filename: string;
  sizeBytes: number;
  status: string;
  createdAt: string;
}

export interface DocumentLabelView {
  name: string;
  confidence: number;
  source: 'Human' | 'Ai';
}

export interface DocumentDetail extends DocumentSummary {
  mimeType: string;
  hash: string;
  failureReason: string | null;
  summary: string | null;
  labels: DocumentLabelView[];
  topics: string[];
  updatedAt: string;
}

export interface SearchResult {
  documentId: string;
  title: string;
  score: number;
  excerpt: string;
  chunkIndex: number;
}

export interface RagReference {
  documentId: string;
  chunkIndex: number;
  excerpt: string;
  score: number;
}

export interface RagAnswer {
  answer: string;
  references: RagReference[];
}

export interface UploadProgress {
  kind: 'progress' | 'done';
  percent: number;
  documentId?: string;
}

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBaseUrl;

  listDocuments(): Observable<DocumentSummary[]> {
    return this.http.get<DocumentSummary[]>(`${this.base}/v1/documents`);
  }

  getDocument(id: string): Observable<DocumentDetail> {
    return this.http.get<DocumentDetail>(`${this.base}/v1/documents/${id}`);
  }

  uploadDocument(file: File): Observable<UploadProgress> {
    const form = new FormData();
    form.append('file', file, file.name);
    const req = new HttpRequest('POST', `${this.base}/v1/documents`, form, {
      reportProgress: true,
    });
    return this.http.request(req).pipe(
      map((event: HttpEvent<unknown>) => {
        if (event.type === HttpEventType.UploadProgress && event.total) {
          return {
            kind: 'progress' as const,
            percent: Math.round((event.loaded / event.total) * 100),
          };
        }
        if (event.type === HttpEventType.Response) {
          const body = event.body as { documentId?: string };
          return {
            kind: 'done' as const,
            percent: 100,
            documentId: body?.documentId,
          };
        }
        return { kind: 'progress' as const, percent: 0 };
      }),
    );
  }

  search(query: string, topK = 10): Observable<{ results: SearchResult[] }> {
    return this.http.post<{ results: SearchResult[] }>(`${this.base}/v1/search`, {
      query,
      topK,
      minScore: 0.7,
    });
  }

  ask(question: string): Observable<RagAnswer> {
    return this.http.post<RagAnswer>(`${this.base}/v1/search/ask`, { question });
  }
}
