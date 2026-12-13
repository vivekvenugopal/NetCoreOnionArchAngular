import { TestBed } from '@angular/core/testing';
import { HttpClient, HTTP_INTERCEPTORS, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { JwtInterceptor } from './jwt-interceptor.service';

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
