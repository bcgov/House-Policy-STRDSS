import { ComponentFixture, TestBed } from '@angular/core/testing';

import { UserDetailsComponent } from './user-details.component';
import { ActivatedRoute, RouterModule, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { UserDataService } from '../../../../common/services/user-data.service';
import { RolesService } from '../../../../common/services/roles.service';
import { OrganizationService } from '../../../../common/services/organization.service';
import { UserDetails } from '../../../../common/models/user';

describe('UserDetailsComponent', () => {
  let component: UserDetailsComponent;
  let fixture: ComponentFixture<UserDetailsComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [
        UserDetailsComponent,
        RouterModule,
      ],
      providers: [
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              params: { id: 123 }
            }
          }
        },
        {
          provide: UserDataService,
          useValue: {
            getUserById: () => of({
              roleCds: [],
              isEnabled: true,
              representedByOrganization: {}
            } as unknown as UserDetails)
          }
        },
        {
          provide: RolesService,
          useValue: { getRoles: () => of([]) }
        },
        {
          provide: OrganizationService,
          useValue: {
            getOrganizationTypes: () => of([]),
            getOrganizations: () => of([])
          }
        }
      ],
    })
      .compileComponents();

    fixture = TestBed.createComponent(UserDetailsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
