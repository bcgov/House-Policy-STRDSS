import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { errorInterceptor } from './error-interceptor.const';
import { ErrorHandlingService } from '../services/error-handling.service';
import { GlobalLoaderService } from '../services/global-loader.service';

describe('errorInterceptor', () => {
    let http: HttpClient;
    let httpMock: HttpTestingController;
    let errorService: { showErrorFromBackend: ReturnType<typeof vi.fn> };
    let loader: { loadingEnd: ReturnType<typeof vi.fn> };

    beforeEach(() => {
        errorService = { showErrorFromBackend: vi.fn().mockName('showErrorFromBackend') };
        loader = { loadingEnd: vi.fn().mockName('loadingEnd') };

        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(withInterceptors([errorInterceptor])),
                provideHttpClientTesting(),
                { provide: ErrorHandlingService, useValue: errorService },
                { provide: GlobalLoaderService, useValue: loader },
            ],
        });
        http = TestBed.inject(HttpClient);
        httpMock = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        httpMock.verify();
    });

    it('ends the loader and rethrows on 500', () => {
        const error = vi.fn();
        http.get('/api/users').subscribe({ error });

        httpMock.expectOne('/api/users').flush(null, { status: 500, statusText: 'Server Error' });

        expect(errorService.showErrorFromBackend).toHaveBeenCalled();
        expect(loader.loadingEnd).toHaveBeenCalledTimes(1);
        expect(error).toHaveBeenCalledWith(expect.objectContaining({ status: 500 }));
    });

    it('ends the loader and rethrows on other non-422 errors', () => {
        const error = vi.fn();
        http.get('/api/users').subscribe({ error });

        httpMock.expectOne('/api/users').flush(null, { status: 404, statusText: 'Not Found' });

        expect(loader.loadingEnd).toHaveBeenCalledTimes(1);
        expect(error).toHaveBeenCalledWith(expect.objectContaining({ status: 404 }));
    });

    it('completes empty on 422 without touching the loader', () => {
        const next = vi.fn();
        const complete = vi.fn();
        http.get('/api/users').subscribe({ next, complete });

        httpMock.expectOne('/api/users').flush({}, { status: 422, statusText: 'Unprocessable' });

        expect(next).not.toHaveBeenCalled();
        expect(complete).toHaveBeenCalled();
        expect(loader.loadingEnd).not.toHaveBeenCalled();
    });
});
