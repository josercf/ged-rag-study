import {
  ApplicationConfig,
  provideAppInitializer,
  inject,
  provideZoneChangeDetection,
} from '@angular/core';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { provideOAuthClient } from 'angular-oauth2-oidc';

import { routes } from './app.routes';
import { AuthService } from './auth/auth.service';
import { authInterceptor } from './auth/auth.interceptor';

export const appConfig: ApplicationConfig = {
  providers: [
    provideZoneChangeDetection({ eventCoalescing: true }),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    provideOAuthClient(),
    provideAppInitializer(async () => {
      console.log('[bootstrap] app initializer running');
      const auth = inject(AuthService);
      try {
        auth.configure();
        await auth.initLogin();
      } catch (err) {
        console.error('[bootstrap] initializer crashed:', err);
      } finally {
        console.log('[bootstrap] app initializer done');
      }
    }),
  ],
};
