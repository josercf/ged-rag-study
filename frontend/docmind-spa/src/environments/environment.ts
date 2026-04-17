/**
 * Default (dev). `ng serve` e `ng build` sem --configuration=production
 * usam este arquivo. Para produção, angular.json faz fileReplacement
 * para environment.production.ts.
 */
export const environment = {
  production: false,
  apiBaseUrl: 'http://localhost:5000/api',
  auth: {
    issuer: 'http://localhost:8080/realms/docmind',
    clientId: 'docmind-spa',
    redirectUri: window.location.origin + '/callback',
    postLogoutRedirectUri: window.location.origin,
    scope: 'openid profile email',
    requireHttps: false,
  },
};
