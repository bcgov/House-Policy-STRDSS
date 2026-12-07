import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Router } from '@angular/router';
import { INCLUDE_BEARER_TOKEN_INTERCEPTOR_CONFIG, includeBearerTokenInterceptor } from 'keycloak-angular';
import Keycloak from 'keycloak-js';
import { apiBearerTokenCondition, authInterceptor } from './auth.interceptor';

// includeBearerTokenInterceptor adds the header after an async token check.
const flushBearerToken = () => new Promise((resolve) => setTimeout(resolve));

describe('authInterceptor', () => {
    let http: HttpClient;
    let httpMock: HttpTestingController;
    let keycloak: { authenticated: boolean; token: string; updateToken: ReturnType<typeof vi.fn>; isTokenExpired: ReturnType<typeof vi.fn> };
    let router: { navigateByUrl: ReturnType<typeof vi.fn> };

    beforeEach(() => {
        keycloak = {
            authenticated: true,
            token: 'abc',
            updateToken: vi.fn().mockName('updateToken'),
            isTokenExpired: vi.fn().mockName('isTokenExpired').mockReturnValue(false),
        };
        router = { navigateByUrl: vi.fn().mockName('navigateByUrl') };

        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(withInterceptors([includeBearerTokenInterceptor, authInterceptor])),
                provideHttpClientTesting(),
                { provide: INCLUDE_BEARER_TOKEN_INTERCEPTOR_CONFIG, useValue: [apiBearerTokenCondition] },
                { provide: Keycloak, useValue: keycloak },
                { provide: Router, useValue: router },
            ],
        });
        http = TestBed.inject(HttpClient);
        httpMock = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        httpMock.verify();
    });

    it('adds the bearer token to /api requests without refreshing it', async () => {
        http.get('/api/users/currentuser').subscribe();
        http.get('/api?x=1').subscribe();
        http.get('/api').subscribe();
        await flushBearerToken();

        for (const url of ['/api/users/currentuser', '/api?x=1', '/api']) {
            expect(httpMock.expectOne(url).request.headers.get('Authorization')).toBe('Bearer abc');
        }
        expect(keycloak.updateToken).not.toHaveBeenCalled();
    });

    it('does not add the bearer token outside /api', () => {
        http.get('/apix').subscribe();
        http.get('https://example.com/api/users').subscribe();

        expect(httpMock.expectOne('/apix').request.headers.has('Authorization')).toBe(false);
        expect(httpMock.expectOne('https://example.com/api/users').request.headers.has('Authorization')).toBe(false);
    });

    it('does not add the bearer token when the user is not authenticated', async () => {
        keycloak.authenticated = false;
        http.get('/api/users').subscribe();
        await flushBearerToken();

        expect(httpMock.expectOne('/api/users').request.headers.has('Authorization')).toBe(false);
    });

    it('navigates to /401 and completes empty on 401 with a valid token', async () => {
        const next = vi.fn();
        const complete = vi.fn();
        http.get('/api/users').subscribe({ next, complete });
        await flushBearerToken();

        httpMock.expectOne('/api/users').flush({ title: 'Unauthorized' }, { status: 401, statusText: 'Error' });

        expect(router.navigateByUrl).toHaveBeenCalledWith('/401');
        expect(next).not.toHaveBeenCalled();
        expect(complete).toHaveBeenCalled();
    });

    it('does not navigate and completes empty on 401 with an expired token', async () => {
        keycloak.isTokenExpired.mockReturnValue(true);
        const next = vi.fn();
        const complete = vi.fn();
        http.get('/api/users').subscribe({ next, complete });
        await flushBearerToken();

        httpMock.expectOne('/api/users').flush(null, { status: 401, statusText: 'Unauthorized' });

        expect(keycloak.isTokenExpired).toHaveBeenCalled();
        expect(router.navigateByUrl).not.toHaveBeenCalled();
        expect(next).not.toHaveBeenCalled();
        expect(complete).toHaveBeenCalled();
    });

    it('does not navigate and completes empty on 401 after the session ends', async () => {
        keycloak.authenticated = false;
        keycloak.isTokenExpired.mockImplementation(() => { throw new Error('Not authenticated'); });
        const next = vi.fn();
        const error = vi.fn();
        const complete = vi.fn();
        http.get('/api/users').subscribe({ next, error, complete });
        await flushBearerToken();

        httpMock.expectOne('/api/users').flush(null, { status: 401, statusText: 'Unauthorized' });

        expect(keycloak.isTokenExpired).not.toHaveBeenCalled();
        expect(router.navigateByUrl).not.toHaveBeenCalled();
        expect(next).not.toHaveBeenCalled();
        expect(error).not.toHaveBeenCalled();
        expect(complete).toHaveBeenCalled();
    });

    it('rethrows non-401 errors', async () => {
        const error = vi.fn();
        http.get('/api/users').subscribe({ error });
        await flushBearerToken();

        httpMock.expectOne('/api/users').flush(null, { status: 500, statusText: 'Server Error' });

        expect(error).toHaveBeenCalledWith(expect.objectContaining({ status: 500 }));
        expect(router.navigateByUrl).not.toHaveBeenCalled();
    });
});
