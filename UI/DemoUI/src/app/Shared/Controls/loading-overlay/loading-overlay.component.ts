import { Component, OnInit, Input } from '@angular/core';

@Component({
    selector: 'app-loading-overlay',
    templateUrl: './loading-overlay.component.html',
    styleUrls: ['./loading-overlay.component.css'],
    standalone: false
})
export class LoadingOverlayComponent implements OnInit {
  @Input()isLoading = false;
  constructor() { }

  ngOnInit() {
  }

}
