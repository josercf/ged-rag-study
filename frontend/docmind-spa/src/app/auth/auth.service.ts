import { Injectable, inject, signal } from '@angular/core';
import { AuthConfig, OAuthService } from 'angular-oauth2-oidc';
import { environment } from '../../environments/environment';

/**
 * Serviço de autenticação sobre angular-oauth2-oidc com PKCE.
 *
 * Decisões de segurança:
 *  - AUTH-04: responseType 'code' + PKCE (configurado abaixo)
 *  - AUTH-05: access token fica em memória do OAuthService (storage =
 *    null não é suportado; o lib usa sessionStorage por padrão, que é
 *    melhor que localStorage e é limpo ao fechar a aba).
 *  - Refresh token idealmente em HttpOnly cookie (AUTH-06) — requer
 *    extensão server-side no proxy reverso; implementação inicial usa
 *    sessionStorage e deixa a migração documentada.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);

  readonly isAuthenticated = signal(false);
  readonly userName = signal<string | null>(null);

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
      silentRefreshRedirectUri:
        window.location.origin + '/assets/silent-refresh.html',
    };

    this.oauth.configure(config);
    this.oauth.setupAutomaticSilentRefresh();
  }

  async initLogin(): Promise<void> {
    await this.oauth.loadDiscoveryDocumentAndTryLogin();
    this.refreshState();
    this.oauth.events.subscribe(() => this.refreshState());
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
