import { APP_INITIALIZER, ApplicationConfig, CSP_NONCE } from '@angular/core';
import { provideRouter } from '@angular/router';

import { routes } from './app.routes';
import { KeycloakService } from 'keycloak-angular';
import { firstValueFrom } from 'rxjs';
import { environment } from '../environments/environment';
import { provideAnimations } from '@angular/platform-browser/animations';
import { provideHttpClient, withInterceptors, withXhr } from '@angular/common/http';
import { authInterceptor } from './common/services/auth.interceptor';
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
        provideHttpClient(withXhr(), withInterceptors([authInterceptor, errorInterceptor])),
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
        KeycloakService,
        {
            provide: APP_INITIALIZER,
            useFactory: initializeKeycloak,
            multi: true,
            deps: [KeycloakService],
        },
        {
            provide: APP_INITIALIZER,
            useFactory: prefetchCurrentUser,
            multi: true,
            deps: [KeycloakService, UserDataService],
        },
        MessageService,
        {
            provide: CSP_NONCE,
            useValue: cspNonce,
        },
    ],
}

function initializeKeycloak(keycloak: KeycloakService) {
    return () =>
        keycloak.init({
            config: {
                url: environment.SSO_HOST,
                realm: environment.SSO_REALM,
                clientId: environment.SSO_CLIENT,
            },
            initOptions: {
                onLoad: 'login-required',
                pkceMethod: 'S256',
                // Avoid hanging when third-party iframe / cookies are blocked (common with strict CSP).
                checkLoginIframe: false,
                silentCheckSsoRedirectUri: window.location.origin + '/assets/silent-check-sso.html',
            },
        }).then(() => {
            setupTokenRefresh(keycloak);
        });
}

function prefetchCurrentUser(keycloak: KeycloakService, userData: UserDataService) {
    return () => {
        if (!keycloak.isLoggedIn()) {
            return Promise.resolve();
        }
        return firstValueFrom(userData.getCurrentUser()).then(
            () => undefined,
            () => undefined,
        );
    };
}

function setupTokenRefresh(keycloak: KeycloakService) {
    const refreshInterval = 60 * 1000; // Check every 60 seconds

    setInterval(async () => {
        if (keycloak.isLoggedIn()) {
            try {
                const refreshed = await keycloak.updateToken(30); // Refresh if token will expire in 30 seconds
                if (refreshed) {
                    console.log('Token refreshed successfully');
                }
            } catch (err) {
                console.error('Failed to refresh token', err);
                keycloak.logout();
            }
        }
    }, refreshInterval);
}
