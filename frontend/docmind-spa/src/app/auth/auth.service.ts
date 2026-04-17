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
   * NUNCA propaga exceção — qualquer falha no Keycloak (indisponível,
   * CORS, issuer mismatch) deve degradar graciosamente para "não
   * autenticado", permitindo que a UI mostre a tela de login manual.
   * Bloquear o bootstrap do app por falha de auth é uma UX terrível.
   */
  async initLogin(): Promise<void> {
    try {
      await this.oauth.loadDiscoveryDocumentAndTryLogin();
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
