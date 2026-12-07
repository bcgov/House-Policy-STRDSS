import { ComponentFixture, TestBed } from '@angular/core/testing';

import { BulkComplianceNoticeComponent } from './bulk-compliance-notice.component';
import { HttpClientTestingModule } from '@angular/common/http/testing';
import { ActivatedRoute } from '@angular/router';
import { of } from 'rxjs';

describe('BulkComplianceNoticeComponent', () => {
  let component: BulkComplianceNoticeComponent;
  let fixture: ComponentFixture<BulkComplianceNoticeComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [
        BulkComplianceNoticeComponent,
        HttpClientTestingModule,
      ], providers: [
        {
          provide: ActivatedRoute,
          useValue: {
            queryParams: of(),
          }
        }
      ],
    })
      .overrideComponent(BulkComplianceNoticeComponent, { set: { template: '' } })
      .compileComponents();

    fixture = TestBed.createComponent(BulkComplianceNoticeComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
