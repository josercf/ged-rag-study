import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';
import { AuthService } from './auth/auth.service';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section class="hero">
      <h2>DocMind</h2>
      <p>Gestão inteligente de documentos PDF com busca semântica e RAG.</p>

      @if (auth.isAuthenticated()) {
        <p>
          Olá, <strong>{{ auth.userName() ?? 'usuário' }}</strong
          >. Abra sua <a routerLink="/documents">lista de documentos</a> ou comece um
          <a routerLink="/upload">novo upload</a>.
        </p>
      } @else {
        <p>
          <button (click)="auth.login()">Entrar com Keycloak</button>
        </p>
      }
    </section>
  `,
  styles: [
    `
      .hero {
        max-width: 640px;
        margin: 3rem auto;
        text-align: center;
      }
      .hero h2 {
        font-size: 2rem;
        margin-bottom: 0.5rem;
      }
      button {
        padding: 0.5rem 1.25rem;
        font-size: 1rem;
        cursor: pointer;
      }
    `,
  ],
})
export class HomeComponent {
  readonly auth = inject(AuthService);
}
