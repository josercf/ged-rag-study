/**
 * Default (dev). `ng serve` e `ng build` sem --configuration=production
 * usam este arquivo. Para produção, angular.json faz fileReplacement
 * para environment.production.ts.
 *
 * Nota: usamos 127.0.0.1 em vez de localhost porque o Chrome em
 * macOS resolve localhost para IPv6 (::1) primeiro, e o Docker
 * só expõe as portas em 127.0.0.1 (IPv4). Usar o IP evita falhas
 * intermitentes de conexão dependendo da ordem de resolução DNS.
 * Acesse a SPA também via http://127.0.0.1:4200.
 */
export const environment = {
  production: false,
  apiBaseUrl: 'http://127.0.0.1:5000/api',
  auth: {
    issuer: 'http://127.0.0.1:8080/realms/docmind',
    clientId: 'docmind-spa',
    redirectUri: window.location.origin + '/callback',
    postLogoutRedirectUri: window.location.origin,
    scope: 'openid profile email',
    requireHttps: false,
  },
};
