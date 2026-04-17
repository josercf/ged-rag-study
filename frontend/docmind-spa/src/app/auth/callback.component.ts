import { Component, OnInit, inject } from '@angular/core';
import { Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Rota de retorno do fluxo PKCE. O initLogin já trata o code na URL. */
@Component({
  selector: 'app-callback',
  standalone: true,
  template: '<p>Autenticando…</p>',
})
export class CallbackComponent implements OnInit {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  ngOnInit(): void {
    if (this.auth.isAuthenticated()) {
      this.router.navigate(['/documents']);
    }
  }
}
