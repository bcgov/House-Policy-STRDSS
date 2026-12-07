import { APP_INITIALIZER, ApplicationConfig, CSP_NONCE } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { INCLUDE_BEARER_TOKEN_INTERCEPTOR_CONFIG, includeBearerTokenInterceptor, provideKeycloak } from 'keycloak-angular';
import Keycloak from 'keycloak-js';
import { firstValueFrom } from 'rxjs';
import { environment } from '../environments/environment';
import { provideAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { apiBearerTokenCondition, authInterceptor } from './common/services/auth.interceptor';
import { MessageService } from 'primeng/api';
import { errorInterceptor } from './common/consts/error-interceptor.const';
import { providePrimeNG } from 'primeng/config';
import Aura from '@primeuix/themes/aura';
import { UserDataService } from './common/services/user-data.service';

// Get the nonce value once and reuse it
const cspNonce = document.querySelector('meta[name="csp-nonce"]')?.getAttribute('content') || undefined;

export const appConfig: ApplicationConfig = {
    providers: [
        provideAnimations(),
        provideHttpClient(withXhr(), withInterceptors([includeBearerTokenInterceptor, authInterceptor, errorInterceptor])),
        {
            provide: INCLUDE_BEARER_TOKEN_INTERCEPTOR_CONFIG,
            useValue: [apiBearerTokenCondition],
        },
        provideRouter(routes),
        providePrimeNG({
            theme: {
                preset: Aura,
                options: {
                    prefix: 'p',
                    darkModeSelector: false,
                    cssLayer: false
                }
            },
            csp: {
                nonce: cspNonce
            }
        }),
        provideKeycloak({
            config: {
                url: environment.SSO_HOST,
                realm: environment.SSO_REALM,
                clientId: environment.SSO_CLIENT,
            },
        }),
        {
            provide: APP_INITIALIZER,
            useFactory: initializeKeycloak,
            multi: true,
            deps: [Keycloak],
        },
        {
            provide: APP_INITIALIZER,
            useFactory: prefetchCurrentUser,
            multi: true,
            deps: [Keycloak, UserDataService],
        },
        MessageService,
        {
            provide: CSP_NONCE,
            useValue: cspNonce,
        },
    ],
}

function initializeKeycloak(keycloak: Keycloak) {
    return () =>
        keycloak.init({
            onLoad: 'login-required',
            pkceMethod: 'S256',
            // Avoid hanging when third-party iframe / cookies are blocked (common with strict CSP).
            checkLoginIframe: false,
            silentCheckSsoRedirectUri: window.location.origin + '/assets/silent-check-sso.html',
        }).then(() => {
            setupTokenRefresh(keycloak);
        });
}

function prefetchCurrentUser(keycloak: Keycloak, userData: UserDataService) {
    return () => {
        if (!keycloak.authenticated) {
            return Promise.resolve();
        }
        return firstValueFrom(userData.getCurrentUser()).then(
            () => undefined,
            () => undefined,
        );
    };
}

function setupTokenRefresh(keycloak: Keycloak) {
    const refreshInterval = 60 * 1000; // Check every 60 seconds

    setInterval(async () => {
        if (keycloak.authenticated) {
            try {
                const refreshed = await keycloak.updateToken(30); // Refresh if token will expire in 30 seconds
                if (refreshed) {
                    console.log('Token refreshed successfully');
                }
            } catch (err) {
                // A failed refresh is left to the 401 reload path in authInterceptor.
                console.error('Failed to refresh token', err);
            }
        }
    }, refreshInterval);
}
