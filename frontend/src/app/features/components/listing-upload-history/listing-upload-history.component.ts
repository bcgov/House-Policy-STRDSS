import { Component, ChangeDetectionStrategy } from '@angular/core';
import { ListingUploadHistoryTableComponent } from '../../../common/listing-upload-history-table/listing-upload-history-table.component';

@Component({
  selector: 'app-listing-upload-history',
  standalone: true,
  imports: [ListingUploadHistoryTableComponent],
  templateUrl: './listing-upload-history.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  styleUrl: './listing-upload-history.component.scss'
})
export class ListingUploadHistoryComponent {

}
