import { HttpErrorResponse, HttpEvent, HttpHandlerFn, HttpInterceptorFn, HttpRequest } from "@angular/common/http";
import { inject } from "@angular/core";
import { Router } from "@angular/router";
import { IncludeBearerTokenCondition, createInterceptorCondition } from "keycloak-angular";
import Keycloak from "keycloak-js";
import { EMPTY, Observable, catchError, throwError } from "rxjs";
import { environment } from "../../../environments/environment";

export const apiBearerTokenCondition = createInterceptorCondition<IncludeBearerTokenCondition>({
    urlPattern: new RegExp(`^${environment.API_HOST}(/|\\?|$)`),
    shouldUpdateToken: () => false,
});

export const authInterceptor: HttpInterceptorFn = (req: HttpRequest<any>, next: HttpHandlerFn): Observable<HttpEvent<any>> => {
    const keycloak = inject(Keycloak);
    const router = inject(Router);

    return next(req).pipe(
        catchError((error: HttpErrorResponse) => {
            if (error.status === 401) {
                if (error.error?.title === 'Unauthorized' || error.statusText === 'Unauthorized') {
                    // A failed refresh clears the token, after which isTokenExpired() throws.
                    if (!keycloak.authenticated || keycloak.isTokenExpired()) {
                        window.location.reload();
                    } else {
                        router.navigateByUrl('/401');
                    }
                }

                return EMPTY;
            } else {
                return throwError(() => error);
            }
        }),
    );
}
