/**
 * Produção: URLs relativas — assume mesmo host (proxy reverso).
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
