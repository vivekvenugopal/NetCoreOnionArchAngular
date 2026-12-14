import { TestBed } from '@angular/core/testing';
import { HttpClient, HTTP_INTERCEPTORS, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { JwtInterceptor } from './jwt-interceptor.service';
import { AppModule } from '../app.module';

describe('JwtInterceptor', () => {
    let httpClient: HttpClient;
    let httpTestingController: HttpTestingController;

    beforeEach(() => {
        localStorage.setItem('currentUser', JSON.stringify({ Token: 'fake-jwt-token' }));

        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(withInterceptorsFromDi()),
                provideHttpClientTesting(),
                { provide: HTTP_INTERCEPTORS, useClass: JwtInterceptor, multi: true }
            ]
        });

        httpClient = TestBed.inject(HttpClient);
        httpTestingController = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        localStorage.removeItem('currentUser');
        httpTestingController.verify();
    });

    it('should add an Authorization header with the bearer token to outgoing requests', () => {
        httpClient.get('/api/test').subscribe();

        const request = httpTestingController.expectOne('/api/test');
        expect(request.request.headers.get('Authorization')).toBe('Bearer fake-jwt-token');
        request.flush({});
    });
});

// Regression test: this must guard AppModule's actual providers array, not bring its own
// copy of the fix. It imports the real AppModule (which is where `provideHttpClient` and the
// `HTTP_INTERCEPTORS` registrations live in the running app) and only adds the HttpClientTesting
// backend on top, so that if someone removes `provideHttpClient(withInterceptorsFromDi())` from
// app.module.ts, this test fails - not because the spec re-added the fix itself.
describe('AppModule HTTP interceptor wiring (regression)', () => {
    let httpClient: HttpClient;
    let httpTestingController: HttpTestingController;

    beforeEach(() => {
        localStorage.setItem('currentUser', JSON.stringify({ Token: 'fake-jwt-token' }));

        TestBed.configureTestingModule({
            imports: [AppModule],
            providers: [
                provideHttpClientTesting()
            ]
        });

        httpClient = TestBed.inject(HttpClient);
        httpTestingController = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        localStorage.removeItem('currentUser');
        httpTestingController.verify();
    });

    it('attaches the Authorization header using the interceptors wired by the real AppModule', () => {
        httpClient.get('/api/test').subscribe();

        const request = httpTestingController.expectOne('/api/test');
        expect(request.request.headers.get('Authorization')).toBe('Bearer fake-jwt-token');
        request.flush({});
    });
});
