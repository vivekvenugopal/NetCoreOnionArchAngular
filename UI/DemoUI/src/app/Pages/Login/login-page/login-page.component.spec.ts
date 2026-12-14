import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CommonModule } from '@angular/common';
import { ReactiveFormsModule } from '@angular/forms';
import { NO_ERRORS_SCHEMA } from '@angular/core';
import { Router } from '@angular/router';
import { RouterTestingModule } from '@angular/router/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { MatDialog } from '@angular/material/dialog';
import { MatInputModule } from '@angular/material/input';
import { of, throwError } from 'rxjs';

import { LoginPageComponent } from './login-page.component';
import { AuthenticationService } from '@service/authentication.service';

describe('LoginPageComponent', () => {
    let component: LoginPageComponent;
    let fixture: ComponentFixture<LoginPageComponent>;
    let authServiceSpy: jasmine.SpyObj<AuthenticationService>;
    let router: Router;

    beforeEach(async () => {
        authServiceSpy = jasmine.createSpyObj('AuthenticationService', ['login', 'logout']);
        authServiceSpy.logout.and.stub();

        await TestBed.configureTestingModule({
            declarations: [LoginPageComponent],
            imports: [CommonModule, ReactiveFormsModule, MatInputModule, RouterTestingModule.withRoutes([])],
            providers: [
                provideHttpClientTesting(),
                { provide: AuthenticationService, useValue: authServiceSpy },
                { provide: MatDialog, useValue: {} }
            ],
            schemas: [NO_ERRORS_SCHEMA]
        }).compileComponents();

        fixture = TestBed.createComponent(LoginPageComponent);
        component = fixture.componentInstance;
        router = TestBed.inject(Router);
        spyOn(router, 'navigate');

        fixture.detectChanges(); // triggers ngOnInit, builds the form and calls logout()
    });

    it('should create', () => {
        expect(component).toBeTruthy();
    });

    it('should not call AuthenticationService.login and should mark the form as submitted when the form is invalid', () => {
        component.onSubmit();

        expect(authServiceSpy.login).not.toHaveBeenCalled();
        expect(component.submitted).toBe(true);
    });

    it('should call AuthenticationService.login with the username and base64-encoded password, and navigate to returnUrl on success', () => {
        component.loginForm.setValue({ username: 'jdoe', password: 'secret' });
        authServiceSpy.login.and.returnValue(of({ Token: 'fake-jwt-token' }));

        component.onSubmit();

        expect(authServiceSpy.login).toHaveBeenCalledWith('jdoe', btoa('secret'));
        expect(router.navigate).toHaveBeenCalledWith([component.returnUrl]);
    });

    it('should set loginError from error.Message and reset loading when login fails', () => {
        component.loginForm.setValue({ username: 'jdoe', password: 'wrongpass' });
        authServiceSpy.login.and.returnValue(throwError({ Message: 'Invalid username or password' }));

        component.onSubmit();

        expect(component.loginError).toBe('Invalid username or password');
        expect(component.loading).toBe(false);
    });

    it('clear() should reset loginError and the login form', () => {
        component.loginForm.setValue({ username: 'jdoe', password: 'secret' });
        component.loginError = 'Some previous error';

        component.clear();

        expect(component.loginError).toBe('');
        expect(component.loginForm.value).toEqual({ username: null, password: null });
    });

    it('should show and hide the password with the button in the field', () => {
        const element: HTMLElement = fixture.nativeElement;
        const input = element.querySelector('#password') as HTMLInputElement;
        const toggle = element.querySelector('.passwordToggle') as HTMLButtonElement;
        expect(input.type).toBe('password');

        toggle.click();
        fixture.detectChanges();
        expect(input.type).toBe('text');
        expect(toggle.getAttribute('aria-label')).toBe('Hide password');

        toggle.click();
        fixture.detectChanges();
        expect(input.type).toBe('password');
        expect(authServiceSpy.login).not.toHaveBeenCalled();
    });

    it('should show the required messages after Login is clicked with empty fields, and remove them on Clear', () => {
        const element: HTMLElement = fixture.nativeElement;
        const messages = () => Array.from(element.querySelectorAll('mat-error')).map(e => e.textContent.trim());
        expect(messages()).toEqual([]);

        (element.querySelector('.loginButton') as HTMLButtonElement).click();
        fixture.detectChanges();
        expect(messages()).toEqual(['Username is required', 'Password is required']);

        (element.querySelector('.clearButton') as HTMLButtonElement).click();
        fixture.detectChanges();
        expect(messages()).toEqual([]);
    });

    it('should hide a revealed password on Clear and on Login', () => {
        component.showPassword = true;
        component.clear();
        expect(component.showPassword).toBe(false);

        component.showPassword = true;
        component.loginForm.setValue({ username: 'jdoe', password: 'wrongpass' });
        authServiceSpy.login.and.returnValue(throwError({ Message: 'Invalid username or password' }));
        component.onSubmit();
        expect(component.showPassword).toBe(false);
    });
});
