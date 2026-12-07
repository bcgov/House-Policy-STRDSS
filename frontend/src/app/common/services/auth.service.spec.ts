import { TestBed } from '@angular/core/testing';

import { AuthService } from './auth.service';
import Keycloak from 'keycloak-js';
import { UserDataService } from './user-data.service';

describe('AuthService', () => {
    let service: AuthService;

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [
                {
                    provide: Keycloak,
                    useValue: {

                    }
                },
                {
                    provide: UserDataService,
                    useValue: {
                        invalidateCurrentUser: vi.fn().mockName('invalidateCurrentUser'),
                    },
                },
            ],
        });
        service = TestBed.inject(AuthService);
    });

    it('should be created', () => {
        expect(service).toBeTruthy();
    });
});
