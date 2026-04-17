import { Component, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { AuthService } from './auth/auth.service';

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [CommonModule, RouterOutlet, RouterLink, RouterLinkActive],
  template: `
    <div class="shell">
      <header class="topbar">
        <h1>DocMind</h1>
        @if (auth.isAuthenticated()) {
          <nav>
            <a routerLink="/documents" routerLinkActive="active">Documentos</a>
            <a routerLink="/upload" routerLinkActive="active">Upload</a>
            <a routerLink="/search" routerLinkActive="active">Busca</a>
          </nav>
          <div class="user">
            <span>{{ auth.userName() ?? 'usuário' }}</span>
            <button (click)="auth.logout()">Sair</button>
          </div>
        } @else {
          <button (click)="auth.login()">Entrar</button>
        }
      </header>

      <main>
        <router-outlet />
      </main>
    </div>
  `,
  styles: [
    `
      .shell {
        max-width: 1100px;
        margin: 0 auto;
        padding: 1rem;
      }
      .topbar {
        display: flex;
        align-items: center;
        gap: 1rem;
        padding-bottom: 1rem;
        border-bottom: 1px solid #eee;
      }
      nav {
        display: flex;
        gap: 1rem;
        flex: 1;
      }
      nav a.active {
        font-weight: 600;
      }
      .user {
        display: flex;
        gap: 0.5rem;
        align-items: center;
      }
      main {
        padding: 1rem 0;
      }
    `,
  ],
})
export class AppComponent {
  readonly auth = inject(AuthService);
}
