import { ComponentFixture, TestBed } from '@angular/core/testing';

import { RegistrationValidationHistoryComponent } from './registration-validation-history.component';
import { DelistingService } from '../../../common/services/delisting.service';
import { UserDataService } from '../../../common/services/user-data.service';
import { RegistrationService } from '../../../common/services/registration.service';
import { User } from '../../../common/models/user';
import { of } from 'rxjs';

describe('RegistrationValidationHistoryComponent', () => {
  let component: RegistrationValidationHistoryComponent;
  let fixture: ComponentFixture<RegistrationValidationHistoryComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegistrationValidationHistoryComponent],
      providers: [
        {
          provide: UserDataService,
          useValue: {
            getCurrentUser: () => of({
              organizationType: 'Platform'
            } as unknown as User)
          }
        },
        {
          provide: DelistingService,
          useValue: { getPlatforms: () => of([]) }
        },
        {
          provide: RegistrationService,
          useValue: {
            getRegistrationValidationHistory: () => of({
              pageInfo: { pageNumber: 1, pageSize: 10, totalRecords: 0 },
              sourceList: []
            })
          }
        }
      ]
    })
    .compileComponents();

    fixture = TestBed.createComponent(RegistrationValidationHistoryComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
