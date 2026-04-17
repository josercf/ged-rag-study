import { Injectable, inject, signal } from '@angular/core';
import { AuthConfig, OAuthService } from 'angular-oauth2-oidc';
import { environment } from '../../environments/environment';

/**
 * Autenticação OIDC/PKCE sobre angular-oauth2-oidc.
 *
 * Decisões:
 *  - AUTH-04: Authorization Code + PKCE (responseType 'code')
 *  - AUTH-05: access token em sessionStorage (default do OAuthService)
 *  - Bootstrap NUNCA bloqueia — initLogin roda fora do appInitializer
 *    e degrada graciosamente se Keycloak estiver indisponível.
 *  - Sem setupAutomaticSilentRefresh nesta versão: gerava timers que
 *    interagiam mal com change detection do Angular (RESULT_CODE_HUNG).
 *    Renovação de token pode ser adicionada manualmente quando fizer
 *    falta (usuário raramente permanece >15min em uma sessão sem
 *    interagir com a API, que reimprime 401 → re-login).
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly oauth = inject(OAuthService);
  private configured = false;

  readonly isAuthenticated = signal(false);
  readonly userName = signal<string | null>(null);
  readonly initFailed = signal(false);

  private configure(): void {
    if (this.configured) {
      return;
    }

    const config: AuthConfig = {
      issuer: environment.auth.issuer,
      clientId: environment.auth.clientId,
      redirectUri: environment.auth.redirectUri,
      postLogoutRedirectUri: environment.auth.postLogoutRedirectUri,
      responseType: 'code',
      scope: environment.auth.scope,
      showDebugInformation: !environment.production,
      requireHttps: environment.auth.requireHttps,
    };

    this.oauth.configure(config);
    this.configured = true;
  }

  /**
   * Carrega discovery + tenta login. Chamado pelo AppComponent após o
   * primeiro render — nunca bloqueia bootstrap, nunca propaga exceção.
   * Deadline de 5s protege contra Keycloak pendurado.
   */
  async init(): Promise<void> {
    console.log('[auth] init starting; issuer =', environment.auth.issuer);
    this.configure();

    const deadline = new Promise<'timeout'>((resolve) =>
      setTimeout(() => resolve('timeout'), 5000),
    );

    try {
      const result = await Promise.race([
        this.oauth.loadDiscoveryDocumentAndTryLogin().then(() => 'ok' as const),
        deadline,
      ]);

      if (result === 'timeout') {
        console.warn('[auth] discovery document took >5s — showing UI anyway.');
        this.initFailed.set(true);
        return;
      }

      this.refreshState();
      console.log('[auth] init OK; authenticated =', this.isAuthenticated());
    } catch (err) {
      console.warn('[auth] initialization failed:', err);
      this.initFailed.set(true);
    }
  }

  login(): void {
    this.configure();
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
