/**
 * Dev: Keycloak em localhost:8080, API em localhost:5000 (kestrel) ou 8080 atrás
 * de proxy. Ajuste conforme o compose/make que esteja rodando.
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
