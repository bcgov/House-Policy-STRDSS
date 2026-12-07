import { ComponentFixture, TestBed } from '@angular/core/testing';

import { ValidateRegistrationDataComponent } from './validate-registration-data.component';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { MessageService } from 'primeng/api';

describe('ValidateRegistrationDataComponent', () => {
  let component: ValidateRegistrationDataComponent;
  let fixture: ComponentFixture<ValidateRegistrationDataComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ValidateRegistrationDataComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        MessageService,
      ]
    })
    .compileComponents();

    fixture = TestBed.createComponent(ValidateRegistrationDataComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
