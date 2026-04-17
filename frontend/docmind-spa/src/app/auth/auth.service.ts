import { Injectable, inject, signal } from '@angular/core';
import { AuthConfig, OAuthService } from 'angular-oauth2-oidc';
import { environment } from '../../environments/environment';

/**
 * Serviço de autenticação sobre angular-oauth2-oidc com PKCE.
 *
 * Decisões de segurança:
 *  - AUTH-04: responseType 'code' + PKCE (configurado abaixo)
 *  - AUTH-05: access token fica no storage da OAuthService (sessionStorage
 *    por default — melhor que localStorage, limpa ao fechar aba).
 *  - Refresh token idealmente em HttpOnly cookie (AUTH-06) — requer BFF;
 *    implementação inicial permanece em sessionStorage.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);

  readonly isAuthenticated = signal(false);
  readonly userName = signal<string | null>(null);
  readonly initFailed = signal(false);

  configure(): void {
    const config: AuthConfig = {
      issuer: environment.auth.issuer,
      clientId: environment.auth.clientId,
      redirectUri: environment.auth.redirectUri,
      postLogoutRedirectUri: environment.auth.postLogoutRedirectUri,
      responseType: 'code',
      scope: environment.auth.scope,
      showDebugInformation: !environment.production,
      requireHttps: environment.auth.requireHttps,
      useSilentRefresh: true,
      silentRefreshRedirectUri: window.location.origin + '/assets/silent-refresh.html',
    };

    this.oauth.configure(config);
    this.oauth.setupAutomaticSilentRefresh();
  }

  /**
   * Carrega o discovery document + tenta recuperar sessão existente.
   *
   * NUNCA propaga exceção NEM pendura — qualquer falha ou lentidão no
   * Keycloak degrada para "não autenticado", permitindo a UI mostrar
   * tela de login manual. Bloquear o bootstrap é UX terrível.
   */
  async initLogin(): Promise<void> {
    console.log('[auth] init starting; issuer =', environment.auth.issuer);
    const deadline = new Promise<'timeout'>((resolve) =>
      setTimeout(() => resolve('timeout'), 5000),
    );

    try {
      const result = await Promise.race([
        this.oauth.loadDiscoveryDocumentAndTryLogin().then(() => 'ok' as const),
        deadline,
      ]);

      if (result === 'timeout') {
        console.warn('[auth] discovery document took >5s — giving up and showing UI anyway.');
        this.initFailed.set(true);
        return;
      }

      console.log('[auth] init OK; authenticated =', this.oauth.hasValidAccessToken());
      this.refreshState();
      this.oauth.events.subscribe(() => this.refreshState());
    } catch (err) {
      console.warn('[auth] initialization failed:', err);
      this.initFailed.set(true);
    }
  }

  login(): void {
    this.oauth.initCodeFlow();
  }

  logout(): void {
    this.oauth.logOut();
  }

  accessToken(): string | null {
    return this.oauth.getAccessToken();
  }

  private refreshState(): void {
    const claims = this.oauth.getIdentityClaims() as
      | { preferred_username?: string; name?: string }
      | undefined;

    this.isAuthenticated.set(this.oauth.hasValidAccessToken());
    this.userName.set(claims?.preferred_username ?? claims?.name ?? null);
  }
}
