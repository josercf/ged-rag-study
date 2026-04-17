/**
 * Produção — aplicado via fileReplacements em angular.json quando
 * build é feito com --configuration=production. URLs relativas
 * assumem mesmo host atrás de reverse proxy com TLS.
 */
export const environment = {
  production: true,
  apiBaseUrl: '/api',
  auth: {
    issuer: '/realms/docmind',
    clientId: 'docmind-spa',
    redirectUri: window.location.origin + '/callback',
    postLogoutRedirectUri: window.location.origin,
    scope: 'openid profile email',
    requireHttps: true,
  },
};
